using BillaresPos.Domain.Common;

namespace BillaresPos.Domain.Sales;

/// <summary>
/// Línea de una venta: un producto vendido o el cobro de tiempo de billar.
/// </summary>
public sealed class SaleItem : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid SaleId { get; set; }
    /// <summary>Producto vendido; es null cuando la línea es tiempo de billar.</summary>
    public Guid? ProductId { get; set; }
    /// <summary>Descripción copiada al momento de vender, para que el recibo no cambie si luego renombran el producto.</summary>
    public string DescriptionSnapshot { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    /// <summary>Costo promedio del producto en el momento de la venta; sirve para calcular costo de ventas y utilidad.</summary>
    public decimal UnitCostAtSale { get; set; }
    public decimal Subtotal { get; set; }
    /// <summary>Indica si la línea es un producto o tiempo de mesa de billar.</summary>
    public SaleItemType ItemType { get; set; }
    public Sale Sale { get; set; } = null!;
}

