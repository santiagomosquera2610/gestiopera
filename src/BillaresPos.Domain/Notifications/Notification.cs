using BillaresPos.Domain.Common;

namespace BillaresPos.Domain.Notifications;

/// <summary>
/// Canal por el que se entrega una notificación.
/// </summary>
public enum NotificationChannel
{
    /// <summary>Dentro de la aplicación (bandeja de notificaciones).</summary>
    InApp,
    /// <summary>Notificación push al navegador o dispositivo.</summary>
    Push,
    /// <summary>Mensaje de WhatsApp.</summary>
    WhatsApp,
    /// <summary>Correo electrónico.</summary>
    Email
}

/// <summary>
/// Estado de entrega de una notificación.
/// </summary>
public enum NotificationStatus
{
    /// <summary>Creada, aún no enviada.</summary>
    Pending,
    /// <summary>Enviada correctamente.</summary>
    Sent,
    /// <summary>Falló el envío; el detalle queda en Error.</summary>
    Failed
}

/// <summary>
/// Evento de negocio que dispara la notificación.
/// </summary>
public enum NotificationType
{
    /// <summary>Se registró una venta.</summary>
    SaleCompleted,
    /// <summary>Se anuló una venta.</summary>
    SaleCancelled,
    /// <summary>Se registró una compra.</summary>
    PurchaseCompleted,
    /// <summary>Un producto llegó al stock mínimo o menos.</summary>
    StockLow,
    /// <summary>Un producto llegó al stock crítico o menos.</summary>
    StockCritical,
    /// <summary>Un producto se agotó (stock en cero o negativo).</summary>
    OutOfStock,
    /// <summary>Un cierre de caja tuvo diferencia entre lo esperado y lo contado.</summary>
    CashDifference
}

/// <summary>
/// Notificación dirigida a un usuario por un canal concreto, con su estado de entrega.
/// </summary>
public sealed class Notification : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid RecipientUserId { get; set; }
    public NotificationChannel Channel { get; set; }
    public NotificationType Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    /// <summary>Tipo del registro relacionado (por ejemplo una venta o un producto).</summary>
    public string? ReferenceType { get; set; }
    /// <summary>Id del registro relacionado.</summary>
    public Guid? ReferenceId { get; set; }
    public NotificationStatus Status { get; set; }
    /// <summary>Id que devuelve el proveedor externo (WhatsApp, correo, push) al enviar.</summary>
    public string? ExternalMessageId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    /// <summary>Cuándo el usuario la marcó como leída; null si no la ha leído.</summary>
    public DateTimeOffset? ReadAt { get; set; }
    /// <summary>Mensaje de error si el envío falló.</summary>
    public string? Error { get; set; }
}


