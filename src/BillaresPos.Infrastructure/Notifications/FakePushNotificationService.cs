using BillaresPos.Application.Common.Abstractions;
using Microsoft.Extensions.Logging;

namespace BillaresPos.Infrastructure.Notifications;

/// <summary>
/// Push simulado para desarrollo. Se registra cuando Firebase:Enabled es false: no envía nada, solo escribe en el log.
/// </summary>
public sealed class FakePushNotificationService(ILogger<FakePushNotificationService> logger) : IPushNotificationService
{
    /// <summary>Registra en el log cuántos dispositivos, el título y las claves de datos.</summary>
    public Task SendAsync(
        IReadOnlyCollection<string> deviceTokens,
        string title,
        string body,
        IReadOnlyDictionary<string, string> data,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Fake push notification sent to {DeviceCount} device(s): {Title}. Data keys: {DataKeys}",
            deviceTokens.Count,
            title,
            string.Join(",", data.Keys));
        return Task.CompletedTask;
    }
}
