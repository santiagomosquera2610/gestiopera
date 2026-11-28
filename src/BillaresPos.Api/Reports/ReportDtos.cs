using BillaresPos.Domain.Sales;

namespace BillaresPos.Api.Reports;

/// <summary>
/// Reporte de un rango de fechas con sus métricas y las del periodo anterior de igual duración, para comparar.
/// </summary>
public sealed record ReportResponse(
    DateOnly From,
    DateOnly To,
    DateOnly PreviousFrom,
    DateOnly PreviousTo,
    ReportMetrics Current,
    ReportMetrics Previous);

/// <summary>
/// KPIs de un periodo: ventas brutas, ingresos por productos y por billar, costo de lo vendido (CostOfGoodsSold),
/// utilidad bruta = ventas - costo, gastos, resultado operativo = utilidad bruta - gastos, pagos en efectivo y
/// electrónicos, horas de billar, conteo de ventas completadas/anuladas y desgloses por día, empleado, producto, hora y mesa.
/// </summary>
public sealed record ReportMetrics(
    decimal GrossSales,
    decimal ProductRevenue,
    decimal BilliardRevenue,
    decimal CostOfGoodsSold,
    decimal GrossProfit,
    decimal Expenses,
    decimal OperatingResult,
    decimal CashPayments,
    decimal ElectronicPayments,
    decimal BilliardHours,
    int CompletedSales,
    int CancelledSales,
    IReadOnlyList<ReportPaymentRow> PaymentBreakdown,
    IReadOnlyList<ReportDailyRow> SalesByDay,
    IReadOnlyList<ReportEmployeeRow> SalesByEmployee,
    IReadOnlyList<ReportProductRow> SalesByProduct,
    IReadOnlyList<ReportHourRow> SalesByHour,
    IReadOnlyList<ReportTableRow> BilliardByTable);

/// <summary>
/// Total recaudado con un medio de pago en el periodo.
/// </summary>
public sealed record ReportPaymentRow(PaymentMethod Method, decimal Amount);
/// <summary>
/// Total vendido en un día (fecha local del negocio).
/// </summary>
public sealed record ReportDailyRow(DateOnly Date, decimal Amount);
/// <summary>
/// Total vendido y número de ventas de un empleado (usuario que registró la venta).
/// </summary>
public sealed record ReportEmployeeRow(Guid UserId, string EmployeeName, decimal Amount, int SalesCount);
/// <summary>
/// Total vendido y número de ventas por hora del día (0-23, hora local del negocio).
/// </summary>
public sealed record ReportHourRow(int Hour, decimal Amount, int SalesCount);
/// <summary>
/// Horas jugadas (sin pausas) y número de sesiones de una mesa de billar en el periodo.
/// </summary>
public sealed record ReportTableRow(Guid TableId, string TableName, decimal Hours, int Sessions);
/// <summary>
/// Ventas agrupadas por producto y descripción: cantidad, ingreso, costo y utilidad bruta.
/// ProductId es null para líneas que no son producto (p. ej. tiempo de billar).
/// </summary>
public sealed record ReportProductRow(Guid? ProductId, string ProductName, decimal Quantity, decimal Revenue, decimal Cost, decimal GrossProfit);