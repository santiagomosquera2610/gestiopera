using BillaresPos.Domain.Common;

namespace BillaresPos.Domain.Purchases;

/// <summary>
/// Compra de mercancía a un proveedor. Al registrarla se suma stock a los productos,
/// se generan movimientos de inventario tipo Purchase y se recalcula el costo promedio.
/// </summary>
public sealed class Purchase : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string? Supplier { get; set; }
    /// <summary>Número o referencia de la factura del proveedor (opcional).</summary>
    public string? InvoiceReference { get; set; }
    /// <summary>Fecha de la compra según la factura (sin hora); CreatedAt es cuándo se registró en el sistema.</summary>
    public DateOnly PurchaseDate { get; set; }
    /// <summary>Suma de los subtotales de las líneas.</summary>
    public decimal Total { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public ICollection<PurchaseItem> Items { get; set; } = new List<PurchaseItem>();
}

