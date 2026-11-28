using BillaresPos.Application.Common.Abstractions;

namespace BillaresPos.Infrastructure.Notifications;

/// <summary>
/// Implementación vacía de correo. Se registra cuando Email:Enabled es false: no envía nada ni deja log.
/// </summary>
public sealed class DisabledEmailService : IEmailService
{
    /// <summary>No hace nada y termina de inmediato.</summary>
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default) => Task.CompletedTask;
}