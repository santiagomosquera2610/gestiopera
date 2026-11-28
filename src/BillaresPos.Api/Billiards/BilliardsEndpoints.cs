using BillaresPos.Api.Auth;
using BillaresPos.Api.Errors;
using BillaresPos.Application.Common;
using BillaresPos.Application.Common.Abstractions;
using BillaresPos.Application.Common.Exceptions;
using BillaresPos.Domain.Billiards;
using BillaresPos.Domain.Inventory;
using BillaresPos.Domain.Sales;
using BillaresPos.Infrastructure.Persistence;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace BillaresPos.Api.Billiards;

/// <summary>
/// Endpoints HTTP del módulo de billar: mesas, sesiones con tiempo, pausas, consumos y cierre con cobro.
/// Las mesas pueden ser de billar (cobran tiempo) o de bar (BilliardTableKind.Regular, solo consumo).
/// </summary>
public static class BilliardsEndpoints
{
    /// <summary>
    /// Registra el hub SignalR /hubs/billiards y el grupo /api/billiards (política "CashierOrAbove");
    /// crear y editar mesas exige además "AdministratorOrOwner".
    /// </summary>
    public static void MapBilliardsEndpoints(this WebApplication app)
    {
        app.MapHub<BilliardsHub>("/hubs/billiards");

        var group = app.MapGroup("/api/billiards")
            .RequireAuthorization("CashierOrAbove")
            .WithTags("Billiards");

        group.MapGet("/tables", GetTablesAsync);
        group.MapGet("/sessions/{sessionId:guid}", GetSessionAsync);
        group.MapPost("/tables", CreateTableAsync).RequireAuthorization("AdministratorOrOwner");
        group.MapPatch("/tables/{tableId:guid}", UpdateTableAsync).RequireAuthorization("AdministratorOrOwner");
        group.MapPost("/tables/{tableId:guid}/start", StartAsync);
        group.MapPost("/tables/{tableId:guid}/pause", PauseAsync);
        group.MapPost("/tables/{tableId:guid}/resume", ResumeAsync);
        group.MapPost("/sessions/{sessionId:guid}/consumptions", AddConsumptionAsync);
        group.MapPatch("/sessions/{sessionId:guid}/consumptions/{consumptionId:guid}", UpdateConsumptionAsync);
        group.MapDelete("/sessions/{sessionId:guid}/consumptions/{consumptionId:guid}", DeleteConsumptionAsync);
        group.MapPost("/sessions/{sessionId:guid}/close", CloseAsync);
    }

    /// <summary>
    /// Lista las mesas activas ordenadas por nombre, con su sesión activa (si la tiene) y el total consumido en ella.
    /// </summary>
    /// <remarks>
    /// GET /api/billiards/tables. Política "CashierOrAbove". Solo lectura.
    /// Devuelve una lista de <see cref="BilliardTableResponse"/>; ConsumptionTotal es 0 si la mesa no tiene sesión activa.
    /// </remarks>
    private static async Task<IResult> GetTablesAsync(AppDbContext db, CancellationToken ct)
    {
        var active = await db.BilliardSessions
            .Where(x => x.Status == BilliardSessionStatus.Active)
            .ToDictionaryAsync(x => x.BilliardTableId, ct);
        var activeSessionIds = active.Values.Select(x => x.Id).ToArray();
        var consumptionTotals = await db.BilliardConsumptions
            .Where(x => activeSessionIds.Contains(x.BilliardSessionId))
            .GroupBy(x => x.BilliardSessionId)
            .Select(x => new { SessionId = x.Key, Total = x.Sum(item => item.Subtotal) })
            .ToDictionaryAsync(x => x.SessionId, x => x.Total, ct);
        var tables = await db.BilliardTables.AsNoTracking().Where(x => x.IsActive)
            .OrderBy(x => x.Name).ToListAsync(ct);

        return Results.Ok(tables.Select(table =>
        {
            active.TryGetValue(table.Id, out var session);
            return new BilliardTableResponse(table.Id, table.Name, table.HourlyRate,
                table.BillingIncrementMinutes, table.Status, session?.Id,
                session?.StartedAtUtc, session?.TotalPausedSeconds ?? 0, session?.PausedAtUtc, table.Kind,
                session is null ? 0 : consumptionTotals.GetValueOrDefault(session.Id));
        }));
    }

