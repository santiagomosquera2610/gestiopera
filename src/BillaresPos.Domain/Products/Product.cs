using BillaresPos.Domain.Common;

namespace BillaresPos.Domain.Products;

/// <summary>
/// Producto que se vende en el bar (bebidas, comida, etc.) con su precio, costo y stock actual.
/// </summary>
public sealed class Product : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    /// <summary>Código interno opcional del producto.</summary>
    public string? Sku { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid? CategoryId { get; set; }
    public decimal SalePrice { get; set; }
    /// <summary>
    /// Costo promedio ponderado por unidad. Se recalcula con cada compra
    /// ((stock * costo anterior + costo de lo comprado) / nuevo stock) y se usa como costo de lo vendido.
    /// </summary>
    public decimal AverageCost { get; set; }
    /// <summary>Unidades disponibles hoy; las ventas restan, las compras y devoluciones suman.</summary>
    public decimal CurrentStock { get; set; }
    /// <summary>Umbral de stock bajo: si el stock llega a este valor o menos se genera alerta de stock bajo.</summary>
    public decimal MinimumStock { get; set; }
    /// <summary>Umbral de stock crítico (debe ser menor o igual a MinimumStock); al llegar a este valor o menos se genera alerta crítica.</summary>
    public decimal CriticalStock { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

