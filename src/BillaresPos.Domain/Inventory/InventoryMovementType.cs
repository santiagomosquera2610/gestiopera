namespace BillaresPos.Domain.Inventory;

/// <summary>
/// Motivo de un movimiento de inventario.
/// </summary>
public enum InventoryMovementType
{
    /// <summary>Carga inicial de stock.</summary>
    InitialStock = 1,
    /// <summary>Entrada por compra a proveedor.</summary>
    Purchase = 2,
    /// <summary>Salida por venta.</summary>
    Sale = 3,
    /// <summary>Reingreso por anulación de una venta.</summary>
    Return = 4,
    /// <summary>Salida por merma, daño o vencimiento.</summary>
    Waste = 5,
    /// <summary>Ajuste manual de stock.</summary>
    Adjustment = 6,
    /// <summary>Ajuste generado por un conteo físico de inventario.</summary>
    PhysicalCountAdjustment = 7
}

