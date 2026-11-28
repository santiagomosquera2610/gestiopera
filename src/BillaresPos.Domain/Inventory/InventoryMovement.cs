using BillaresPos.Domain.Common;

namespace BillaresPos.Domain.Inventory;

/// <summary>
/// Registro histórico (kárdex) de cada entrada o salida de stock de un producto.
/// </summary>
public sealed class InventoryMovement : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ProductId { get; set; }
    public InventoryMovementType MovementType { get; set; }
    /// <summary>Cantidad con signo: positiva para entradas, negativa para salidas (por ejemplo ventas).</summary>
    public decimal Quantity { get; set; }
    /// <summary>Costo unitario asociado al movimiento, si aplica.</summary>
    public decimal? UnitCost { get; set; }
    /// <summary>Tipo de documento que originó el movimiento (por ejemplo "Sale", "Purchase", "BilliardSession").</summary>
    public string? ReferenceType { get; set; }
    /// <summary>Id del documento indicado en ReferenceType.</summary>
    public Guid? ReferenceId { get; set; }
    public string? Notes { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

