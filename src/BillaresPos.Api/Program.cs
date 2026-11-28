// Program.cs — Punto de arranque de la API de BillaresPos (POS para billares y bares, multi-tenant).
// Aquí se configura todo el host: logging con Serilog, opciones y autenticación JWT, políticas de
// autorización por rol (OwnerOnly, AdministratorOrOwner, CashierOrAbove), Hangfire para trabajos en
// segundo plano, SignalR, CORS, el pipeline de middlewares y las migraciones/seed de la base de datos.
// Los endpoints de auth, tenants, users, compras, ventas, productos e inventario están definidos en
// línea en este archivo; los demás módulos (billar, caja, dashboard, reportes, notificaciones, etc.)
// viven en sus carpetas y se registran con los métodos de extensión app.Map...Endpoints().
// Al final se registran los trabajos recurrentes de Hangfire (reportes, reintento de PDFs, alertas).
using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using BillaresPos.Api.Auth;
using BillaresPos.Api.Billiards;
using BillaresPos.Api.CashManagement;
using BillaresPos.Api.Dashboard;
using BillaresPos.Api.Errors;
using BillaresPos.Api.Inventory;
using BillaresPos.Api.Jobs;
using BillaresPos.Api.Notifications;
using BillaresPos.Api.Tenancy;
using BillaresPos.Api.Users;
using BillaresPos.Api.Products;
using BillaresPos.Api.Reports;
using BillaresPos.Api.Purchases;
using BillaresPos.Api.Sales;
using BillaresPos.Application.Common;
using BillaresPos.Application.Common.Abstractions;
using BillaresPos.Domain.Auditing;
using BillaresPos.Domain.Identity;
using BillaresPos.Domain.Inventory;
using BillaresPos.Domain.Products;
using BillaresPos.Domain.Purchases;
using BillaresPos.Domain.Reports;
using BillaresPos.Domain.Notifications;
using BillaresPos.Domain.Sales;
using BillaresPos.Application.Common.Exceptions;
using BillaresPos.Infrastructure;
using BillaresPos.Infrastructure.Identity;
using BillaresPos.Infrastructure.Persistence;
using FluentValidation;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Serilog: lee la configuración desde appsettings y los servicios registrados, enriquece con el
// contexto del log (LogContext) y escribe en consola.
builder.Host.UseSerilog((context, services, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .WriteTo.Console());

// Opciones JWT: se enlazan desde la sección de configuración y se validan al arrancar.
// Si la clave de firma falta o tiene menos de 32 caracteres, la app no inicia (falla rápido).
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwtOptions.SigningKey) || jwtOptions.SigningKey.Length < 32)
{
    throw new InvalidOperationException("Jwt:SigningKey debe estar configurada y tener al menos 32 caracteres.");
}

// JSON: los enums se serializan/deserializan como texto (p. ej. "Cash") en lugar de números.
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Servicios por petición: tenant actual (lo llena TenantResolutionMiddleware), usuario actual,
// emisión de tokens y el seeder de datos de desarrollo/demo.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CurrentTenant>();
builder.Services.AddScoped<ICurrentTenant>(sp => sp.GetRequiredService<CurrentTenant>());
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<DevelopmentDataSeeder>();

// Clases de trabajos en segundo plano (PDFs, entrega de notificaciones, alertas de inventario)
// y el servicio que crea notificaciones; Hangfire las resuelve desde el contenedor.
builder.Services.AddScoped<PdfGenerationJobs>();
    builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<NotificationJobs>();
builder.Services.AddScoped<InventoryAlertJobs>();
// Hangfire: usa PostgreSQL (DefaultConnection) como almacenamiento de trabajos y levanta un servidor
// que los procesa. En el entorno "Testing" no se registra, por eso los endpoints lo piden opcionalmente.
var hangfireConnection = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Se requiere DefaultConnection para Hangfire.");
if (!builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddHangfire(configuration => configuration
        .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
        .UseSimpleAssemblyNameTypeSerializer()
        .UseRecommendedSerializerSettings()
        .UsePostgreSqlStorage(options => options.UseNpgsqlConnection(hangfireConnection)));
    builder.Services.AddHangfireServer();
}
// Persistencia: registra el DbContext sobre PostgreSQL salvo en "Testing" (las pruebas usan su propio
// proveedor). AddInfrastructure registra el resto de servicios de infraestructura.
if (!builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddPostgresPersistence(builder.Configuration);
}
builder.Services.AddInfrastructure(builder.Configuration);
// Políticas de autorización por rol, de más restrictiva a más amplia:
// OwnerOnly (solo dueño), AdministratorOrOwner (admin o dueño), CashierOrAbove (cualquier rol del negocio).
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("OwnerOnly", policy => policy.RequireRole(RoleNames.Owner));
    options.AddPolicy("AdministratorOrOwner", policy => policy.RequireRole(RoleNames.Owner, RoleNames.Administrator));
    options.AddPolicy("CashierOrAbove", policy => policy.RequireRole(RoleNames.Owner, RoleNames.Administrator, RoleNames.Cashier));
});
// Registra todos los validadores de FluentValidation definidos en este ensamblado.
builder.Services.AddValidatorsFromAssemblyContaining<Program>();

// Autenticación JWT Bearer: valida emisor, audiencia, firma (clave simétrica) y expiración con 30 s
// de tolerancia. El claim NameIdentifier se usa como nombre y ClaimTypes.Role para los roles.
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = ClaimTypes.NameIdentifier,
            RoleClaimType = ClaimTypes.Role
        };
    });

