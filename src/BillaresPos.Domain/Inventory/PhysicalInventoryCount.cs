using BillaresPos.Domain.Common;

namespace BillaresPos.Domain.Inventory;

/// <summary>
/// Conteo físico de inventario: compara lo que dice el sistema con lo contado en bodega
/// y genera ajustes por las diferencias.
/// </summary>
public sealed class PhysicalInventoryCount : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid CountedByUserId { get; set; }
    public DateTimeOffset CountedAt { get; set; }
    public ICollection<PhysicalInventoryCountItem> Items { get; set; } = new List<PhysicalInventoryCountItem>();
}

/// <summary>
/// Resultado del conteo para un producto dentro de un conteo físico.
/// </summary>
public sealed class PhysicalInventoryCountItem : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid PhysicalInventoryCountId { get; set; }
    public Guid ProductId { get; set; }
    /// <summary>Stock que tenía el sistema al momento del conteo.</summary>
    public decimal SystemQuantity { get; set; }
    /// <summary>Cantidad contada físicamente.</summary>
    public decimal PhysicalQuantity { get; set; }
    /// <summary>Diferencia entre lo contado y lo del sistema; se registra como movimiento de ajuste.</summary>
    public decimal Difference { get; set; }
    public PhysicalInventoryCount Count { get; set; } = null!;
}
