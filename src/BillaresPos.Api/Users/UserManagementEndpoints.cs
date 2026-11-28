using System.Text.Json;
using System.Text.RegularExpressions;
using BillaresPos.Application.Common.Abstractions;
using BillaresPos.Application.Common.Exceptions;
using BillaresPos.Domain.Auditing;
using BillaresPos.Domain.Identity;
using BillaresPos.Infrastructure.Identity;
using BillaresPos.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BillaresPos.Api.Users;

/// <summary>
/// Empleado (usuario del negocio) con sus roles y si está activo.
/// </summary>
public sealed record EmployeeResponse(Guid Id, string Email, string FullName, string[] Roles, bool IsActive, DateTimeOffset CreatedAt);
/// <summary>
/// Solicitud para crear un empleado con correo, nombre, contraseña y rol (OWNER, ADMINISTRATOR o CASHIER).
/// </summary>
public sealed record CreateEmployeeRequest(string Email, string FullName, string Password, string Role);
/// <summary>
/// Solicitud para cambiar el rol de un empleado.
/// </summary>
public sealed record ChangeEmployeeRoleRequest(string Role);
/// <summary>Datos editables de un perfil: nombre, correo y, opcionalmente, una nueva contraseña.</summary>
public sealed record UpdateEmployeeRequest(string FullName, string Email, string? NewPassword);
/// <summary>
/// Solicitud para activar o desactivar un empleado.
/// </summary>
public sealed record ChangeEmployeeStatusRequest(bool IsActive);
/// <summary>
/// Registro de auditoría: quién hizo qué acción sobre qué entidad, con valores anteriores y nuevos en JSON e IP.
/// </summary>
public sealed record AuditLogResponse(Guid Id, Guid? UserId, string Action, string EntityType, Guid? EntityId, string? OldValuesJson, string? NewValuesJson, string? IpAddress, DateTimeOffset CreatedAt);

/// <summary>
/// Endpoints HTTP de gestión de empleados (crear, cambiar rol, activar/desactivar) y consulta de la auditoría.
/// </summary>
public static class UserManagementEndpoints
{
    /// <summary>
    /// Registra el grupo /api/users y la ruta GET /api/audit, ambos con la política "AdministratorOrOwner".
    /// </summary>
    public static void MapUserManagementEndpoints(this WebApplication app)
    {
        var users = app.MapGroup("/api/users").RequireAuthorization("AdministratorOrOwner").WithTags("Users");
        users.MapGet("", ListAsync);
        users.MapPost("", CreateAsync);
        users.MapPatch("/{id:guid}", UpdateAsync);
        users.MapPatch("/{id:guid}/role", ChangeRoleAsync);
        users.MapPatch("/{id:guid}/status", ChangeStatusAsync);

        app.MapGet("/api/audit", ListAuditAsync)
            .RequireAuthorization("AdministratorOrOwner")
            .WithTags("Auditing");
    }

    /// <summary>
    /// Lista los usuarios del negocio ordenados por nombre, con sus roles.
    /// </summary>
    /// <remarks>
    /// GET /api/users. Política "AdministratorOrOwner". Solo lectura; incluye usuarios inactivos.
    /// </remarks>
    private static async Task<IResult> ListAsync(AppDbContext db, UserManager<ApplicationUser> manager, CancellationToken ct)
    {
        var users = await db.Users.AsNoTracking().OrderBy(x => x.FullName).ToListAsync(ct);
        var result = new List<EmployeeResponse>(users.Count);
        foreach (var user in users)
            result.Add(new EmployeeResponse(user.Id, user.Email ?? string.Empty, user.FullName, (await manager.GetRolesAsync(user)).ToArray(), user.IsActive, user.CreatedAt));
        return Results.Ok(result);
    }