// OpenAPI (documento expuesto solo en desarrollo) y SignalR para comunicación en tiempo real.
builder.Services.AddOpenApi();
builder.Services.AddSignalR();
// CORS: política "Frontend" con los orígenes de Cors:AllowedOrigins; en desarrollo, si no hay ninguno,
// se permite el servidor de Vite (localhost:5173). Permite credenciales, cualquier header y método.
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
if (allowedOrigins.Length == 0 && builder.Environment.IsDevelopment()) allowedOrigins = ["http://localhost:5173"];
builder.Services.AddCors(options => options.AddPolicy("Frontend", policy => policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

var app = builder.Build();

// Primer middleware: traduce las excepciones de la aplicación (validación, no encontrado, prohibido...)
// a respuestas HTTP; por eso los endpoints pueden simplemente lanzar excepciones.
app.UseMiddleware<ExceptionHandlingMiddleware>();

// Base de datos al arrancar: en desarrollo expone OpenAPI y ejecuta el seeder de datos de prueba.
// En otros entornos aplica migraciones solo si Database:ApplyMigrations=true y, opcionalmente,
// siembra datos demo si Database:SeedDemoData=true.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<DevelopmentDataSeeder>().SeedAsync();
}
else if (app.Configuration.GetValue<bool>("Database:ApplyMigrations"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();

    if (app.Configuration.GetValue<bool>("Database:SeedDemoData"))
    {
        await scope.ServiceProvider.GetRequiredService<DevelopmentDataSeeder>().SeedAsync();
    }
}

// Pipeline HTTP. El orden importa: CORS -> autenticación (lee el JWT) -> resolución del tenant
// (necesita el usuario autenticado) -> autorización (políticas por rol). El dashboard de Hangfire
// solo se publica en desarrollo, en /hangfire.
app.UseHttpsRedirection();
app.UseCors("Frontend");
app.UseAuthentication();
app.UseMiddleware<TenantResolutionMiddleware>();
app.UseAuthorization();
if (app.Environment.IsDevelopment())
    app.UseHangfireDashboard("/hangfire");

// Registro de los módulos que viven en sus propias carpetas (cada uno define sus rutas y políticas):
// billar, caja, dashboard, inventario físico, reportes y sus PDFs, PDF de ventas, gestión de usuarios,
// notificaciones y su configuración, y la marca (branding) del negocio.
app.MapBilliardsEndpoints();
app.MapCashManagementEndpoints();
app.MapDashboardEndpoints();
app.MapPhysicalInventoryEndpoints();
app.MapReportEndpoints();
app.MapReportPdfEndpoints();
app.MapSalePdfEndpoints();
app.MapUserManagementEndpoints();
app.MapNotificationEndpoints();
app.MapNotificationSettingsEndpoints();
app.MapTenantBrandingEndpoints();

// Grupo /api/auth — Endpoints de autenticación. No tiene RequireAuthorization: son públicos.
var auth = app.MapGroup("/api/auth").WithTags("Auth");

// POST /api/auth/login — Inicia sesión con email + contraseña (público, sin política de rol).
// Busca usuarios activos de tenants activos con ese email (ignorando el filtro de tenant) y, si se
// envía TenantSlug, filtra por él; si no queda exactamente un candidato responde 401.
// Si la contraseña falla suma un intento fallido (AccessFailedAsync) y responde 401; si es correcta
// reinicia el contador, guarda el hash del refresh token y un AuditLog "LOGIN". Devuelve 200 con los tokens.
auth.MapPost("/login", async (
    LoginRequest request,
    AppDbContext dbContext,
    UserManager<ApplicationUser> userManager,
    ITokenService tokenService,
    Microsoft.Extensions.Options.IOptions<JwtOptions> tokenOptions,
    IClock clock,
    IHttpContextAccessor http,
    CancellationToken cancellationToken) =>
{
    var normalizedEmail = request.Email.Trim().ToUpperInvariant();
    var candidates = await dbContext.Users.IgnoreQueryFilters()
        .Where(x => x.NormalizedEmail == normalizedEmail && x.IsActive)
        .Join(dbContext.Tenants.AsNoTracking().Where(x => x.IsActive), user => user.TenantId, tenant => tenant.Id, (user, tenant) => new { User = user, Tenant = tenant })
        .Where(x => string.IsNullOrWhiteSpace(request.TenantSlug) || x.Tenant.Slug == request.TenantSlug)
        .ToListAsync(cancellationToken);
    if (candidates.Count != 1)
    {
        return Results.Unauthorized();
    }

    var candidate = candidates[0];
    var tenant = candidate.Tenant;
    var user = candidate.User;

    var passwordValid = await userManager.CheckPasswordAsync(user, request.Password);
    if (!passwordValid)
    {
        await userManager.AccessFailedAsync(user);
        return Results.Unauthorized();
    }
    await userManager.ResetAccessFailedCountAsync(user);

    var response = await tokenService.CreateTokenResponseAsync(user, cancellationToken);
    dbContext.RefreshTokens.Add(new RefreshToken
    {
        Id = Guid.NewGuid(),
        TenantId = user.TenantId,
        UserId = user.Id,
        TokenHash = tokenService.HashRefreshToken(response.RefreshToken),
        CreatedAt = clock.UtcNow,
        ExpiresAt = clock.UtcNow.AddDays(tokenOptions.Value.RefreshTokenDays)
    });
    dbContext.AuditLogs.Add(new AuditLog
    {
        Id = Guid.NewGuid(), TenantId = user.TenantId, UserId = user.Id, Action = "LOGIN", EntityType = "User", EntityId = user.Id,
        IpAddress = http.HttpContext?.Connection.RemoteIpAddress?.ToString(), CreatedAt = clock.UtcNow
    });
    await dbContext.SaveChangesAsync(cancellationToken);
    return Results.Ok(response);
});

// POST /api/auth/refresh — Renueva el access token usando un refresh token (público).
// Busca el refresh token por su hash; responde 401 si no existe, está revocado, expiró o el usuario
// está inactivo. Rota el token: revoca el actual, enlaza el nuevo (ReplacedByTokenHash) y lo guarda.
// Devuelve 200 con el nuevo par de tokens.
auth.MapPost("/refresh", async (
    RefreshTokenRequest request,
    AppDbContext dbContext,
    ITokenService tokenService,
    Microsoft.Extensions.Options.IOptions<JwtOptions> tokenOptions,
    IClock clock,
    CancellationToken cancellationToken) =>
{
    var hash = tokenService.HashRefreshToken(request.RefreshToken);
    var stored = await dbContext.RefreshTokens.IgnoreQueryFilters()
        .Include(x => x.User)
        .FirstOrDefaultAsync(x => x.TokenHash == hash, cancellationToken);
    if (stored is null || stored.RevokedAt is not null || stored.ExpiresAt <= clock.UtcNow || !stored.User.IsActive)
    {
        return Results.Unauthorized();
    }

    var response = await tokenService.CreateTokenResponseAsync(stored.User, cancellationToken);
    stored.RevokedAt = clock.UtcNow;
    stored.ReplacedByTokenHash = tokenService.HashRefreshToken(response.RefreshToken);
    dbContext.RefreshTokens.Add(new RefreshToken
    {
        Id = Guid.NewGuid(),
        TenantId = stored.TenantId,
        UserId = stored.UserId,
        TokenHash = stored.ReplacedByTokenHash,
        CreatedAt = clock.UtcNow,
        ExpiresAt = clock.UtcNow.AddDays(tokenOptions.Value.RefreshTokenDays)
    });
    await dbContext.SaveChangesAsync(cancellationToken);
    return Results.Ok(response);
});

// Grupo /api/tenants — Información del negocio. Requiere estar autenticado (cualquier rol, sin política).
var tenants = app.MapGroup("/api/tenants").RequireAuthorization().WithTags("Tenancy");
// GET /api/tenants/current — Devuelve el tenant resuelto para el usuario actual:
// Id, slug, zona horaria y moneda. Solo lectura, sin consultas adicionales.
tenants.MapGet("/current", (ICurrentTenant currentTenant) => Results.Ok(new
{
    currentTenant.TenantId,
    currentTenant.Slug,
    currentTenant.TimeZoneId,
    currentTenant.Currency
}));

// Grupo /api/users — Consulta de usuarios (rol: AdministratorOrOwner). La gestión completa de usuarios
// está en MapUserManagementEndpoints().
var users = app.MapGroup("/api/users").RequireAuthorization("AdministratorOrOwner").WithTags("Users");
// GET /api/users/{id} — Devuelve el perfil de un usuario del tenant actual (id, tenant, email, nombre
// y roles). Responde 404 si no existe (el filtro global de tenant limita la búsqueda al negocio).
users.MapGet("/{id:guid}", async (Guid id, AppDbContext dbContext, UserManager<ApplicationUser> userManager, CancellationToken cancellationToken) =>
{
    var user = await dbContext.Users.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    if (user is null)
    {
        return Results.NotFound();
    }

    var roles = await userManager.GetRolesAsync(user);
    return Results.Ok(new UserProfile(user.Id, user.TenantId, user.Email ?? string.Empty, user.FullName, roles.ToArray()));
});



// Grupo /api/purchases — Compras a proveedores (rol: AdministratorOrOwner).
var purchases = app.MapGroup("/api/purchases").RequireAuthorization("AdministratorOrOwner").WithTags("Purchases");

// POST /api/purchases — Registra una compra de mercancía (rol: AdministratorOrOwner).
// Valida que haya ítems, fecha, cantidades enteras > 0 y costos enteros >= 0, y que todos los productos
// existan y estén activos. En una transacción serializable: crea la compra y sus ítems, un movimiento
// de inventario tipo Purchase por ítem, suma el stock y recalcula el costo promedio ponderado.
// Tras confirmar, crea notificaciones para los dueños y encola su entrega. Devuelve 201 con el resumen.
purchases.MapPost("", async (
    CreatePurchaseRequest request,
    AppDbContext dbContext,
    ICurrentTenant currentTenant,
    ICurrentUser currentUser,
    IClock clock,
    IServiceProvider services,
    NotificationService notificationService,
    CancellationToken cancellationToken) =>
{
    if (currentTenant.TenantId is null || currentUser.UserId is null)
    {
        throw new ForbiddenException("Se requiere un usuario autenticado del negocio.");
    }

    if (request.Items is null || request.Items.Count == 0 ||
        request.PurchaseDate == default ||
        request.Items.Any(x => x.Quantity <= 0 || decimal.Truncate(x.Quantity) != x.Quantity || x.UnitCost < 0 || decimal.Truncate(x.UnitCost) != x.UnitCost))
    {
        throw new ValidationAppException(
            "Los datos de la compra no son válidos.",
            new Dictionary<string, string[]>
            {
                ["purchase"] = ["Agrega al menos un producto. La fecha, la cantidad y el costo unitario deben ser válidos."]
            });
    }

    await using var transaction = await dbContext.Database.BeginTransactionAsync(
        System.Data.IsolationLevel.Serializable, cancellationToken);

    var productIds = request.Items.Select(x => x.ProductId).Distinct().ToArray();
    var productsById = await dbContext.Products
        .Where(x => productIds.Contains(x.Id) && x.IsActive)
        .ToDictionaryAsync(x => x.Id, cancellationToken);

    if (productsById.Count != productIds.Length)
    {
        throw new NotFoundException("Uno o más productos no existen en el negocio.");
    }

    var purchase = new Purchase
    {
        Id = Guid.NewGuid(),
        TenantId = currentTenant.TenantId.Value,
        Supplier = string.IsNullOrWhiteSpace(request.Supplier) ? null : request.Supplier.Trim(),
        InvoiceReference = string.IsNullOrWhiteSpace(request.InvoiceReference) ? null : request.InvoiceReference.Trim(),
        PurchaseDate = request.PurchaseDate,
        CreatedByUserId = currentUser.UserId.Value,
        CreatedAt = clock.UtcNow
    };

    var aggregated = request.Items
        .GroupBy(x => x.ProductId)
        .ToDictionary(
            group => group.Key,
            group => new
            {
                Quantity = group.Sum(x => x.Quantity),
                TotalCost = group.Sum(x => x.Quantity * x.UnitCost)
            });

    foreach (var item in request.Items)
    {
        var subtotal = item.Quantity * item.UnitCost;
        purchase.Items.Add(new PurchaseItem
        {
            Id = Guid.NewGuid(),
            TenantId = purchase.TenantId,
            PurchaseId = purchase.Id,
            ProductId = item.ProductId,
            Quantity = item.Quantity,
            UnitCost = item.UnitCost,
            Subtotal = subtotal
        });

        dbContext.InventoryMovements.Add(new InventoryMovement
        {
            Id = Guid.NewGuid(),
            TenantId = purchase.TenantId,
            ProductId = item.ProductId,
            MovementType = InventoryMovementType.Purchase,
            Quantity = item.Quantity,
            UnitCost = item.UnitCost,
            ReferenceType = "Purchase",
            ReferenceId = purchase.Id,
            CreatedByUserId = purchase.CreatedByUserId,
            CreatedAt = purchase.CreatedAt
        });
    }

    foreach (var (productId, aggregate) in aggregated)
    {
        var product = productsById[productId];
        var previousValue = product.CurrentStock * product.AverageCost;
        var newStock = product.CurrentStock + aggregate.Quantity;
        product.AverageCost = newStock == 0
            ? 0
            : decimal.Round((previousValue + aggregate.TotalCost) / newStock, 2, MidpointRounding.ToEven);
        product.CurrentStock = newStock;
    }

    purchase.Total = purchase.Items.Sum(x => x.Subtotal);
    dbContext.Purchases.Add(purchase);
    await dbContext.SaveChangesAsync(cancellationToken);
    await transaction.CommitAsync(cancellationToken);

    var notificationIds = await notificationService.CreateForOwnersAsync(
        purchase.TenantId, NotificationType.PurchaseCompleted,
        "Compra recibida",
        $"Se registró una compra por {ColombianFormat.Number(purchase.Total)} COP con {purchase.Items.Count} producto(s). El inventario fue actualizado.",
        "Purchase", purchase.Id, purchase.CreatedAt, null, cancellationToken);
    await dbContext.SaveChangesAsync(cancellationToken);
    if (services.GetService<IBackgroundJobClient>() is { } backgroundJobs)
    {
        foreach (var notificationId in notificationIds)
            backgroundJobs.Enqueue<NotificationJobs>(job => job.DeliverAsync(notificationId));
    }

    return Results.Created($"/api/purchases/{purchase.Id}",
        new PurchaseResponse(purchase.Id, purchase.PurchaseDate, purchase.Total, purchase.Items.Count));
});


// Grupo /api/sales — Ventas del punto de venta (rol base: CashierOrAbove; algunas rutas exigen más).
var sales = app.MapGroup("/api/sales").RequireAuthorization("CashierOrAbove").WithTags("Sales");

// GET /api/sales — Historial de ventas cerradas para el panel de administración (rol: AdministratorOrOwner).
// Filtros opcionales: from/to (fechas locales del negocio), userId (cajero), status (Completed/Cancelled) y
// search (número de venta o nombre del cliente). Paginado en el servidor (page, pageSize hasta 100), de la más reciente
// a la más antigua. Cada fila trae cajero, cliente, mesa (si vino de una mesa), número de productos y medios de pago.
// También devuelve el total vendido de todas las ventas completadas que cumplen el filtro (no solo de la página).
sales.MapGet("", async (
    DateOnly? from, DateOnly? to, Guid? userId, string? status, string? search, int? page, int? pageSize,
    AppDbContext db, ICurrentTenant currentTenant, CancellationToken ct) =>
{
    if (currentTenant.TenantId is null) throw new ForbiddenException("Se requiere un negocio.");
    var tenant = await db.Tenants.AsNoTracking().SingleAsync(x => x.Id == currentTenant.TenantId.Value, ct);
    TimeZoneInfo timeZone;
    try { timeZone = TimeZoneInfo.FindSystemTimeZoneById(tenant.TimeZoneId); }
    catch (TimeZoneNotFoundException) { timeZone = TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time"); }
    // Convierte una fecha local del negocio (00:00) a UTC para filtrar por CreatedAt.
    DateTimeOffset ToUtc(DateOnly day) => new(TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), timeZone));

    var query = db.Sales.AsNoTracking();
    if (from is not null) { var fromUtc = ToUtc(from.Value); query = query.Where(x => x.CreatedAt >= fromUtc); }
    if (to is not null) { var toUtc = ToUtc(to.Value.AddDays(1)); query = query.Where(x => x.CreatedAt < toUtc); }
    if (userId is not null) query = query.Where(x => x.UserId == userId);
    if (Enum.TryParse<SaleStatus>(status, true, out var saleStatus)) query = query.Where(x => x.Status == saleStatus);
    if (!string.IsNullOrWhiteSpace(search))
    {
        var term = search.Trim().TrimStart('#');
        query = long.TryParse(term, out var number)
            ? query.Where(x => x.SequentialNumber == number)
            : query.Where(x => x.CustomerName != null && EF.Functions.ILike(x.CustomerName, $"%{term}%"));
    }

    var safeSize = Math.Clamp(pageSize ?? 20, 1, 100);
    var safePage = Math.Max(1, page ?? 1);
    var total = await query.CountAsync(ct);
    var totalAmount = await query.Where(x => x.Status == SaleStatus.Completed).SumAsync(x => (decimal?)x.Total, ct) ?? 0;
    var rows = await query.OrderByDescending(x => x.CreatedAt)
        .Skip((safePage - 1) * safeSize).Take(safeSize)
        .Select(x => new { x.Id, x.SequentialNumber, x.CreatedAt, x.Status, x.Total, x.UserId, x.CustomerName, x.Notes, ItemCount = x.Items.Count, Methods = x.Payments.Select(p => p.Method).Distinct().ToList() })
        .ToListAsync(ct);

    // Nombres de cajeros y mesas de la página en dos consultas (no una por fila).
    var userIds = rows.Select(x => x.UserId).Distinct().ToArray();
    var cashiers = await db.Users.AsNoTracking().Where(x => userIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.FullName, ct);
    const string sessionPrefix = "Billiard session ";
    var sessionBySale = rows
        .Where(x => x.Notes != null && x.Notes.StartsWith(sessionPrefix) && Guid.TryParse(x.Notes[sessionPrefix.Length..], out _))
        .ToDictionary(x => x.Id, x => Guid.Parse(x.Notes![sessionPrefix.Length..]));
    var sessionIds = sessionBySale.Values.Distinct().ToArray();
    var tableBySession = await db.BilliardSessions.AsNoTracking().Where(x => sessionIds.Contains(x.Id))
        .Join(db.BilliardTables.AsNoTracking(), session => session.BilliardTableId, table => table.Id, (session, table) => new { session.Id, table.Name })
        .ToDictionaryAsync(x => x.Id, x => x.Name, ct);

    var items = rows.Select(x => new SaleListItemResponse(
        x.Id, x.SequentialNumber, x.CreatedAt, x.Status.ToString(), x.Total,
        cashiers.GetValueOrDefault(x.UserId, "Usuario eliminado"), x.CustomerName,
        sessionBySale.TryGetValue(x.Id, out var sid) ? tableBySession.GetValueOrDefault(sid) : null,
        x.ItemCount, x.Methods.Select(m => m.ToString()).ToList())).ToList();
    return Results.Ok(new SaleListResponse(items, total, safePage, safeSize, totalAmount));
}).RequireAuthorization("AdministratorOrOwner");

// GET /api/sales/{id} — Detalle de una venta (rol: CashierOrAbove), p. ej. para mostrar o reimprimir el recibo.
// Incluye ítems, pagos, nombre del cajero y, si la venta viene de una mesa de billar, el nombre de la
// mesa, los minutos cobrados y las horas de inicio/fin de la sesión. Responde 404 si no existe.
sales.MapGet("/{id:guid}", async (Guid id, AppDbContext db, CancellationToken ct) =>
{
    var sale = await db.Sales.AsNoTracking()
        .Include(x => x.Items)
        .Include(x => x.Payments)
        .SingleOrDefaultAsync(x => x.Id == id, ct);
    if (sale is null) throw new NotFoundException("Venta no encontrada.");

    var cashierName = await db.Users.AsNoTracking()
        .Where(x => x.Id == sale.UserId && x.TenantId == sale.TenantId)
        .Select(x => x.FullName)
        .SingleOrDefaultAsync(ct);

    int? billiardMinutes = sale.Items
        .Where(x => x.ItemType == SaleItemType.BilliardTime)
        .Select(x => (int?)x.Quantity)
        .FirstOrDefault();

    var billiard = await BilliardSaleLookup.FindAsync(db, sale, ct);

    return Results.Ok(new SaleDetailResponse(
        sale.Id,
        sale.SequentialNumber,
        sale.CreatedAt,
        sale.Status.ToString(),
        sale.Subtotal,
        sale.Discount,
        sale.Total,
        cashierName,
        sale.CustomerName,
        billiard?.TableName,
        billiardMinutes,
        sale.Items.OrderBy(x => x.Id).Select(x => new SaleDetailItemResponse(
            x.DescriptionSnapshot, x.Quantity, x.UnitPrice, x.Subtotal, x.ItemType.ToString())).ToList(),
        sale.Payments.Select(x => new SaleDetailPaymentResponse(x.Method.ToString(), x.Amount)).ToList(),
        billiard?.StartedAtUtc,
        billiard?.EndedAtUtc));
});
// POST /api/sales — Registra una venta directa de productos del punto de venta (rol: CashierOrAbove).
// Valida cantidades y pagos enteros positivos, descuento entero >= 0 y no mayor al subtotal, stock
// suficiente y que la suma de pagos sea igual al total. Usa el precio de venta actual del producto.
// En una transacción serializable: asigna el consecutivo (MAX + 1), la asocia al turno de caja abierto
// del usuario (si hay), descuenta stock, crea movimientos de inventario tipo Sale, registra el documento
// PDF pendiente y crea notificaciones para los dueños. Después encola el PDF del recibo, la revisión de
// alertas de inventario y la entrega de notificaciones (tras el PDF). Devuelve 201 con el resumen.
sales.MapPost("", async (
    CreateSaleRequest request,
    AppDbContext dbContext,
    ICurrentTenant currentTenant,
    ICurrentUser currentUser,
    IClock clock,
    NotificationService notificationService,
    IServiceProvider services,
    CancellationToken cancellationToken) =>
{
    if (currentTenant.TenantId is null || currentUser.UserId is null)
    {
        throw new ForbiddenException("Se requiere un usuario autenticado del negocio.");
    }

    if (request.Items is null || request.Items.Count == 0 ||
        request.Payments is null || request.Payments.Count == 0 ||
        request.Discount < 0 ||
        request.Items.Any(x => x.Quantity <= 0 || decimal.Truncate(x.Quantity) != x.Quantity) ||
        request.Payments.Any(x => x.Amount <= 0 || decimal.Truncate(x.Amount) != x.Amount) ||
        decimal.Truncate(request.Discount) != request.Discount)
    {
        throw new ValidationAppException(
            "Los datos de la venta no son válidos.",
            new Dictionary<string, string[]>
            {
                ["sale"] = ["Agrega al menos un producto y un pago. Las cantidades, los pagos y el descuento deben ser positivos o cero."]
            });
    }

    await using var transaction = await dbContext.Database.BeginTransactionAsync(
        System.Data.IsolationLevel.Serializable, cancellationToken);

    var productIds = request.Items.Select(x => x.ProductId).Distinct().ToArray();
    var productsById = await dbContext.Products
        .Where(x => productIds.Contains(x.Id) && x.IsActive)
        .ToDictionaryAsync(x => x.Id, cancellationToken);

    if (productsById.Count != productIds.Length)
    {
        throw new NotFoundException("Uno o más productos no existen en el negocio.");
    }

    var quantitiesByProduct = request.Items
        .GroupBy(x => x.ProductId)
        .ToDictionary(x => x.Key, x => x.Sum(item => item.Quantity));

    foreach (var (productId, quantity) in quantitiesByProduct)
    {
        if (productsById[productId].CurrentStock < quantity)
        {
            throw new ValidationAppException(
                "Inventario insuficiente.",
                new Dictionary<string, string[]>
                {
                    ["quantity"] = [$"{productsById[productId].Name} no tiene inventario suficiente."]
                });
        }
    }

    var subtotal = request.Items.Sum(item =>
        item.Quantity * productsById[item.ProductId].SalePrice);
    var total = decimal.Round(subtotal - request.Discount, 2, MidpointRounding.ToEven);
    if (total < 0)
    {
        throw new ValidationAppException(
            "El descuento no es válido.",
            new Dictionary<string, string[]> { ["discount"] = ["El descuento no puede superar el subtotal."] });
    }

    var paymentsTotal = decimal.Round(request.Payments.Sum(x => x.Amount), 2, MidpointRounding.ToEven);
    if (paymentsTotal != total)
    {
        throw new ValidationAppException(
            "El total pagado no coincide con el total de la venta.",
            new Dictionary<string, string[]> { ["payments"] = ["La suma de los pagos debe ser igual al total de la venta."] });
    }

    var activeCashShiftId = await dbContext.CashShifts.Where(x => x.UserId == currentUser.UserId && x.Status == BillaresPos.Domain.CashManagement.CashShiftStatus.Open).Select(x => (Guid?)x.Id).FirstOrDefaultAsync(cancellationToken);

    var nextNumber = (await dbContext.Sales
        .Select(x => (long?)x.SequentialNumber)
        .MaxAsync(cancellationToken) ?? 0) + 1;

    var sale = new Sale
    {
        Id = Guid.NewGuid(),
        TenantId = currentTenant.TenantId.Value,
        SequentialNumber = nextNumber,
        UserId = currentUser.UserId.Value,
        CashShiftId = activeCashShiftId,
        CreatedAt = clock.UtcNow,
        Status = SaleStatus.Completed,
        Subtotal = decimal.Round(subtotal, 2),
        Discount = request.Discount,
        Total = total,
        CustomerName = string.IsNullOrWhiteSpace(request.CustomerName) ? null : request.CustomerName.Trim(),
        Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim()
    };

    foreach (var item in request.Items)
    {
        var product = productsById[item.ProductId];
        sale.Items.Add(new SaleItem
        {
            Id = Guid.NewGuid(),
            TenantId = sale.TenantId,
            SaleId = sale.Id,
            ProductId = product.Id,
            DescriptionSnapshot = product.Name,
            Quantity = item.Quantity,
            UnitPrice = product.SalePrice,
            UnitCostAtSale = product.AverageCost,
            Subtotal = decimal.Round(item.Quantity * product.SalePrice, 2),
            ItemType = SaleItemType.Product
        });
    }

    foreach (var payment in request.Payments)
    {
        sale.Payments.Add(new SalePayment
        {
            Id = Guid.NewGuid(),
            TenantId = sale.TenantId,
            SaleId = sale.Id,
            Method = payment.Method,
            Amount = payment.Amount
        });
    }

    foreach (var (productId, quantity) in quantitiesByProduct)
    {
        var product = productsById[productId];
        product.CurrentStock -= quantity;
        dbContext.InventoryMovements.Add(new InventoryMovement
        {
            Id = Guid.NewGuid(),
            TenantId = sale.TenantId,
            ProductId = productId,
            MovementType = InventoryMovementType.Sale,
            Quantity = -quantity,
            UnitCost = product.AverageCost,
            ReferenceType = "Sale",
            ReferenceId = sale.Id,
            CreatedByUserId = sale.UserId,
            CreatedAt = sale.CreatedAt
        });
    }

    dbContext.Sales.Add(sale);
    var receiptDocument = new GeneratedDocument
    {
        Id = Guid.NewGuid(),
        TenantId = sale.TenantId,
        DocumentType = "SALE_RECEIPT",
        ReferenceId = sale.Id,
        FileName = $"comprobante-venta-{sale.SequentialNumber}.pdf",
        Status = GeneratedDocumentStatus.Pending,
        CreatedAt = sale.CreatedAt
    };
    dbContext.GeneratedDocuments.Add(receiptDocument);
    var notificationIds = await notificationService.CreateForOwnersAsync(
        sale.TenantId,
        NotificationType.SaleCompleted,
        "Nueva venta",
        $"Venta #{sale.SequentialNumber} por {ColombianFormat.Number(sale.Total)} COP.",
        "Sale",
        sale.Id,
        sale.CreatedAt,
        sale.Total,
        cancellationToken);
    await dbContext.SaveChangesAsync(cancellationToken);
    await transaction.CommitAsync(cancellationToken);
    var backgroundJobs = services.GetService<IBackgroundJobClient>();
    var pdfJobId = backgroundJobs?.Enqueue<PdfGenerationJobs>(job => job.GenerateSaleReceiptAsync(receiptDocument.Id));
    backgroundJobs?.Enqueue<InventoryAlertJobs>(job => job.CheckAsync(CancellationToken.None));
    if (backgroundJobs is not null && pdfJobId is not null)
    {
        foreach (var notificationId in notificationIds)
        {
            backgroundJobs.ContinueJobWith<NotificationJobs>(
                pdfJobId,
                job => job.DeliverAsync(notificationId));
        }
    }
    return Results.Created($"/api/sales/{sale.Id}",
        new SaleResponse(sale.Id, sale.SequentialNumber, sale.Subtotal, sale.Discount,
            sale.Total, sale.Status, sale.Items.Count));
});

// POST /api/sales/{id}/cancel — Anula una venta (rol: AdministratorOrOwner, más estricto que el grupo).
// Exige motivo y que la venta esté en estado Completed. En una transacción serializable devuelve al
// stock las unidades de los ítems con producto (movimientos tipo Return), marca la venta como Cancelled
// con fecha, usuario y motivo, y crea notificaciones para los dueños; luego encola su entrega.
// Devuelve 200 con el resumen de la venta anulada.
sales.MapPost("/{id:guid}/cancel", async (
    Guid id,
    CancelSaleRequest request,
    AppDbContext dbContext,
    ICurrentTenant currentTenant,
    ICurrentUser currentUser,
    IClock clock,
    NotificationService notificationService,
    IServiceProvider services,
    CancellationToken cancellationToken) =>
{
    if (currentTenant.TenantId is null || currentUser.UserId is null)
    {
        throw new ForbiddenException("Se requiere un usuario autenticado del negocio.");
    }

    if (string.IsNullOrWhiteSpace(request.Reason))
    {
        throw new ValidationAppException(
            "El motivo de anulación es obligatorio.",
            new Dictionary<string, string[]> { ["reason"] = ["Escribe el motivo de la anulación."] });
    }

    await using var transaction = await dbContext.Database.BeginTransactionAsync(
        System.Data.IsolationLevel.Serializable, cancellationToken);

    var sale = await dbContext.Sales
        .Include(x => x.Items)
        .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    if (sale is null)
    {
        throw new NotFoundException("Venta no encontrada.");
    }

    if (sale.Status != SaleStatus.Completed)
    {
        throw new ValidationAppException(
            "La venta no se puede anular.",
            new Dictionary<string, string[]> { ["status"] = ["Solo se pueden anular ventas completadas."] });
    }

    var productIds = sale.Items
        .Where(x => x.ProductId is not null)
        .Select(x => x.ProductId!.Value)
        .Distinct()
        .ToArray();
    var productsById = await dbContext.Products
        .Where(x => productIds.Contains(x.Id))
        .ToDictionaryAsync(x => x.Id, cancellationToken);

    if (productsById.Count != productIds.Length)
    {
        throw new NotFoundException("Uno de los productos de la venta ya no existe.");
    }

    foreach (var item in sale.Items.Where(x => x.ProductId is not null))
    {
        var product = productsById[item.ProductId!.Value];
        product.CurrentStock += item.Quantity;
        dbContext.InventoryMovements.Add(new InventoryMovement
        {
            Id = Guid.NewGuid(),
            TenantId = sale.TenantId,
            ProductId = product.Id,
            MovementType = InventoryMovementType.Return,
            Quantity = item.Quantity,
            UnitCost = item.UnitCostAtSale,
            ReferenceType = "SaleCancellation",
            ReferenceId = sale.Id,
            Notes = request.Reason.Trim(),
            CreatedByUserId = currentUser.UserId.Value,
            CreatedAt = clock.UtcNow
        });
    }

    sale.Status = SaleStatus.Cancelled;
    sale.CancelledAt = clock.UtcNow;
    sale.CancelledByUserId = currentUser.UserId.Value;
    sale.CancellationReason = request.Reason.Trim();
    var notificationIds = await notificationService.CreateForOwnersAsync(
        sale.TenantId,
        NotificationType.SaleCancelled,
        "Venta cancelada",
        $"Venta #{sale.SequentialNumber} cancelada. Motivo: {sale.CancellationReason}",
        "Sale",
        sale.Id,
        sale.CancelledAt.Value,
        null,
        cancellationToken);

    await dbContext.SaveChangesAsync(cancellationToken);
    await transaction.CommitAsync(cancellationToken);
    if (services.GetService<IBackgroundJobClient>() is { } notificationJobs)
    {
        foreach (var notificationId in notificationIds)
        {
            notificationJobs.Enqueue<NotificationJobs>(job => job.DeliverAsync(notificationId));
        }
    }

    return Results.Ok(new SaleResponse(sale.Id, sale.SequentialNumber, sale.Subtotal,
        sale.Discount, sale.Total, sale.Status, sale.Items.Count));
}).RequireAuthorization("AdministratorOrOwner");

// Grupo /api/products — Catálogo de productos (rol base: CashierOrAbove; las escrituras exigen AdministratorOrOwner).
var products = app.MapGroup("/api/products").RequireAuthorization("CashierOrAbove").WithTags("Products");

// GET /api/products — Lista los productos activos del negocio ordenados por nombre (rol: CashierOrAbove).
// Incluye precio, costo promedio, stock actual y umbrales de stock mínimo/crítico.
products.MapGet("", async (AppDbContext dbContext, CancellationToken cancellationToken) =>
{
    var result = await dbContext.Products.AsNoTracking()
        .Where(x => x.IsActive)
        .OrderBy(x => x.Name)
        .Select(x => new ProductResponse(
            x.Id, x.Name, x.Sku, x.CategoryId, x.SalePrice, x.AverageCost,
            x.CurrentStock, x.MinimumStock, x.CriticalStock, x.IsActive))
        .ToListAsync(cancellationToken);

    return Results.Ok(result);
});

// POST /api/products — Crea un producto (rol: AdministratorOrOwner).
// Valida nombre obligatorio, precios y umbrales enteros no negativos, stock crítico <= mínimo, que la
// categoría (si se envía) exista y esté activa, y que el SKU sea único en el negocio.
// El producto nace con stock 0 y costo promedio = UnitCost. Devuelve 201 con el producto.
products.MapPost("", async (
    CreateProductRequest request,
    AppDbContext dbContext,
    ICurrentTenant currentTenant,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.Name) || request.UnitCost < 0 || request.SalePrice < 0 || decimal.Truncate(request.UnitCost) != request.UnitCost || decimal.Truncate(request.SalePrice) != request.SalePrice ||
        request.MinimumStock < 0 || request.CriticalStock < 0 || decimal.Truncate(request.MinimumStock) != request.MinimumStock || decimal.Truncate(request.CriticalStock) != request.CriticalStock ||
        request.CriticalStock > request.MinimumStock)
    {
        throw new ValidationAppException(
            "Los datos del producto no son válidos.",
            new Dictionary<string, string[]>
            {
                ["product"] = ["El nombre es obligatorio; los precios y los stocks mínimo y crítico deben ser enteros no negativos, y el stock crítico no puede superar el mínimo."]
            });
    }

    if (currentTenant.TenantId is null)
    {
        throw new ForbiddenException("Se requiere un negocio.");
    }

    if (request.CategoryId is not null &&
        !await dbContext.ProductCategories.AnyAsync(x => x.Id == request.CategoryId && x.IsActive, cancellationToken))
    {
        throw new NotFoundException("Categoría no encontrada.");
    }

    var normalizedSku = string.IsNullOrWhiteSpace(request.Sku) ? null : request.Sku.Trim();
    if (normalizedSku is not null &&
        await dbContext.Products.AnyAsync(x => x.Sku == normalizedSku, cancellationToken))
    {
        throw new ValidationAppException(
            "Ya existe un producto con ese SKU.",
            new Dictionary<string, string[]> { ["sku"] = ["El SKU debe ser único dentro del negocio."] });
    }

    var product = new Product
    {
        Id = Guid.NewGuid(),
        TenantId = currentTenant.TenantId.Value,
        Name = request.Name.Trim(),
        Sku = normalizedSku,
        CategoryId = request.CategoryId,
        SalePrice = request.SalePrice,
        MinimumStock = request.MinimumStock,
        CriticalStock = request.CriticalStock,
        AverageCost = request.UnitCost,
        CurrentStock = 0,
        IsActive = true
    };

    dbContext.Products.Add(product);
    await dbContext.SaveChangesAsync(cancellationToken);

    return Results.Created($"/api/products/{product.Id}", new ProductResponse(
        product.Id, product.Name, product.Sku, product.CategoryId, product.SalePrice,
        product.AverageCost, product.CurrentStock, product.MinimumStock,
        product.CriticalStock, product.IsActive));
}).RequireAuthorization("AdministratorOrOwner");

