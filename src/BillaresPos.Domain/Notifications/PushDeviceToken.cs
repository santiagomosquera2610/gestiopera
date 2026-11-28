using BillaresPos.Domain.Common;

namespace BillaresPos.Domain.Notifications;

/// <summary>
/// Token de notificaciones push registrado por un dispositivo o navegador de un usuario.
/// </summary>
public sealed class PushDeviceToken : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid UserId { get; set; }
    /// <summary>Token entregado por Firebase Cloud Messaging para enviar push a este dispositivo.</summary>
    public string Token { get; set; } = string.Empty;
    /// <summary>Identificador del dispositivo generado por el cliente.</summary>
    public string DeviceId { get; set; } = string.Empty;
    public string Platform { get; set; } = "web";
    /// <summary>Si es false, el token ya no se usa para enviar push.</summary>
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    /// <summary>Última vez que el dispositivo registró o refrescó el token.</summary>
    public DateTimeOffset LastSeenAt { get; set; }
}
