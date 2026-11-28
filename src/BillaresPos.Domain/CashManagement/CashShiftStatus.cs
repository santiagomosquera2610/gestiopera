namespace BillaresPos.Domain.CashManagement;

/// <summary>
/// Estado de un turno de caja.
/// </summary>
public enum CashShiftStatus
{
    /// <summary>Turno en curso.</summary>
    Open = 1,
    /// <summary>Turno cerrado con arqueo hecho.</summary>
    Closed = 2
}
