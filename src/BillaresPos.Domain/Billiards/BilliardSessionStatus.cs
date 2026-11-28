namespace BillaresPos.Domain.Billiards;

/// <summary>
/// Estado de una sesión de mesa.
/// </summary>
public enum BilliardSessionStatus
{
    /// <summary>Sesión abierta (corriendo o en pausa).</summary>
    Active = 1,
    /// <summary>Sesión cerrada y ya cobrada.</summary>
    Closed = 2
}

