using BillaresPos.Domain.Common;

namespace BillaresPos.Domain.CashManagement;

/// <summary>
/// Gasto del negocio (servicios, insumos, etc.). Los gastos en efectivo afectan el cuadre del turno de caja.
/// </summary>
public sealed class Expense : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    /// <summary>Turno de caja en el que se registró; es nullable aunque el endpoint actual siempre lo asigna.</summary>
    public Guid? CashShiftId { get; set; }
    public decimal Amount { get; set; }
    public ExpensePaymentMethod PaymentMethod { get; set; }
    /// <summary>Categoría libre escrita por el usuario (texto, no catálogo).</summary>
    public string Category { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
