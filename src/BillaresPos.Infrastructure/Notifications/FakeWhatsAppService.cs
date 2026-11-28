using BillaresPos.Application.Common.Abstractions;
using Microsoft.Extensions.Logging;

namespace BillaresPos.Infrastructure.Notifications;

/// <summary>
/// WhatsApp simulado para desarrollo. Se registra cuando WhatsApp:Enabled es false: no envía nada, solo escribe en el log.
/// </summary>
public sealed class FakeWhatsAppService(ILogger<FakeWhatsAppService> logger) : IWhatsAppService
{
    /// <summary>Registra en el log el destinatario, el tipo y la plantilla del mensaje.</summary>
    public Task SendAsync(WhatsAppMessage message, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Fake WhatsApp message queued for {RecipientPhoneNumber}. Type: {MessageType}, Template: {TemplateName}",
            message.RecipientPhoneNumber, message.Type, message.TemplateName);
        return Task.CompletedTask;
    }
    /// <summary>Registra en el log el destinatario y el nombre del archivo.</summary>
    public Task SendDocumentAsync(string recipientPhoneNumber, byte[] content, string fileName, string caption, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Fake WhatsApp document queued for {RecipientPhoneNumber}: {FileName}", recipientPhoneNumber, fileName);
        return Task.CompletedTask;
    }}