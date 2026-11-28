namespace BillaresPos.Domain.Sales;

/// <summary>
/// Estado de una venta.
/// </summary>
public enum SaleStatus
{
    /// <summary>Venta registrada y vigente.</summary>
    Completed = 1,
    /// <summary>Venta anulada; su inventario se devuelve con movimientos tipo Return.</summary>
    Cancelled = 2
}

