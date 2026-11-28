namespace BillaresPos.Application.Common.Abstractions;

/// <summary>
/// Reloj del sistema abstraído para poder controlar la hora en pruebas.
/// </summary>
public interface IClock
{
    /// <summary>Fecha y hora actual en UTC.</summary>
    DateTimeOffset UtcNow { get; }
}
