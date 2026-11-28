using BillaresPos.Domain.Common;

namespace BillaresPos.Domain.CashManagement;

/// <summary>
/// Turno de caja de un cajero: se abre con una base en efectivo y al cerrarlo se compara
/// el efectivo esperado contra el efectivo contado.
/// </summary>
public sealed class CashShift : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    /// <summary>Cajero dueño del turno.</summary>
    public Guid UserId { get; set; }
    public DateTimeOffset OpenedAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    /// <summary>Base en efectivo con la que se abrió la caja.</summary>
    public decimal OpeningCash { get; set; }
    /// <summary>Efectivo que debería haber; al abrir es igual a la base y se recalcula al cerrar el turno.</summary>
    public decimal ExpectedCash { get; set; }
    /// <summary>Efectivo contado físicamente al cerrar; null mientras el turno está abierto.</summary>
    public decimal? CountedCash { get; set; }
    /// <summary>Contado menos esperado al cierre (negativo = faltante, positivo = sobrante).</summary>
    public decimal? Difference { get; set; }
    public CashShiftStatus Status { get; set; } = CashShiftStatus.Open;
}
