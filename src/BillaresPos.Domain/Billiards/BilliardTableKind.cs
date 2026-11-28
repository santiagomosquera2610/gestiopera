namespace BillaresPos.Domain.Billiards;

/// <summary>
/// Tipo de mesa.
/// </summary>
public enum BilliardTableKind
{
    /// <summary>Mesa de billar: cobra tiempo según tarifa y fracción, además de consumos.</summary>
    Billiard = 1,
    /// <summary>Mesa normal del bar: no cobra tiempo, solo consumos.</summary>
    Regular = 2
}
