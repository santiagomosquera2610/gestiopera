using BillaresPos.Domain.Common;

namespace BillaresPos.Domain.Billiards;

/// <summary>
/// Mesa del local. Puede ser de billar (cobra tiempo) o una mesa normal del bar (solo consumos).
/// </summary>
public sealed class BilliardTable : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    /// <summary>Tarifa por hora vigente; se copia a la sesión al abrirla.</summary>
    public decimal HourlyRate { get; set; }
    /// <summary>Fracción mínima de cobro en minutos (por ejemplo 15); se copia a la sesión al abrirla.</summary>
    public int BillingIncrementMinutes { get; set; }
    /// <summary>Tipo de mesa: Billiard cobra tiempo, Regular no cobra tiempo (solo consumos).</summary>
    public BilliardTableKind Kind { get; set; } = BilliardTableKind.Billiard;
    public BilliardTableStatus Status { get; set; } = BilliardTableStatus.Available;
    public bool IsActive { get; set; } = true;
}

