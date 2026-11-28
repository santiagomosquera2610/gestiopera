namespace BillaresPos.Domain.Sales;

/// <summary>
/// Tipo de línea dentro de una venta.
/// </summary>
public enum SaleItemType
{
    /// <summary>Producto del inventario.</summary>
    Product = 1,
    /// <summary>Cobro por tiempo de uso de una mesa de billar.</summary>
    BilliardTime = 2
}

