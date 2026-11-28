using BillaresPos.Domain.Common;

namespace BillaresPos.Domain.Notifications;

/// <summary>
/// Cuándo avisarle a un usuario sobre las ventas.
/// </summary>
public enum SaleNotificationMode
{
    /// <summary>Nunca notificar ventas.</summary>
    Never,
    /// <summary>Notificar todas las ventas.</summary>
    AllSales,
    /// <summary>Notificar solo ventas iguales o mayores a SaleNotificationAmount.</summary>
    AboveAmount
}

/// <summary>
/// Preferencias de notificación de un usuario: qué ventas le interesan y por qué canales recibir avisos.
/// </summary>
public sealed class NotificationPreference : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid UserId { get; set; }
    public SaleNotificationMode SaleNotificationMode { get; set; } = SaleNotificationMode.AllSales;
    /// <summary>Monto mínimo de venta para notificar cuando el modo es AboveAmount.</summary>
    public decimal SaleNotificationAmount { get; set; }
    public bool PushEnabled { get; set; } = true;
    public bool WhatsAppEnabled { get; set; }
    /// <summary>Número de WhatsApp destino del usuario.</summary>
    public string? WhatsAppPhoneNumber { get; set; }
    public string? EmailAddress { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