    /// <summary>
    /// Crea una mesa nueva (de billar o de bar) en el negocio actual.
    /// </summary>
    /// <remarks>
    /// POST /api/billiards/tables. Políticas "CashierOrAbove" + "AdministratorOrOwner".
    /// Valida nombre obligatorio y tipo válido; para mesas de billar, tarifa no negativa e incremento positivo.
    /// El nombre (recortado) debe ser único en el negocio. Las mesas de bar se guardan con tarifa 0 e incremento 15.
    /// Devuelve 201 Created con la mesa creada.
    /// </remarks>
    private static async Task<IResult> CreateTableAsync(
        CreateBilliardTableRequest request, AppDbContext db, ICurrentTenant tenant,
        CancellationToken ct)
    {
        var isBilliard = request.Kind == BilliardTableKind.Billiard;
        if (tenant.TenantId is null || string.IsNullOrWhiteSpace(request.Name) || !Enum.IsDefined(request.Kind) ||
            isBilliard && (request.HourlyRate < 0 || request.BillingIncrementMinutes <= 0))
        {
            throw new ValidationAppException("Datos de mesa de billar no válidos.",
                new Dictionary<string, string[]> { ["table"] = ["El nombre es obligatorio. La tarifa no puede ser negativa y el incremento debe ser positivo."] });
        }
        var name = request.Name.Trim();
        if (await db.BilliardTables.AnyAsync(x => x.Name == name, ct))
        {
            throw new ValidationAppException("Ya existe una mesa con el mismo nombre.",
                new Dictionary<string, string[]> { ["name"] = ["El nombre de la mesa debe ser único dentro del negocio."] });
        }
        var table = new BilliardTable
        {
            Id = Guid.NewGuid(), TenantId = tenant.TenantId.Value, Name = name, Kind = request.Kind,
            HourlyRate = isBilliard ? request.HourlyRate : 0,
            BillingIncrementMinutes = isBilliard ? request.BillingIncrementMinutes : 15
        };
        db.BilliardTables.Add(table);
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/billiards/tables/{table.Id}",
            new BilliardTableResponse(table.Id, table.Name, table.HourlyRate,
                table.BillingIncrementMinutes, table.Status, null, null, 0, null, table.Kind, 0));
    }

    /// <summary>
    /// Edita el nombre de una mesa y, si es de billar, su tarifa por hora y fracción de cobro.
    /// </summary>
    /// <remarks>
    /// PATCH /api/billiards/tables/{tableId}. Políticas "CashierOrAbove" + "AdministratorOrOwner".
    /// Valida nombre obligatorio y único; en mesas de billar la tarifa debe ser entera no negativa y el incremento positivo.
    /// En mesas de bar se ignoran tarifa e incremento. Los cambios no afectan sesiones ya abiertas (usan snapshots).
    /// Devuelve la mesa actualizada (sin datos de sesión) o 404 si no existe o está inactiva.
    /// </remarks>
    private static async Task<IResult> UpdateTableAsync(
        Guid tableId, UpdateBilliardTableRequest request, AppDbContext db,
        ICurrentTenant tenant, CancellationToken ct)
    {
        if (tenant.TenantId is null || string.IsNullOrWhiteSpace(request.Name))
        {
            throw new ValidationAppException("Datos de mesa de billar no válidos.",
                new Dictionary<string, string[]> { ["table"] = ["El nombre es obligatorio. La tarifa debe ser un número entero no negativo y el incremento debe ser positivo."] });
        }

        var table = await db.BilliardTables.FirstOrDefaultAsync(x => x.Id == tableId && x.IsActive, ct);
        if (table is null) throw new NotFoundException("No se encontró la mesa de billar.");
        if (table.Kind == BilliardTableKind.Billiard && (request.HourlyRate < 0 || decimal.Truncate(request.HourlyRate) != request.HourlyRate || request.BillingIncrementMinutes <= 0))
            throw new ValidationAppException("Datos de mesa de billar no válidos.",
                new Dictionary<string, string[]> { ["table"] = ["La tarifa debe ser un número entero no negativo y el incremento debe ser positivo."] });
        var name = request.Name.Trim();
        if (await db.BilliardTables.AnyAsync(x => x.Id != tableId && x.Name == name, ct))
        {
            throw new ValidationAppException("Ya existe una mesa con el mismo nombre.",
                new Dictionary<string, string[]> { ["name"] = ["El nombre de la mesa debe ser único dentro del negocio."] });
        }

        table.Name = name;
        if (table.Kind == BilliardTableKind.Billiard)
        {
            table.HourlyRate = request.HourlyRate;
            table.BillingIncrementMinutes = request.BillingIncrementMinutes;
        }
        await db.SaveChangesAsync(ct);
        return Results.Ok(new BilliardTableResponse(table.Id, table.Name, table.HourlyRate,
            table.BillingIncrementMinutes, table.Status, null, null, 0, null, table.Kind, 0));
    }
    /// <summary>
    /// Abre una sesión en una mesa disponible y la marca como ocupada.
    /// </summary>
    /// <remarks>
    /// POST /api/billiards/tables/{tableId}/start. Política "CashierOrAbove".
    /// Exige que el usuario tenga un turno de caja abierto y que la mesa esté activa y en estado Available.
    /// Corre en una transacción Serializable; guarda snapshots de tarifa e incremento de la mesa en la sesión.
    /// Emite "tableUpdated" por SignalR al grupo del negocio y devuelve 201 Created con la sesión en ceros.
    /// </remarks>
    private static async Task<IResult> StartAsync(
        Guid tableId, AppDbContext db, ICurrentTenant tenant, ICurrentUser user,
        IClock clock, IHubContext<BilliardsHub> hub, CancellationToken ct)
    {
        if (tenant.TenantId is null || user.UserId is null)
            throw new ForbiddenException("Se requiere un usuario autenticado del negocio.");
        if (!await db.CashShifts.AnyAsync(x => x.UserId == user.UserId && x.Status == BillaresPos.Domain.CashManagement.CashShiftStatus.Open, ct))
            throw new ValidationAppException("Debes abrir un turno de caja antes de iniciar una mesa.",
                new Dictionary<string, string[]> { ["cashShift"] = ["Abre un turno de caja para iniciar la operación."] });

        await using var tx = await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, ct);
        var table = await db.BilliardTables.FirstOrDefaultAsync(
            x => x.Id == tableId && x.IsActive, ct);
        if (table is null) throw new NotFoundException("No se encontró la mesa de billar.");
        if (table.Status != BilliardTableStatus.Available)
            throw new ValidationAppException("La mesa no está disponible.",
                new Dictionary<string, string[]> { ["status"] = ["Solo se pueden iniciar mesas disponibles."] });

        var session = new BilliardSession
        {
            Id = Guid.NewGuid(), TenantId = tenant.TenantId.Value,
            BilliardTableId = table.Id, StartedAtUtc = clock.UtcNow,
            HourlyRateSnapshot = table.HourlyRate,
            BillingIncrementMinutesSnapshot = table.BillingIncrementMinutes,
            OpenedByUserId = user.UserId.Value
        };
        table.Status = BilliardTableStatus.Occupied;
        db.BilliardSessions.Add(session);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await BroadcastAsync(hub, tenant.TenantId.Value, table, session, ct);
        return Results.Created($"/api/billiards/sessions/{session.Id}",
            new BilliardSessionResponse(session.Id, table.Id, session.Status, 0, 0, 0, 0, 0, null, session.StartedAtUtc, null));
    }

    /// <summary>
    /// Pausa el conteo de tiempo de la sesión activa de una mesa de billar.
    /// </summary>
    /// <remarks>
    /// POST /api/billiards/tables/{tableId}/pause. Política "CashierOrAbove".
    /// Las mesas de bar no se pausan; la mesa debe estar Occupied y la sesión no pausada.
    /// Guarda PausedAtUtc, deja la mesa en Paused, emite "tableUpdated" por SignalR y devuelve 204.
    /// </remarks>
    private static async Task<IResult> PauseAsync(
        Guid tableId, AppDbContext db, ICurrentTenant tenant, IClock clock,
        IHubContext<BilliardsHub> hub, CancellationToken ct)
    {
        var (table, session) = await ActiveTableAsync(tableId, db, ct);
        if (table.Kind != BilliardTableKind.Billiard)
            throw new ValidationAppException("Las mesas de bar no se pausan.", new Dictionary<string, string[]>());
        if (table.Status != BilliardTableStatus.Occupied || session.PausedAtUtc is not null)
            throw new ValidationAppException("La sesión no se puede pausar.", new Dictionary<string, string[]>());
        session.PausedAtUtc = clock.UtcNow;
        table.Status = BilliardTableStatus.Paused;
        await db.SaveChangesAsync(ct);
        await BroadcastAsync(hub, tenant.TenantId!.Value, table, session, ct);
        return Results.NoContent();
    }

    /// <summary>
    /// Reanuda una sesión pausada.
    /// </summary>
    /// <remarks>
    /// POST /api/billiards/tables/{tableId}/resume. Política "CashierOrAbove".
    /// La mesa debe estar Paused. Suma los segundos de la pausa a TotalPausedSeconds, limpia PausedAtUtc,
    /// vuelve la mesa a Occupied, emite "tableUpdated" por SignalR y devuelve 204.
    /// </remarks>
    private static async Task<IResult> ResumeAsync(
        Guid tableId, AppDbContext db, ICurrentTenant tenant, IClock clock,
        IHubContext<BilliardsHub> hub, CancellationToken ct)
    {
        var (table, session) = await ActiveTableAsync(tableId, db, ct);
        if (table.Status != BilliardTableStatus.Paused || session.PausedAtUtc is null)
            throw new ValidationAppException("La sesión no se puede reanudar.", new Dictionary<string, string[]>());
        session.TotalPausedSeconds += Math.Max(0,
            (long)(clock.UtcNow - session.PausedAtUtc.Value).TotalSeconds);
        session.PausedAtUtc = null;
        table.Status = BilliardTableStatus.Occupied;
        await db.SaveChangesAsync(ct);
        await BroadcastAsync(hub, tenant.TenantId!.Value, table, session, ct);
        return Results.NoContent();
    }

    /// <summary>
    /// Agrega un producto a la cuenta de una sesión activa.
    /// </summary>
    /// <remarks>
    /// POST /api/billiards/sessions/{sessionId}/consumptions. Política "CashierOrAbove".
    /// La cantidad debe ser entera y positiva; sesión y producto deben existir (producto activo).
    /// Verifica stock con <see cref="EnsureStockAsync"/> pero NO descuenta inventario (eso ocurre al cerrar).
    /// Si ya hay una línea del mismo producto al mismo precio, suma la cantidad y devuelve 200 con su id;
    /// si no, crea la línea con snapshots de nombre, precio y costo promedio y devuelve 201 con el id nuevo.
    /// </remarks>
    private static async Task<IResult> AddConsumptionAsync(
        Guid sessionId, AddBilliardConsumptionRequest request, AppDbContext db,
        ICurrentTenant tenant, ICurrentUser user, IClock clock, CancellationToken ct)
    {
        if (tenant.TenantId is null || user.UserId is null || request.Quantity <= 0 || decimal.Truncate(request.Quantity) != request.Quantity)
            throw new ValidationAppException("Consumo de billar no válido.",
                new Dictionary<string, string[]> { ["quantity"] = ["La cantidad debe ser positiva."] });
        var session = await db.BilliardSessions.FirstOrDefaultAsync(
            x => x.Id == sessionId && x.Status == BilliardSessionStatus.Active, ct);
        if (session is null) throw new NotFoundException("No se encontró la sesión activa de billar.");
        var product = await db.Products.FirstOrDefaultAsync(
            x => x.Id == request.ProductId && x.IsActive, ct);
        if (product is null) throw new NotFoundException("No se encontró el producto.");

        var existing = await db.BilliardConsumptions.FirstOrDefaultAsync(
            x => x.BilliardSessionId == session.Id && x.ProductId == product.Id && x.UnitPrice == product.SalePrice, ct);
        await EnsureStockAsync(db, session.Id, product, request.Quantity, ct);
        if (existing is not null)
        {
            existing.Quantity += request.Quantity;
            existing.Subtotal = decimal.Round(existing.Quantity * existing.UnitPrice, 2);
            await db.SaveChangesAsync(ct);
            return Results.Ok(existing.Id);
        }

        var consumption = new BilliardConsumption
        {
            Id = Guid.NewGuid(), TenantId = tenant.TenantId.Value,
            BilliardSessionId = session.Id, ProductId = product.Id,
            DescriptionSnapshot = product.Name, Quantity = request.Quantity,
            UnitPrice = product.SalePrice, UnitCostAtConsumption = product.AverageCost,
            Subtotal = decimal.Round(request.Quantity * product.SalePrice, 2),
            AddedByUserId = user.UserId.Value, CreatedAt = clock.UtcNow
        };
        db.BilliardConsumptions.Add(consumption);
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/billiards/sessions/{session.Id}/consumptions/{consumption.Id}", consumption.Id);
    }

    /// <summary>
    /// Cambia la cantidad de un consumo de una sesión activa y recalcula su subtotal.
    /// </summary>
    /// <remarks>
    /// PATCH /api/billiards/sessions/{sessionId}/consumptions/{consumptionId}. Política "CashierOrAbove".
    /// La cantidad debe ser entera y positiva; solo si aumenta se valida stock. Usa el precio unitario congelado
    /// de la línea. No toca inventario. Devuelve 204.
    /// </remarks>
    private static async Task<IResult> UpdateConsumptionAsync(
        Guid sessionId, Guid consumptionId, UpdateBilliardConsumptionRequest request, AppDbContext db,
        ICurrentTenant tenant, CancellationToken ct)
    {
        if (tenant.TenantId is null || request.Quantity <= 0 || decimal.Truncate(request.Quantity) != request.Quantity)
            throw new ValidationAppException("Consumo de billar no válido.",
                new Dictionary<string, string[]> { ["quantity"] = ["La cantidad debe ser un número entero positivo."] });
        var consumption = await db.BilliardConsumptions
            .FirstOrDefaultAsync(x => x.Id == consumptionId && x.BilliardSessionId == sessionId && x.BilliardSession.Status == BilliardSessionStatus.Active, ct);
        if (consumption is null)
            throw new NotFoundException("No se encontró el consumo en la sesión activa.");
        var product = await db.Products.FirstOrDefaultAsync(x => x.Id == consumption.ProductId, ct);
        if (product is null) throw new NotFoundException("No se encontró el producto.");

        var increase = request.Quantity - consumption.Quantity;
        if (increase > 0) await EnsureStockAsync(db, sessionId, product, increase, ct);
        consumption.Quantity = request.Quantity;
        consumption.Subtotal = decimal.Round(request.Quantity * consumption.UnitPrice, 2);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    /// <summary>
    /// Verifica que el stock actual del producto alcance para lo ya consumido en la sesión más la cantidad adicional.
    /// Lanza ValidationAppException indicando cuántas unidades quedan si no alcanza.
    /// </summary>
    /// <remarks>
    /// Solo considera los consumos de esta sesión; no reserva stock frente a otras sesiones o ventas abiertas.
    /// </remarks>
    private static async Task EnsureStockAsync(AppDbContext db, Guid sessionId, Domain.Products.Product product, decimal additionalQuantity, CancellationToken ct)
    {
        var alreadyInSession = await db.BilliardConsumptions
            .Where(x => x.BilliardSessionId == sessionId && x.ProductId == product.Id)
            .SumAsync(x => (decimal?)x.Quantity, ct) ?? 0;
        if (alreadyInSession + additionalQuantity > product.CurrentStock)
        {
            var left = Math.Max(0, product.CurrentStock - alreadyInSession);
            throw new ValidationAppException("Inventario insuficiente.",
                new Dictionary<string, string[]> { ["quantity"] = [$"Solo quedan {ColombianFormat.Number(left)} unidades disponibles de {product.Name}."] });
        }
    }

    /// <summary>
    /// Elimina una línea de consumo de una sesión activa.
    /// </summary>
    /// <remarks>
    /// DELETE /api/billiards/sessions/{sessionId}/consumptions/{consumptionId}. Política "CashierOrAbove".
    /// Requiere negocio resuelto; 404 si el consumo no pertenece a una sesión activa. No toca inventario. Devuelve 204.
    /// </remarks>
    private static async Task<IResult> DeleteConsumptionAsync(
        Guid sessionId, Guid consumptionId, AppDbContext db, ICurrentTenant tenant, CancellationToken ct)
    {
        if (tenant.TenantId is null)
            throw new ForbiddenException("Se requiere un usuario autenticado del negocio.");

        var consumption = await db.BilliardConsumptions
            .FirstOrDefaultAsync(x => x.Id == consumptionId && x.BilliardSessionId == sessionId && x.TenantId == tenant.TenantId && x.BilliardSession.Status == BilliardSessionStatus.Active, ct);
        if (consumption is null)
            throw new NotFoundException("No se encontró el consumo en la sesión activa.");

        db.BilliardConsumptions.Remove(consumption);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }
    /// <summary>
    /// Cierra una sesión activa, la cobra y genera la venta correspondiente.
    /// </summary>
    /// <remarks>
    /// POST /api/billiards/sessions/{sessionId}/close. Política "CashierOrAbove".
    /// Valida al menos un pago, todos enteros y positivos, y que la suma sea exactamente el total (tiempo + consumos).
    /// Todo corre en una transacción Serializable: verifica stock de cada producto consumido, crea la venta
    /// (número consecutivo, turno de caja abierto del usuario si lo hay, una línea de tiempo si hubo minutos
    /// facturables, una línea por consumo y los pagos), descuenta CurrentStock y registra InventoryMovement tipo Sale
    /// con referencia "BilliardSession". Deja la sesión Closed y la mesa Available, emite "tableUpdated" por SignalR
    /// y devuelve el resumen de la sesión con el SaleId.
    /// </remarks>
    private static async Task<IResult> CloseAsync(
        Guid sessionId, CloseBilliardSessionRequest request, AppDbContext db,
        ICurrentTenant tenant, ICurrentUser user, IClock clock,
        IHubContext<BilliardsHub> hub, CancellationToken ct)
    {
        if (tenant.TenantId is null || user.UserId is null || request.Payments is null ||
            request.Payments.Count == 0 || request.Payments.Any(x => x.Amount <= 0 || decimal.Truncate(x.Amount) != x.Amount))
            throw new ValidationAppException("Datos de cierre de billar no válidos.",
                new Dictionary<string, string[]> { ["payments"] = ["Debes registrar al menos un pago con valor positivo."] });

        await using var tx = await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, ct);
        var session = await db.BilliardSessions.Include(x => x.Consumptions)
            .FirstOrDefaultAsync(x => x.Id == sessionId && x.Status == BilliardSessionStatus.Active, ct);
        if (session is null) throw new NotFoundException("No se encontró la sesión activa de billar.");
        var table = await db.BilliardTables.FirstOrDefaultAsync(x => x.Id == session.BilliardTableId, ct);
        if (table is null) throw new NotFoundException("No se encontró la mesa de billar.");

        // Si la sesión está pausada al cerrar, la pausa en curso también se descuenta del tiempo.
        var ended = clock.UtcNow;
        var pausedSeconds = session.TotalPausedSeconds + (session.PausedAtUtc is null
            ? 0
            : Math.Max(0, (long)(ended - session.PausedAtUtc.Value).TotalSeconds));
        var elapsed = Math.Max(0, (long)(ended - session.StartedAtUtc).TotalSeconds - pausedSeconds);
        // Cobro por tiempo = minutos facturables (redondeados hacia arriba a la fracción) x tarifa por minuto.
        var billed = BilledMinutes(table, session, elapsed);
        var timeCharge = decimal.Round(billed * session.HourlyRateSnapshot / 60m, 2, MidpointRounding.ToEven);
        var consumptionTotal = decimal.Round(session.Consumptions.Sum(x => x.Subtotal), 2);
        var total = decimal.Round(timeCharge + consumptionTotal, 2);
        if (decimal.Round(request.Payments.Sum(x => x.Amount), 2) != total)
            throw new ValidationAppException("El total recibido no coincide con el total de la sesión de billar.",
                new Dictionary<string, string[]> { ["payments"] = ["Los valores de los pagos deben ser iguales al total de la sesión."] });

        var productIds = session.Consumptions.Select(x => x.ProductId).Distinct().ToArray();
        var products = await db.Products.Where(x => productIds.Contains(x.Id) && x.IsActive)
            .ToDictionaryAsync(x => x.Id, ct);
        var quantities = session.Consumptions.GroupBy(x => x.ProductId)
            .ToDictionary(x => x.Key, x => x.Sum(item => item.Quantity));
        if (products.Count != productIds.Length)
            throw new NotFoundException("Uno de los productos consumidos ya no existe.");
        foreach (var pair in quantities)
            if (products[pair.Key].CurrentStock < pair.Value)
                throw new ValidationAppException("Inventario insuficiente para el consumo de billar.",
                    new Dictionary<string, string[]> { ["quantity"] = [$"{products[pair.Key].Name} no tiene inventario suficiente."] });

        // Número consecutivo de venta = máximo actual del negocio + 1.
        var number = (await db.Sales.Select(x => (long?)x.SequentialNumber).MaxAsync(ct) ?? 0) + 1;
        var activeCashShiftId = await db.CashShifts
            .Where(x => x.UserId == user.UserId && x.Status == BillaresPos.Domain.CashManagement.CashShiftStatus.Open)
            .Select(x => (Guid?)x.Id)
            .FirstOrDefaultAsync(ct);
        // Las notas "Billiard session {id}" enlazan la venta con su sesión (ver BilliardSaleLookup).
        var sale = new Sale
        {
            Id = Guid.NewGuid(), TenantId = session.TenantId, SequentialNumber = number,
            UserId = user.UserId.Value, CreatedAt = ended, Status = SaleStatus.Completed,
            CashShiftId = activeCashShiftId, Subtotal = total, Total = total,
            CustomerName = string.IsNullOrWhiteSpace(request.CustomerName) ? null : request.CustomerName.Trim(),
            Notes = $"Billiard session {session.Id}"
        };
        if (billed > 0)
            sale.Items.Add(new SaleItem
            {
                Id = Guid.NewGuid(), TenantId = sale.TenantId, SaleId = sale.Id,
                DescriptionSnapshot = $"Tiempo de billar - {table.Name} ({billed} minutos)",
                Quantity = billed, UnitPrice = decimal.Round(session.HourlyRateSnapshot / 60m, 2),
                Subtotal = timeCharge, ItemType = SaleItemType.BilliardTime
            });
        foreach (var item in session.Consumptions)
            sale.Items.Add(new SaleItem
            {
                Id = Guid.NewGuid(), TenantId = sale.TenantId, SaleId = sale.Id,
                ProductId = item.ProductId, DescriptionSnapshot = item.DescriptionSnapshot,
                Quantity = item.Quantity, UnitPrice = item.UnitPrice,
                UnitCostAtSale = item.UnitCostAtConsumption, Subtotal = item.Subtotal,
                ItemType = SaleItemType.Product
            });
        foreach (var payment in request.Payments)
            sale.Payments.Add(new SalePayment
            {
                Id = Guid.NewGuid(), TenantId = sale.TenantId, SaleId = sale.Id,
                Method = payment.Method, Amount = payment.Amount
            });
        // Aquí sí se descuenta el inventario de lo consumido y queda el movimiento para el kardex.
        foreach (var pair in quantities)
        {
            products[pair.Key].CurrentStock -= pair.Value;
            db.InventoryMovements.Add(new InventoryMovement
            {
                Id = Guid.NewGuid(), TenantId = sale.TenantId, ProductId = pair.Key,
                MovementType = InventoryMovementType.Sale, Quantity = -pair.Value,
                UnitCost = products[pair.Key].AverageCost, ReferenceType = "BilliardSession",
                ReferenceId = session.Id, CreatedByUserId = user.UserId.Value, CreatedAt = ended
            });
        }
        session.EndedAtUtc = ended;
        session.TotalPausedSeconds = pausedSeconds;
        session.PausedAtUtc = null;
        session.ClosedByUserId = user.UserId.Value;
        session.Status = BilliardSessionStatus.Closed;
        table.Status = BilliardTableStatus.Available;
        db.Sales.Add(sale);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await BroadcastAsync(hub, tenant.TenantId.Value, table, session, ct);
        return Results.Ok(new BilliardSessionResponse(session.Id, table.Id, session.Status,
            elapsed, billed, timeCharge, consumptionTotal, total, sale.Id, session.StartedAtUtc, session.EndedAtUtc));
    }

    /// <summary>
    /// Devuelve el detalle de una sesión (abierta o cerrada) con sus consumos y los totales calculados al momento.
    /// </summary>
    /// <remarks>
    /// GET /api/billiards/sessions/{sessionId}. Política "CashierOrAbove". Solo lectura.
    /// Para sesiones abiertas calcula el tiempo hasta ahora (descontando pausas, incluida la pausa en curso);
    /// para cerradas usa EndedAtUtc. Los consumos se ordenan por fecha de creación.
    /// </remarks>
    private static async Task<IResult> GetSessionAsync(Guid sessionId, AppDbContext db, IClock clock, CancellationToken ct)
    {
        var session = await db.BilliardSessions.Include(x => x.Consumptions).FirstOrDefaultAsync(x => x.Id == sessionId, ct);
        if (session is null) throw new NotFoundException("No se encontró la sesión de billar.");
        var table = await db.BilliardTables.AsNoTracking().FirstOrDefaultAsync(x => x.Id == session.BilliardTableId, ct);
        if (table is null) throw new NotFoundException("No se encontró la mesa de billar.");
        var now = session.EndedAtUtc ?? clock.UtcNow;
        var paused = session.TotalPausedSeconds + (session.PausedAtUtc is null ? 0 : Math.Max(0, (long)(now - session.PausedAtUtc.Value).TotalSeconds));
        var elapsed = Math.Max(0, (long)(now - session.StartedAtUtc).TotalSeconds - paused);
        var billed = BilledMinutes(table, session, elapsed);
        var timeCharge = decimal.Round(billed * session.HourlyRateSnapshot / 60m, 2, MidpointRounding.ToEven);
        var consumptionTotal = decimal.Round(session.Consumptions.Sum(x => x.Subtotal), 2);
        return Results.Ok(new BilliardSessionDetailResponse(session.Id, table.Id, session.Status, elapsed, billed, timeCharge, consumptionTotal, decimal.Round(timeCharge + consumptionTotal, 2), session.Consumptions.OrderBy(x => x.CreatedAt).Select(x => new BilliardConsumptionResponse(x.Id, x.ProductId, x.DescriptionSnapshot, x.Quantity, x.UnitPrice, x.Subtotal)).ToList(), session.StartedAtUtc, session.EndedAtUtc));
    }

    /// <summary>
    /// Calcula los minutos facturables: redondea el tiempo jugado hacia arriba al múltiplo de la fracción de cobro
    /// guardada en la sesión (por ejemplo, con fracción de 15 min, 16 minutos jugados se cobran como 30).
    /// </summary>
    /// <returns>0 para mesas de bar o si no ha transcurrido tiempo.</returns>
    private static int BilledMinutes(BilliardTable table, BilliardSession session, long elapsedSeconds)
    {
        if (table.Kind != BilliardTableKind.Billiard || elapsedSeconds == 0) return 0;
        return (int)(Math.Ceiling(elapsedSeconds / 60m / session.BillingIncrementMinutesSnapshot) * session.BillingIncrementMinutesSnapshot);
    }

    /// <summary>
    /// Busca una mesa y su sesión activa; lanza NotFoundException si falta alguna de las dos.
    /// </summary>
    private static async Task<(BilliardTable Table, BilliardSession Session)> ActiveTableAsync(
        Guid tableId, AppDbContext db, CancellationToken ct)
    {
        var table = await db.BilliardTables.FirstOrDefaultAsync(x => x.Id == tableId, ct);
        var session = table is null ? null : await db.BilliardSessions.FirstOrDefaultAsync(
            x => x.BilliardTableId == table.Id && x.Status == BilliardSessionStatus.Active, ct);
        if (table is null || session is null) throw new NotFoundException("No se encontró la sesión activa de billar.");
        return (table, session);
    }

    /// <summary>
    /// Envía el evento SignalR "tableUpdated" al grupo "tenant:{tenantId}" con el estado de la mesa y de la sesión,
    /// para que todas las pantallas del negocio se actualicen en tiempo real.
    /// </summary>
    private static Task BroadcastAsync(IHubContext<BilliardsHub> hub, Guid tenantId,
        BilliardTable table, BilliardSession session, CancellationToken ct) =>
        hub.Clients.Group($"tenant:{tenantId}").SendAsync("tableUpdated", new
        {
            TableId = table.Id, TableName = table.Name, Status = table.Status,
            SessionId = session.Id, session.StartedAtUtc, session.TotalPausedSeconds,
            SessionStatus = session.Status
        }, ct);
}