    /// <summary>
    /// Crea un empleado en el negocio actual con ASP.NET Identity y le asigna su rol.
    /// </summary>
    /// <remarks>
    /// POST /api/users. Política "AdministratorOrOwner". Correo, nombre, contraseña y rol válido son obligatorios.
    /// Un ADMINISTRATOR solo puede crear cajeros; crear ADMINISTRATOR u OWNER exige ser OWNER.
    /// Los errores de Identity (contraseña débil, correo duplicado) se traducen al español.
    /// Registra auditoría USER_CREATED y devuelve 201 Created con el empleado.
    /// </remarks>
    private static async Task<IResult> CreateAsync(
        CreateEmployeeRequest request,
        AppDbContext db,
        UserManager<ApplicationUser> manager,
        ICurrentTenant tenant,
        ICurrentUser currentUser,
        IHttpContextAccessor http,
        IClock clock,
        CancellationToken ct)
    {
        if (tenant.TenantId is null || currentUser.UserId is null)
            throw new ForbiddenException("Se requiere un usuario autenticado del negocio.");
        var role = NormalizeRole(request.Role);
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.FullName) || string.IsNullOrWhiteSpace(request.Password) || role is null)
            throw new ValidationAppException("Los datos del empleado no son válidos.", new Dictionary<string, string[]> { ["employee"] = ["Correo, nombre, contraseña y rol son obligatorios."] });
        if (role != RoleNames.Cashier && !http.HttpContext!.User.IsInRole(RoleNames.Owner))
            throw new ForbiddenException("Solo el propietario puede crear administradores o propietarios.");

        var fullName = NormalizeName(request.FullName)
            ?? throw new ValidationAppException("El nombre no es válido.", new Dictionary<string, string[]> { ["fullName"] = [NameRule] });

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(), TenantId = tenant.TenantId.Value, Email = request.Email.Trim(), UserName = request.Email.Trim(),
            FullName = fullName, IsActive = true, CreatedAt = clock.UtcNow, UpdatedAt = clock.UtcNow
        };
        var creation = await manager.CreateAsync(user, request.Password);
        if (!creation.Succeeded)
            throw new ValidationAppException("No se pudo crear el empleado.", creation.Errors.GroupBy(x => x.Code).ToDictionary(x => x.Key, x => x.Select(TranslateIdentityError).ToArray()));
        var roleResult = await manager.AddToRoleAsync(user, role);
        if (!roleResult.Succeeded)
            throw new ValidationAppException("No se pudo asignar el rol.", roleResult.Errors.GroupBy(x => x.Code).ToDictionary(x => x.Key, x => x.Select(TranslateIdentityError).ToArray()));

        db.AuditLogs.Add(CreateAudit(tenant.TenantId.Value, currentUser.UserId.Value, "USER_CREATED", "User", user.Id, null, new { user.Email, user.FullName, Role = role }, http, clock));
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/users/{user.Id}", new EmployeeResponse(user.Id, user.Email!, user.FullName, [role], true, user.CreatedAt));
    }

    /// <summary>
    /// Edita el perfil de un empleado: nombre (solo letras y espacios), correo y, si se envía, una nueva contraseña.
    /// </summary>
    /// <remarks>
    /// PATCH /api/users/{id} (rol: AdministratorOrOwner). Un administrador solo puede editar cajeros y su propio perfil;
    /// los administradores y propietarios los edita el propietario. Si cambia la contraseña, cierra las sesiones abiertas
    /// del empleado (revoca sus refresh tokens). Registra USER_UPDATED en auditoría.
    /// </remarks>
    private static async Task<IResult> UpdateAsync(
        Guid id,
        UpdateEmployeeRequest request,
        AppDbContext db,
        UserManager<ApplicationUser> manager,
        ICurrentTenant tenant,
        ICurrentUser currentUser,
        IHttpContextAccessor http,
        IClock clock,
        CancellationToken ct)
    {
        if (tenant.TenantId is null || currentUser.UserId is null)
            throw new ForbiddenException("Se requiere un usuario autenticado del negocio.");
        var fullName = NormalizeName(request.FullName)
            ?? throw new ValidationAppException("El nombre no es válido.", new Dictionary<string, string[]> { ["fullName"] = [NameRule] });
        var email = request.Email?.Trim() ?? string.Empty;
        if (email.Length == 0 || !email.Contains('@'))
            throw new ValidationAppException("El correo no es válido.", new Dictionary<string, string[]> { ["email"] = ["Escribe un correo válido."] });

        var user = await db.Users.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (user is null) throw new NotFoundException("Empleado no encontrado.");
        var roles = await manager.GetRolesAsync(user);
        var isOwner = http.HttpContext!.User.IsInRole(RoleNames.Owner);
        if (!isOwner && id != currentUser.UserId.Value && (roles.Contains(RoleNames.Owner) || roles.Contains(RoleNames.Administrator)))
            throw new ForbiddenException("Solo el propietario puede editar administradores o propietarios.");

        var before = new { user.FullName, user.Email };
        if (!string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase))
        {
            // Correo y usuario son el mismo valor; Identity rechaza el cambio si ya existe otro usuario con ese correo.
            var emailResult = await manager.SetEmailAsync(user, email);
            if (emailResult.Succeeded) emailResult = await manager.SetUserNameAsync(user, email);
            if (!emailResult.Succeeded)
                throw new ValidationAppException("No se pudo cambiar el correo.", emailResult.Errors.GroupBy(x => x.Code).ToDictionary(x => x.Key, x => x.Select(TranslateIdentityError).ToArray()));
        }

        var passwordChanged = false;
        if (!string.IsNullOrWhiteSpace(request.NewPassword))
        {
            // Se valida antes de quitar la contraseña actual, para no dejar al usuario sin contraseña si la nueva no cumple.
            foreach (var validator in manager.PasswordValidators)
            {
                var check = await validator.ValidateAsync(manager, user, request.NewPassword);
                if (!check.Succeeded)
                    throw new ValidationAppException("La nueva contraseña no es válida.", check.Errors.GroupBy(x => x.Code).ToDictionary(x => x.Key, x => x.Select(TranslateIdentityError).ToArray()));
            }
            var removed = await manager.RemovePasswordAsync(user);
            var added = removed.Succeeded ? await manager.AddPasswordAsync(user, request.NewPassword) : removed;
            if (!added.Succeeded)
                throw new ValidationAppException("No se pudo cambiar la contraseña.", added.Errors.GroupBy(x => x.Code).ToDictionary(x => x.Key, x => x.Select(TranslateIdentityError).ToArray()));
            var now = clock.UtcNow;
            foreach (var token in await db.RefreshTokens.Where(x => x.UserId == user.Id && x.RevokedAt == null).ToListAsync(ct))
                token.RevokedAt = now;
            passwordChanged = true;
        }

        user.FullName = fullName;
        user.UpdatedAt = clock.UtcNow;
        await manager.UpdateAsync(user);
        db.AuditLogs.Add(CreateAudit(tenant.TenantId.Value, currentUser.UserId.Value, "USER_UPDATED", "User", user.Id, before, new { user.FullName, user.Email, PasswordChanged = passwordChanged }, http, clock));
        await db.SaveChangesAsync(ct);
        return Results.Ok(new EmployeeResponse(user.Id, user.Email ?? string.Empty, user.FullName, roles.ToArray(), user.IsActive, user.CreatedAt));
    }

    /// <summary>Mensaje de la regla de nombres, usado en las validaciones de crear y editar.</summary>
    private const string NameRule = "El nombre solo puede tener letras y espacios (sin números ni símbolos), entre 2 y 80 caracteres.";

    /// <summary>Letras de cualquier idioma (incluye tildes y ñ) separadas por un solo espacio.</summary>
    private static readonly Regex NamePattern = new(@"^\p{L}+(?: \p{L}+)*$", RegexOptions.Compiled);

    /// <summary>
    /// Limpia el nombre (quita espacios repetidos y en los extremos) y lo valida: solo letras y espacios, 2 a 80 caracteres.
    /// Devuelve el nombre limpio o null si no es válido.
    /// </summary>
    private static string? NormalizeName(string? value)
    {
        var name = string.Join(' ', (value ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        return name.Length is >= 2 and <= 80 && NamePattern.IsMatch(name) ? name : null;
    }

    /// <summary>
    /// Reemplaza los roles de un empleado por el rol indicado.
    /// </summary>
    /// <remarks>
    /// PATCH /api/users/{id}/role. Política "AdministratorOrOwner". Nadie puede cambiar su propio rol.
    /// Solo un OWNER puede asignar ADMINISTRATOR/OWNER o modificar a quien ya lo es; un ADMINISTRATOR solo maneja cajeros.
    /// Quita todos los roles anteriores y agrega el nuevo; registra auditoría USER_ROLE_CHANGED y devuelve el empleado.
    /// </remarks>
    private static async Task<IResult> ChangeRoleAsync(
        Guid id,
        ChangeEmployeeRoleRequest request,
        AppDbContext db,
        UserManager<ApplicationUser> manager,
        ICurrentTenant tenant,
        ICurrentUser currentUser,
        IHttpContextAccessor http,
        IClock clock,
        CancellationToken ct)
    {
        if (tenant.TenantId is null || currentUser.UserId is null)
            throw new ForbiddenException("Se requiere un usuario autenticado del negocio.");
        var role = NormalizeRole(request.Role);
        if (role is null)
            throw new ValidationAppException("El rol no es válido.", new Dictionary<string, string[]> { ["role"] = ["Usa propietario (OWNER), administrador (ADMINISTRATOR) o cajero (CASHIER)."] });
        if (id == currentUser.UserId.Value)
            throw new ValidationAppException("No puedes cambiar tu propio rol.", new Dictionary<string, string[]> { ["role"] = ["Pide a otro propietario que cambie tu rol."] });
        var isOwner = http.HttpContext!.User.IsInRole(RoleNames.Owner);
        if (role != RoleNames.Cashier && !isOwner)
            throw new ForbiddenException("Solo el propietario puede asignar los roles de administrador o propietario.");
        var user = await db.Users.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (user is null) throw new NotFoundException("Empleado no encontrado.");
        var oldRoles = await manager.GetRolesAsync(user);
        if (!isOwner && (oldRoles.Contains(RoleNames.Owner) || oldRoles.Contains(RoleNames.Administrator)))
            throw new ForbiddenException("Solo el propietario puede modificar administradores o propietarios.");
        var result = await manager.RemoveFromRolesAsync(user, oldRoles);
        if (!result.Succeeded) throw new ValidationAppException("No se pudo actualizar el rol.", new Dictionary<string, string[]> { ["role"] = ["Identity no pudo actualizar el rol."] });
        result = await manager.AddToRoleAsync(user, role);
        if (!result.Succeeded) throw new ValidationAppException("No se pudo actualizar el rol.", new Dictionary<string, string[]> { ["role"] = ["Identity no pudo actualizar el rol."] });
        user.UpdatedAt = clock.UtcNow;
        db.AuditLogs.Add(CreateAudit(tenant.TenantId.Value, currentUser.UserId.Value, "USER_ROLE_CHANGED", "User", user.Id, new { Roles = oldRoles }, new { Role = role }, http, clock));
        await db.SaveChangesAsync(ct);
        return Results.Ok(new EmployeeResponse(user.Id, user.Email ?? string.Empty, user.FullName, [role], user.IsActive, user.CreatedAt));
    }

    /// <summary>
    /// Activa o desactiva un empleado.
    /// </summary>
    /// <remarks>
    /// PATCH /api/users/{id}/status. Política "AdministratorOrOwner". Nadie puede desactivarse a sí mismo y solo un OWNER
    /// puede cambiar el estado de administradores o propietarios. Si el estado ya es el pedido, responde sin cambios
    /// ni auditoría; si cambia, registra USER_ACTIVATED o USER_DEACTIVATED. Devuelve el empleado.
    /// </remarks>
    private static async Task<IResult> ChangeStatusAsync(
        Guid id,
        ChangeEmployeeStatusRequest request,
        AppDbContext db,
        UserManager<ApplicationUser> manager,
        ICurrentTenant tenant,
        ICurrentUser currentUser,
        IHttpContextAccessor http,
        IClock clock,
        CancellationToken ct)
    {
        if (tenant.TenantId is null || currentUser.UserId is null)
            throw new ForbiddenException("Se requiere un usuario autenticado del negocio.");
        if (id == currentUser.UserId.Value)
            throw new ValidationAppException("No puedes desactivar tu propio usuario.", new Dictionary<string, string[]> { ["user"] = ["El usuario actualmente conectado no se puede desactivar."] });

        var user = await db.Users.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (user is null) throw new NotFoundException("Empleado no encontrado.");
        var roles = await manager.GetRolesAsync(user);
        if ((roles.Contains(RoleNames.Owner) || roles.Contains(RoleNames.Administrator)) && !http.HttpContext!.User.IsInRole(RoleNames.Owner))
            throw new ForbiddenException("Solo el propietario puede activar o desactivar administradores o propietarios.");
        if (user.IsActive == request.IsActive)
            return Results.Ok(new EmployeeResponse(user.Id, user.Email ?? string.Empty, user.FullName, roles.ToArray(), user.IsActive, user.CreatedAt));

        var previous = user.IsActive;
        user.IsActive = request.IsActive;
        user.UpdatedAt = clock.UtcNow;
        db.AuditLogs.Add(CreateAudit(tenant.TenantId.Value, currentUser.UserId.Value,
            request.IsActive ? "USER_ACTIVATED" : "USER_DEACTIVATED", "User", user.Id,
            new { IsActive = previous }, new { IsActive = request.IsActive }, http, clock));
        await db.SaveChangesAsync(ct);
        return Results.Ok(new EmployeeResponse(user.Id, user.Email ?? string.Empty, user.FullName, roles.ToArray(), user.IsActive, user.CreatedAt));
    }
    /// <summary>
    /// Lista paginada de la auditoría del negocio, de la más reciente a la más antigua.
    /// </summary>
    /// <remarks>
    /// GET /api/audit?page=&amp;pageSize=. Política "AdministratorOrOwner". Solo lectura.
    /// page mínimo 1; pageSize por defecto 50, entre 1 y 100. El orden y la paginación se hacen en memoria.
    /// </remarks>
    private static async Task<IResult> ListAuditAsync(int? page, int? pageSize, AppDbContext db, CancellationToken ct)
    {
        var safePage = Math.Max(1, page ?? 1);
        var safeSize = Math.Clamp(pageSize ?? 50, 1, 100);
        var logs = (await db.AuditLogs.AsNoTracking().ToListAsync(ct))
            .OrderByDescending(x => x.CreatedAt)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .Select(x => new AuditLogResponse(x.Id, x.UserId, x.Action, x.EntityType, x.EntityId, x.OldValuesJson, x.NewValuesJson, x.IpAddress, x.CreatedAt))
            .ToList();
        return Results.Ok(logs);
    }

    /// <summary>
    /// Construye un registro de auditoría con los valores anterior/nuevo serializados a JSON y la IP del cliente.
    /// Solo crea la entidad; quien llama la agrega al DbContext y guarda.
    /// </summary>
    private static AuditLog CreateAudit(Guid tenantId, Guid userId, string action, string entityType, Guid entityId, object? oldValues, object? newValues, IHttpContextAccessor http, IClock clock) =>
        new()
        {
            Id = Guid.NewGuid(), TenantId = tenantId, UserId = userId, Action = action, EntityType = entityType, EntityId = entityId,
            OldValuesJson = oldValues is null ? null : JsonSerializer.Serialize(oldValues),
            NewValuesJson = newValues is null ? null : JsonSerializer.Serialize(newValues),
            IpAddress = http.HttpContext?.Connection.RemoteIpAddress?.ToString(), CreatedAt = clock.UtcNow
        };

    /// <summary>
    /// Traduce al español los códigos de error más comunes de ASP.NET Identity; para los demás usa la descripción original.
    /// </summary>
    private static string TranslateIdentityError(IdentityError error) => error.Code switch
    {
        "PasswordTooShort" => "La contraseña debe tener al menos 10 caracteres.",
        "PasswordRequiresNonAlphanumeric" => "La contraseña debe incluir al menos un carácter especial.",
        "PasswordRequiresDigit" => "La contraseña debe incluir al menos un número.",
        "PasswordRequiresLower" => "La contraseña debe incluir al menos una letra minúscula.",
        "PasswordRequiresUpper" => "La contraseña debe incluir al menos una letra mayúscula.",
        "DuplicateUserName" or "DuplicateEmail" => "Ya existe un usuario con ese correo.",
        _ => error.Description
    };
    /// <summary>
    /// Normaliza el rol recibido (recorta y pasa a mayúsculas) y devuelve el nombre canónico, o null si no es OWNER,
    /// ADMINISTRATOR ni CASHIER.
    /// </summary>
    private static string? NormalizeRole(string? role) => role?.Trim().ToUpperInvariant() switch
    {
        RoleNames.Owner => RoleNames.Owner,
        RoleNames.Administrator => RoleNames.Administrator,
        RoleNames.Cashier => RoleNames.Cashier,
        _ => null
    };
}