// PATCH /api/products/{id} — Actualiza un producto activo (rol: AdministratorOrOwner).
// Mismas validaciones que la creación más SKU único excluyendo el propio producto. Reemplaza nombre,
// SKU, costo promedio (con UnitCost), precio y umbrales; no cambia categoría ni stock. Devuelve 200.
products.MapPatch("/{id:guid}", async (
    Guid id,
    UpdateProductRequest request,
    AppDbContext dbContext,
    ICurrentTenant currentTenant,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.Name) || request.UnitCost < 0 || request.SalePrice < 0 || decimal.Truncate(request.UnitCost) != request.UnitCost || decimal.Truncate(request.SalePrice) != request.SalePrice ||
        request.MinimumStock < 0 || request.CriticalStock < 0 || decimal.Truncate(request.MinimumStock) != request.MinimumStock || decimal.Truncate(request.CriticalStock) != request.CriticalStock ||
        request.CriticalStock > request.MinimumStock)
    {
        throw new ValidationAppException(
            "Los datos del producto no son válidos.",
            new Dictionary<string, string[]> { ["product"] = ["El nombre es obligatorio; los precios y umbrales no pueden ser negativos, y el stock crítico no puede superar el stock mínimo."] });
    }
    if (currentTenant.TenantId is null) throw new ForbiddenException("Se requiere un negocio.");

    var product = await dbContext.Products.FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
    if (product is null) throw new NotFoundException("Producto no encontrado.");
    var normalizedSku = string.IsNullOrWhiteSpace(request.Sku) ? null : request.Sku.Trim();
    if (normalizedSku is not null && await dbContext.Products.AnyAsync(x => x.Id != id && x.Sku == normalizedSku, cancellationToken))
        throw new ValidationAppException("El SKU ya está registrado.", new Dictionary<string, string[]> { ["sku"] = ["El SKU debe ser único dentro del negocio."] });

    product.Name = request.Name.Trim();
    product.Sku = normalizedSku;
    product.AverageCost = request.UnitCost;
    product.SalePrice = request.SalePrice;
    product.MinimumStock = request.MinimumStock;
    product.CriticalStock = request.CriticalStock;
    await dbContext.SaveChangesAsync(cancellationToken);
    return Results.Ok(new ProductResponse(product.Id, product.Name, product.Sku, product.CategoryId, product.SalePrice, product.AverageCost, product.CurrentStock, product.MinimumStock, product.CriticalStock, product.IsActive));
}).RequireAuthorization("AdministratorOrOwner");
// POST /api/products/{id}/deactivate — Desactiva un producto (borrado lógico, IsActive = false)
// (rol: AdministratorOrOwner). Deja de aparecer en el catálogo y no se puede vender. Devuelve 204.
products.MapPost("/{id:guid}/deactivate", async (
    Guid id,
    AppDbContext dbContext,
    CancellationToken cancellationToken) =>
{
    var product = await dbContext.Products.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    if (product is null)
    {
        throw new NotFoundException("Producto no encontrado.");
    }

    product.IsActive = false;
    await dbContext.SaveChangesAsync(cancellationToken);
    return Results.NoContent();
}).RequireAuthorization("AdministratorOrOwner");

