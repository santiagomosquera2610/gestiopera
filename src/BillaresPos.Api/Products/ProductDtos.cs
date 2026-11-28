using BillaresPos.Domain.Inventory;

namespace BillaresPos.Api.Products;

/// <summary>
/// Solicitud para crear un producto: nombre, SKU y categoría opcionales, costo unitario, precio de venta
/// y umbrales de stock mínimo y crítico (usados por las alertas de inventario).
/// </summary>
public sealed record CreateProductRequest(
    string Name,
    string? Sku,
    Guid? CategoryId,
    decimal UnitCost,
    decimal SalePrice,
    decimal MinimumStock,
    decimal CriticalStock);

/// <summary>
/// Solicitud para editar los datos de un producto (no incluye categoría ni stock actual).
/// </summary>
public sealed record UpdateProductRequest(
    string Name,
    string? Sku,
    decimal UnitCost,
    decimal SalePrice,
    decimal MinimumStock,
    decimal CriticalStock);
/// <summary>
/// Producto con precio de venta, costo promedio ponderado (AverageCost), stock actual y umbrales de alerta.
/// </summary>
public sealed record ProductResponse(
    Guid Id,
    string Name,
    string? Sku,
    Guid? CategoryId,
    decimal SalePrice,
    decimal AverageCost,
    decimal CurrentStock,
    decimal MinimumStock,
    decimal CriticalStock,
    bool IsActive);

/// <summary>
/// Solicitud de ajuste manual de inventario: cantidad, tipo de movimiento, costo unitario opcional y notas.
/// </summary>
public sealed record AdjustInventoryRequest(
    decimal Quantity,
    InventoryMovementType MovementType,
    decimal? UnitCost,
    string? Notes);

