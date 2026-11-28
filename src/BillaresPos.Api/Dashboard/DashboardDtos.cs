using BillaresPos.Domain.Sales;

namespace BillaresPos.Api.Dashboard;

/// <summary>
/// Datos del tablero del día de negocio (en la zona horaria del negocio): ventas brutas, ingresos por productos
/// y por tiempo de billar, gastos, efectivo esperado en las cajas abiertas, ocupación de mesas, stock bajo,
/// desglose por medio de pago y últimas ventas.
/// </summary>
public sealed record DashboardResponse(
    DateOnly BusinessDate,
    decimal GrossSales,
    decimal ProductRevenue,
    decimal BilliardRevenue,
    decimal Expenses,
    decimal ExpectedCash,
    int ActiveTables,
    int TotalTables,
    int LowStockProducts,
    IReadOnlyList<DashboardPaymentBreakdown> PaymentBreakdown,
    IReadOnlyList<DashboardRecentSale> RecentSales,
    IReadOnlyList<DashboardLowStockProduct> LowStockItems);

/// <summary>
/// Total recaudado en el día con un medio de pago.
/// </summary>
public sealed record DashboardPaymentBreakdown(PaymentMethod Method, decimal Amount);

/// <summary>
/// Venta reciente del día; si incluye tiempo de billar trae la mesa, los minutos cobrados y el valor del tiempo.
/// </summary>
public sealed record DashboardRecentSale(
    Guid Id,
    long SequentialNumber,
    DateTimeOffset CreatedAt,
    decimal Total,
    SaleStatus Status,
    Guid UserId,
    string? BilliardTableName,
    int? BilliardMinutes,
    decimal? BilliardAmount);

/// <summary>
/// Producto con stock actual menor o igual al mínimo, con sus umbrales mínimo y crítico.
/// </summary>
public sealed record DashboardLowStockProduct(
    Guid Id,
    string Name,
    decimal CurrentStock,
    decimal MinimumStock,
    decimal CriticalStock);