// Grupo /api/inventory — Ajustes y consulta de movimientos de inventario (rol: AdministratorOrOwner).
var inventory = app.MapGroup("/api/inventory").RequireAuthorization("AdministratorOrOwner").WithTags("Inventory");

// POST /api/inventory/{productId}/adjust — Ajuste manual de stock (rol: AdministratorOrOwner).
// La cantidad debe ser entera y distinta de cero (positiva suma, negativa resta) y el tipo solo puede
// ser Adjustment o InitialStock; el stock resultante no puede quedar negativo. En una transacción
// serializable actualiza el stock y registra el movimiento; luego encola la revisión de alertas de
// inventario. Devuelve 200 con el id del producto, el stock nuevo y el id del movimiento.
inventory.MapPost("/{productId:guid}/adjust", async (
    Guid productId,
    AdjustInventoryRequest request,
    AppDbContext dbContext,
    ICurrentTenant currentTenant,
    ICurrentUser currentUser,
    IClock clock,
    IServiceProvider services,
    CancellationToken cancellationToken) =>
{
    if (request.Quantity == 0 || decimal.Truncate(request.Quantity) != request.Quantity || request.MovementType is not (InventoryMovementType.Adjustment or InventoryMovementType.InitialStock))
    {
        throw new ValidationAppException(
            "El ajuste de inventario no es válido.",
            new Dictionary<string, string[]> { ["quantity"] = ["La cantidad debe ser un entero distinto de cero y el tipo debe ser Adjustment o InitialStock."] });
    }

    if (currentTenant.TenantId is null || currentUser.UserId is null)
    {
        throw new ForbiddenException("Se requiere un usuario autenticado del negocio.");
    }

    await using var transaction = await dbContext.Database.BeginTransactionAsync(
        System.Data.IsolationLevel.Serializable, cancellationToken);

    var product = await dbContext.Products.FirstOrDefaultAsync(
        x => x.Id == productId && x.IsActive, cancellationToken);
    if (product is null)
    {
        throw new NotFoundException("Producto no encontrado.");
    }

    var nextStock = product.CurrentStock + request.Quantity;
    if (nextStock < 0)
    {
        throw new ValidationAppException(
            "El inventario no puede quedar negativo.",
            new Dictionary<string, string[]> { ["quantity"] = ["El ajuste dejaría el stock en negativo."] });
    }

    product.CurrentStock = nextStock;
    var movement = new InventoryMovement
    {
        Id = Guid.NewGuid(),
        TenantId = currentTenant.TenantId.Value,
        ProductId = product.Id,
        MovementType = request.MovementType,
        Quantity = request.Quantity,
        UnitCost = request.UnitCost,
        Notes = request.Notes?.Trim(),
        CreatedByUserId = currentUser.UserId.Value,
        CreatedAt = clock.UtcNow
    };

    dbContext.InventoryMovements.Add(movement);
    await dbContext.SaveChangesAsync(cancellationToken);
    await transaction.CommitAsync(cancellationToken);
    services.GetService<IBackgroundJobClient>()?.Enqueue<InventoryAlertJobs>(job => job.CheckAsync(CancellationToken.None));

    return Results.Ok(new
    {
        product.Id,
        product.CurrentStock,
        MovementId = movement.Id
    });
});

