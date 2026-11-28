namespace BillaresPos.Application.Common.Abstractions;

/// <summary>
/// Correo a enviar: destinatario, asunto, cuerpo y un adjunto opcional (contenido y nombre de archivo).
/// </summary>
public sealed record EmailMessage(string Recipient, string Subject, string Body, byte[]? AttachmentContent = null, string? AttachmentFileName = null);

/// <summary>
/// Envío de correos electrónicos. Hay implementaciones con SMTP, con Brevo y una deshabilitada.
/// </summary>
public interface IEmailService
{
    /// <summary>Envía el correo; las implementaciones reales lanzan excepción si falta configuración o el proveedor lo rechaza.</summary>
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}