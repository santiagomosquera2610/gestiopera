using BillaresPos.Domain.Common;

namespace BillaresPos.Domain.Billiards;

/// <summary>
/// Cuenta/sesión abierta en una mesa: guarda inicio, fin, pausas, los consumos cargados
/// y la tarifa congelada al abrirla. Al cerrarse se convierte en una venta.
/// </summary>
public sealed class BilliardSession : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid BilliardTableId { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    /// <summary>Momento de cierre; null mientras la sesión sigue activa.</summary>
    public DateTimeOffset? EndedAtUtc { get; set; }
    /// <summary>Segundos acumulados de pausas ya terminadas; se restan del tiempo cobrable.</summary>
    public long TotalPausedSeconds { get; set; }
    /// <summary>Inicio de la pausa en curso; null si la sesión no está pausada.</summary>
    public DateTimeOffset? PausedAtUtc { get; set; }
    /// <summary>Tarifa por hora de la mesa copiada al abrir la sesión; cambios posteriores a la mesa no la afectan.</summary>
    public decimal HourlyRateSnapshot { get; set; }
    /// <summary>Fracción de cobro en minutos copiada al abrir: el tiempo se redondea hacia arriba a múltiplos de este valor.</summary>
    public int BillingIncrementMinutesSnapshot { get; set; }
    public Guid OpenedByUserId { get; set; }
    public Guid? ClosedByUserId { get; set; }
    public BilliardSessionStatus Status { get; set; } = BilliardSessionStatus.Active;
    public ICollection<BilliardConsumption> Consumptions { get; set; } = new List<BilliardConsumption>();
}

