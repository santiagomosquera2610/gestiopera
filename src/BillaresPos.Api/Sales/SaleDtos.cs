using BillaresPos.Domain.Sales;

namespace BillaresPos.Api.Sales;

/// <summary>
/// Solicitud para registrar una venta directa (mostrador): descuento, cliente y notas opcionales,
/// productos vendidos y pagos recibidos.
/// </summary>
public sealed record CreateSaleRequest(
    decimal Discount,
    string? CustomerName,
    string? Notes,
    IReadOnlyList<CreateSaleItemRequest> Items,
    IReadOnlyList<CreateSalePaymentRequest> Payments);

/// <summary>
/// Línea de una venta: producto y cantidad (el precio lo toma el servidor del producto).
/// </summary>
public sealed record CreateSaleItemRequest(
    Guid ProductId,
    decimal Quantity);

/// <summary>
/// Pago de una venta o de un cierre de mesa: medio de pago (efectivo, Nequi, Daviplata, tarjeta, etc.) y monto.
/// </summary>
public sealed record CreateSalePaymentRequest(
    PaymentMethod Method,
    decimal Amount);

/// <summary>
/// Resumen de una venta registrada: número consecutivo, subtotal, descuento, total, estado y número de líneas.
/// </summary>
public sealed record SaleResponse(
    Guid Id,
    long SequentialNumber,
    decimal Subtotal,
    decimal Discount,
    decimal Total,
    SaleStatus Status,
    int ItemCount);

/// <summary>
/// Solicitud para anular una venta indicando el motivo.
/// </summary>
public sealed record CancelSaleRequest(string Reason);


/// <summary>
/// Fila del historial de ventas: número, fecha, estado, total, cajero, cliente, mesa (si vino de una mesa),
/// cantidad de líneas y medios de pago usados.
/// </summary>
public sealed record SaleListItemResponse(
    Guid Id,
    long SequentialNumber,
    DateTimeOffset CreatedAt,
    string Status,
    decimal Total,
    string CashierName,
    string? CustomerName,
    string? TableName,
    int ItemCount,
    IReadOnlyList<string> PaymentMethods);

/// <summary>
/// Página del historial de ventas: filas de la página, total de ventas que cumplen el filtro, página, tamaño de página
/// y total vendido (solo ventas completadas) de todo el filtro.
/// </summary>
public sealed record SaleListResponse(IReadOnlyList<SaleListItemResponse> Items, int Total, int Page, int PageSize, decimal TotalAmount);

/// <summary>
/// Detalle completo de una venta: totales, cajero, cliente, líneas y pagos; si viene de una mesa de billar,
/// también la mesa, los minutos cobrados y el inicio/fin de la sesión.
/// </summary>
public sealed record SaleDetailResponse(
    Guid Id,
    long SequentialNumber,
    DateTimeOffset CreatedAt,
    string Status,
    decimal Subtotal,
    decimal Discount,
    decimal Total,
    string? CashierName,
    string? CustomerName,
    string? TableName,
    int? BilliardMinutes,
    IReadOnlyList<SaleDetailItemResponse> Items,
    IReadOnlyList<SaleDetailPaymentResponse> Payments,
    DateTimeOffset? BilliardStartedAt,
    DateTimeOffset? BilliardEndedAt);

/// <summary>
/// Línea del detalle de venta; ItemType indica si es producto o tiempo de billar.
/// </summary>
public sealed record SaleDetailItemResponse(
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    decimal Subtotal,
    string ItemType);

/// <summary>
/// Pago del detalle de venta, con el medio de pago como texto.
/// </summary>
public sealed record SaleDetailPaymentResponse(string Method, decimal Amount);