// GET /api/inventory/movements — Devuelve los últimos 100 movimientos de inventario del negocio, del más
// reciente al más antiguo, con el nombre del producto (rol: AdministratorOrOwner). Solo lectura.
inventory.MapGet("/movements", async (AppDbContext dbContext, CancellationToken cancellationToken) =>
{
    var movements = await dbContext.InventoryMovements.AsNoTracking()
        .OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync(cancellationToken);
    var productIds = movements.Select(x => x.ProductId).Distinct().ToArray();
    var names = await dbContext.Products.AsNoTracking().Where(x => productIds.Contains(x.Id))
        .ToDictionaryAsync(x => x.Id, x => x.Name, cancellationToken);
    return Results.Ok(movements.Select(x => new
    {
        x.Id,
        x.ProductId,
        ProductName = names.GetValueOrDefault(x.ProductId, "Producto"),
        x.MovementType,
        x.Quantity,
        x.UnitCost,
        x.Notes,
        x.CreatedAt
    }));
});
// GET /health — Chequeo de salud para balanceadores/Docker (anónimo). Devuelve { status: "ok" }.
app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();

// Trabajos recurrentes de Hangfire (hora de Bogotá; no se registran en "Testing"):
// reportes diarios a las 2:00, reportes mensuales el día 1 a las 3:00, reintento de PDFs fallidos
// cada hora y revisión de alertas de inventario cada 5 minutos.
if (!app.Environment.IsEnvironment("Testing"))
{
    var bogotaTimeZone = OperatingSystem.IsWindows()
        ? TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time")
        : TimeZoneInfo.FindSystemTimeZoneById("America/Bogota");
    var recurringJobManager = app.Services.GetRequiredService<IRecurringJobManager>();
    recurringJobManager.AddOrUpdate<PdfGenerationJobs>("reports-daily", job => job.GenerateDailyReportsAsync(), Cron.Daily(2), new RecurringJobOptions { TimeZone = bogotaTimeZone });
    recurringJobManager.AddOrUpdate<PdfGenerationJobs>("reports-monthly", job => job.GenerateMonthlyReportsAsync(), Cron.Monthly(1, 3), new RecurringJobOptions { TimeZone = bogotaTimeZone });
    recurringJobManager.AddOrUpdate<PdfGenerationJobs>("pdf-retry-failed", job => job.RetryFailedPdfJobsAsync(), Cron.Hourly(), new RecurringJobOptions { TimeZone = bogotaTimeZone });
    recurringJobManager.AddOrUpdate<InventoryAlertJobs>("inventory-alerts", job => job.CheckAsync(CancellationToken.None), Cron.MinuteInterval(5), new RecurringJobOptions { TimeZone = bogotaTimeZone });
}

app.Run();

/// <summary>
/// Declaración parcial de la clase Program generada por las top-level statements; se expone como
/// pública para que las pruebas de integración (WebApplicationFactory) puedan referenciarla.
/// </summary>
public partial class Program;
































