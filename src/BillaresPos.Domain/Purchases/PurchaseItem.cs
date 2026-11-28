using BillaresPos.Domain.Common;

namespace BillaresPos.Domain.Purchases;

/// <summary>
/// Línea de una compra: cuántas unidades de un producto entraron y a qué costo unitario.
/// Su costo alimenta el recálculo del costo promedio del producto.
/// </summary>
public sealed class PurchaseItem : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid PurchaseId { get; set; }
    public Guid ProductId { get; set; }
    public decimal Quantity { get; set; }
    /// <summary>Costo pagado al proveedor por cada unidad en esta compra.</summary>
    public decimal UnitCost { get; set; }
    public decimal Subtotal { get; set; }
    public Purchase Purchase { get; set; } = null!;
}

