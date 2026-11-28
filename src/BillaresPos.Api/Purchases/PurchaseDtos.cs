namespace BillaresPos.Api.Purchases;

/// <summary>
/// Solicitud para registrar una compra a proveedor: proveedor y referencia de factura opcionales,
/// fecha de compra y productos comprados.
/// </summary>
public sealed record CreatePurchaseRequest(
    string? Supplier,
    string? InvoiceReference,
    DateOnly PurchaseDate,
    IReadOnlyList<CreatePurchaseItemRequest> Items);

/// <summary>
/// Línea de compra: producto, cantidad recibida y costo unitario pagado.
/// </summary>
public sealed record CreatePurchaseItemRequest(
    Guid ProductId,
    decimal Quantity,
    decimal UnitCost);

/// <summary>
/// Compra registrada: id, fecha, valor total y número de líneas.
/// </summary>
public sealed record PurchaseResponse(
    Guid Id,
    DateOnly PurchaseDate,
    decimal Total,
    int ItemCount);

