namespace BillaresPos.Domain.Billiards;

/// <summary>
/// Estado operativo de una mesa.
/// </summary>
public enum BilliardTableStatus
{
    /// <summary>Libre, sin sesión abierta.</summary>
    Available = 1,
    /// <summary>Con una sesión activa corriendo.</summary>
    Occupied = 2,
    /// <summary>Con sesión abierta pero el reloj detenido.</summary>
    Paused = 3
}

