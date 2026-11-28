using BillaresPos.Application.Common.Abstractions;
using BillaresPos.Domain.CashManagement;
using BillaresPos.Domain.Sales;
using BillaresPos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BillaresPos.Api.Dashboard;

/// <summary>
/// Endpoint HTTP del tablero principal con los indicadores del día.
/// </summary>
public static class DashboardEndpoints
{
    /// <summary>
    /// Registra GET /api/dashboard con la política "AdministratorOrOwner".
    /// </summary>
    public static void MapDashboardEndpoints(this WebApplication app)
    {
        app.MapGet("/api/dashboard", GetAsync)
            .RequireAuthorization("AdministratorOrOwner")
            .WithTags("Dashboard");
    }

    /// <summary>
    /// Calcula los indicadores del día de negocio actual según la zona horaria del negocio.
    /// </summary>
    /// <remarks>
    /// GET /api/dashboard. Política "AdministratorOrOwner". Solo lectura; 401 si no hay negocio resuelto.
    /// Toma ventas completadas del día local (convertido a rango UTC): total bruto, ingresos por productos y por tiempo
    /// de billar, desglose por medio de pago y las 8 ventas más recientes. Suma todos los gastos del día,
    /// el efectivo esperado de todos los turnos abiertos, mesas activas vs. sesiones activas y hasta 8 productos con stock bajo.
    /// </remarks>
    private static async Task<IResult> GetAsync(
        AppDbContext db,
        ICurrentTenant currentTenant,
        IClock clock,
        CancellationToken ct)
    {
        if (currentTenant.TenantId is null)
            return Results.Unauthorized();

        var tenant = await db.Tenants.AsNoTracking()
            .SingleAsync(x => x.Id == currentTenant.TenantId.Value, ct);
        // El "día de negocio" va de medianoche a medianoche en hora local; se convierte a un rango UTC para filtrar.
        var timeZone = FindTimeZone(tenant.TimeZoneId);
        var localNow = TimeZoneInfo.ConvertTime(clock.UtcNow, timeZone);
        var businessDate = DateOnly.FromDateTime(localNow.DateTime);
        var localStart = businessDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var nextLocalStart = localStart.AddDays(1);
        var utcStart = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localStart, timeZone));
        var utcEnd = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(nextLocalStart, timeZone));

        var sales = db.Sales.AsNoTracking()
            .Where(x => x.CreatedAt >= utcStart && x.CreatedAt < utcEnd && x.Status == SaleStatus.Completed);
        var grossSales = await sales.SumAsync(x => (decimal?)x.Total, ct) ?? 0;

        var saleItems = db.SaleItems.AsNoTracking()
            .Where(x => x.Sale.CreatedAt >= utcStart && x.Sale.CreatedAt < utcEnd && x.Sale.Status == SaleStatus.Completed);
        var productRevenue = await saleItems.Where(x => x.ItemType == SaleItemType.Product).SumAsync(x => (decimal?)x.Subtotal, ct) ?? 0;
        var billiardRevenue = await saleItems.Where(x => x.ItemType == SaleItemType.BilliardTime).SumAsync(x => (decimal?)x.Subtotal, ct) ?? 0;
        var expenses = await db.Expenses.AsNoTracking()
            .Where(x => x.CreatedAt >= utcStart && x.CreatedAt < utcEnd)
            .SumAsync(x => (decimal?)x.Amount, ct) ?? 0;

        var paymentRows = await db.SalePayments.AsNoTracking()
            .Where(x => x.Sale.CreatedAt >= utcStart && x.Sale.CreatedAt < utcEnd && x.Sale.Status == SaleStatus.Completed)
            .GroupBy(x => x.Method)
            .Select(x => new { Method = x.Key, Amount = x.Sum(payment => payment.Amount) })
            .ToListAsync(ct);
        var paymentBreakdown = paymentRows
            .Select(x => new DashboardPaymentBreakdown(x.Method, x.Amount))
            .OrderByDescending(x => x.Amount)
            .ToList();

        var totalTables = await db.BilliardTables.CountAsync(x => x.IsActive, ct);
        var activeTables = await db.BilliardSessions.CountAsync(x => x.Status == Domain.Billiards.BilliardSessionStatus.Active, ct);
        var lowStockItems = await db.Products.AsNoTracking()
            .Where(x => x.IsActive && x.CurrentStock <= x.MinimumStock)
            .OrderBy(x => x.CurrentStock)
            .Take(8)
            .Select(x => new DashboardLowStockProduct(x.Id, x.Name, x.CurrentStock, x.MinimumStock, x.CriticalStock))
            .ToListAsync(ct);

        var openCash = await db.CashShifts.AsNoTracking()
            .Where(x => x.Status == CashShiftStatus.Open)
            .ToListAsync(ct);
        // Efectivo esperado sumando todos los turnos abiertos (base + ventas en efectivo - gastos en efectivo).
        decimal expectedCash = 0;
        foreach (var shift in openCash)
        {
            var cashSales = await db.SalePayments.AsNoTracking()
                .Where(x => x.Sale.CashShiftId == shift.Id && x.Sale.Status == SaleStatus.Completed && x.Method == PaymentMethod.Cash)
                .SumAsync(x => (decimal?)x.Amount, ct) ?? 0;
            var cashExpenses = await db.Expenses.AsNoTracking()
                .Where(x => x.CashShiftId == shift.Id && x.PaymentMethod == ExpensePaymentMethod.Cash)
                .SumAsync(x => (decimal?)x.Amount, ct) ?? 0;
            expectedCash += shift.OpeningCash + cashSales - cashExpenses;
        }

        var recentSaleEntities = await sales.Include(x => x.Items)
            .OrderByDescending(x => x.CreatedAt).Take(8).ToListAsync(ct);
        var recentSales = recentSaleEntities.Select(x =>
        {
            // El nombre de la mesa se extrae del texto de la línea de tiempo ("Tiempo de billar - {mesa} (N minutos)").
            var billiardItem = x.Items.FirstOrDefault(item => item.ItemType == SaleItemType.BilliardTime);
            var tableName = billiardItem?.DescriptionSnapshot.Replace("Tiempo de billar - ", string.Empty).Replace("Billiard time - ", string.Empty).Split(" (")[0];
            return new DashboardRecentSale(x.Id, x.SequentialNumber, x.CreatedAt, x.Total, x.Status, x.UserId,
                tableName, billiardItem is null ? null : (int)billiardItem.Quantity, billiardItem?.Subtotal);
        }).ToList();

        return Results.Ok(new DashboardResponse(
            businessDate,
            decimal.Round(grossSales, 2),
            decimal.Round(productRevenue, 2),
            decimal.Round(billiardRevenue, 2),
            decimal.Round(expenses, 2),
            decimal.Round(expectedCash, 2),
            activeTables,
            totalTables,
            lowStockItems.Count,
            paymentBreakdown,
            recentSales,
            lowStockItems));
    }

    /// <summary>
    /// Busca la zona horaria por id IANA; si "America/Bogota" no existe en el sistema (Windows),
    /// usa su equivalente "SA Pacific Standard Time". Para otros ids no encontrados la excepción se propaga.
    /// </summary>
    private static TimeZoneInfo FindTimeZone(string id)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch (TimeZoneNotFoundException) when (id == "America/Bogota")
        { return TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time"); }
    }
}
