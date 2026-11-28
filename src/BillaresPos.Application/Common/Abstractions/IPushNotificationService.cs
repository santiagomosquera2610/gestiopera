namespace BillaresPos.Application.Common.Abstractions;

/// <summary>
/// Envío de notificaciones push a dispositivos registrados (Firebase o implementación falsa en desarrollo).
/// </summary>
public interface IPushNotificationService
{
    /// <summary>
    /// Envía una notificación con título, cuerpo y datos extra (clave/valor) a todos los tokens indicados.
    /// </summary>
    Task SendAsync(
        IReadOnlyCollection<string> deviceTokens,
        string title,
        string body,
        IReadOnlyDictionary<string, string> data,
        CancellationToken cancellationToken = default);
}
