namespace BillaresPos.Application.Common.Abstractions;

/// <summary>
/// Generación de documentos PDF del sistema.
/// </summary>
public interface IPdfService
{
    /// <summary>Genera el recibo de una venta y devuelve los bytes del PDF.</summary>
    byte[] CreateSalesReceipt(SalesReceiptPdfModel model);
    /// <summary>Genera el reporte de un periodo comparado con el periodo anterior y devuelve los bytes del PDF.</summary>
    byte[] CreateMonthlyReport(MonthlyReportPdfModel model);
}

/// <summary>
/// Datos para el recibo de venta. TableName y las fechas de billar solo vienen cuando la venta salió de una mesa.
/// </summary>
public sealed record SalesReceiptPdfModel(
    string BusinessName,
    string Currency,
    long SaleNumber,
    DateTimeOffset CreatedAt,
    string CashierName,
    string? CustomerName,
    IReadOnlyList<SalesReceiptPdfItem> Items,
    decimal Subtotal,
    decimal Discount,
    decimal Total,
    IReadOnlyList<SalesReceiptPdfPayment> Payments,
    string? TableName = null,
    DateTimeOffset? BilliardStartedAt = null,
    DateTimeOffset? BilliardEndedAt = null);

/// <summary>
/// Línea del recibo; IsBilliardTime indica si es cobro de tiempo de mesa.
/// </summary>
public sealed record SalesReceiptPdfItem(
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    decimal Subtotal,
    bool IsBilliardTime);

/// <summary>
/// Pago mostrado en el recibo (nombre del medio de pago y monto).
/// </summary>
public sealed record SalesReceiptPdfPayment(string Method, decimal Amount);

/// <summary>
/// Datos del reporte: rango de fechas, métricas del periodo actual y del periodo anterior para comparar.
/// </summary>
public sealed record MonthlyReportPdfModel(
    string BusinessName,
    string Currency,
    DateOnly From,
    DateOnly To,
    ReportPdfMetrics Current,
    ReportPdfMetrics Previous,
    DateOnly? PreviousFrom = null,
    DateOnly? PreviousTo = null,
    IReadOnlyList<ReportPdfSection>? Sections = null,
    DateTimeOffset? GeneratedAt = null);

/// <summary>
/// Sección de detalle del informe PDF (por ejemplo "Productos más vendidos"): un título y filas ya formateadas.
/// </summary>
public sealed record ReportPdfSection(string Title, IReadOnlyList<ReportPdfRow> Rows);

/// <summary>
/// Fila de una sección del informe: etiqueta, valor principal y un detalle opcional (ej. "12 unidades · utilidad $ 40.000").
/// </summary>
public sealed record ReportPdfRow(string Label, string Value, string? Detail = null);

/// <summary>
/// Métricas de un periodo: ventas (productos y billar), costo de ventas, utilidad bruta, gastos,
/// resultado operativo, pagos en efectivo vs electrónicos, horas de billar y número de ventas.
/// </summary>
public sealed record ReportPdfMetrics(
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
    int CancelledSales);
