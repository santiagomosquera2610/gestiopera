using BillaresPos.Domain.Common;

namespace BillaresPos.Domain.Reports;

/// <summary>
/// Estado de generación de un documento PDF.
/// </summary>
public enum GeneratedDocumentStatus
{
    /// <summary>En cola, aún no generado.</summary>
    Pending,
    /// <summary>Generado; el archivo está en Content.</summary>
    Generated,
    /// <summary>Falló la generación; el detalle queda en Error.</summary>
    Failed
}

/// <summary>
/// Documento (PDF) generado en segundo plano, como el recibo de una venta o un reporte, guardado en la base de datos.
/// </summary>
public sealed class GeneratedDocument : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    /// <summary>Tipo de documento, por ejemplo "SALE_RECEIPT".</summary>
    public string DocumentType { get; set; } = string.Empty;
    /// <summary>Id del registro al que pertenece el documento (por ejemplo la venta).</summary>
    public Guid? ReferenceId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = "application/pdf";
    /// <summary>Bytes del archivo; null mientras no se haya generado.</summary>
    public byte[]? Content { get; set; }
    public GeneratedDocumentStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? GeneratedAt { get; set; }
    public string? Error { get; set; }
}
