using BillaresPos.Application.Common.Abstractions;

namespace BillaresPos.Infrastructure.Common;

/// <summary>
/// Reloj real: devuelve la hora UTC del sistema operativo.
/// </summary>
public sealed class SystemClock : IClock
{
    /// <summary>Hora actual en UTC.</summary>
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
