using BillaresPos.Domain.Common;

namespace BillaresPos.Domain.Billiards;

/// <summary>
/// Producto cargado a la cuenta de una mesa mientras la sesión está abierta.
/// Al cerrar la sesión estos consumos pasan como líneas de la venta.
/// </summary>
public sealed class BilliardConsumption : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid BilliardSessionId { get; set; }
    public Guid ProductId { get; set; }
    /// <summary>Nombre del producto copiado al momento de cargarlo.</summary>
    public string DescriptionSnapshot { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    /// <summary>Precio de venta copiado al momento de cargarlo.</summary>
    public decimal UnitPrice { get; set; }
    /// <summary>Costo promedio del producto en el momento del consumo.</summary>
    public decimal UnitCostAtConsumption { get; set; }
    public decimal Subtotal { get; set; }
    public Guid AddedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public BilliardSession BilliardSession { get; set; } = null!;
}

