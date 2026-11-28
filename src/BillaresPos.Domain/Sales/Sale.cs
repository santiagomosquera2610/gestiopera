using BillaresPos.Domain.Common;

namespace BillaresPos.Domain.Sales;

/// <summary>
/// Venta (factura/recibo) del punto de venta. Puede venir de una venta directa de productos
/// o del cierre de una sesión de mesa (tiempo de billar + consumos).
/// </summary>
public sealed class Sale : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    /// <summary>Consecutivo legible de la venta dentro del negocio (el número que ve el cliente).</summary>
    public long SequentialNumber { get; set; }
    /// <summary>Turno de caja abierto del cajero al momento de vender; null si el usuario no tenía turno abierto.</summary>
    public Guid? CashShiftId { get; set; }
    /// <summary>Usuario (cajero) que registró la venta.</summary>
    public Guid UserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public SaleStatus Status { get; set; }
    public decimal Subtotal { get; set; }
    public decimal Discount { get; set; }
    public decimal Total { get; set; }
    /// <summary>
    /// Notas libres. Las ventas generadas al cerrar una mesa guardan aquí "Billiard session {id}",
    /// que es el vínculo usado para encontrar la sesión de billar asociada.
    /// </summary>
    public string? Notes { get; set; }
    public string? CustomerName { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public Guid? CancelledByUserId { get; set; }
    public string? CancellationReason { get; set; }
    public ICollection<SaleItem> Items { get; set; } = new List<SaleItem>();
    public ICollection<SalePayment> Payments { get; set; } = new List<SalePayment>();
}

