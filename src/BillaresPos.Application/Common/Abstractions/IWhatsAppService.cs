namespace BillaresPos.Application.Common.Abstractions;

/// <summary>
/// Tipo de mensaje de WhatsApp.
/// </summary>
public enum WhatsAppMessageType
{
    /// <summary>Plantilla aprobada en Meta, con parámetros para el cuerpo.</summary>
    Template,
    /// <summary>Texto libre.</summary>
    Text
}

/// <summary>
/// Mensaje de WhatsApp. Para Template se usan TemplateName, LanguageCode y BodyParameters; para Text se usa TextBody.
/// </summary>
public sealed record WhatsAppMessage(
    WhatsAppMessageType Type,
    string RecipientPhoneNumber,
    string? TemplateName = null,
    string? LanguageCode = null,
    IReadOnlyList<string>? BodyParameters = null,
    string? TextBody = null);

/// <summary>
/// Envío de mensajes de WhatsApp (Meta Cloud API o implementación falsa en desarrollo).
/// </summary>
public interface IWhatsAppService
{
    /// <summary>Envía un mensaje de plantilla o de texto al número indicado.</summary>
    Task SendAsync(WhatsAppMessage message, CancellationToken cancellationToken = default);
    /// <summary>Envía un archivo (por ejemplo un PDF) como documento con un texto de acompañamiento.</summary>
    Task SendDocumentAsync(string recipientPhoneNumber, byte[] content, string fileName, string caption, CancellationToken cancellationToken = default);
}