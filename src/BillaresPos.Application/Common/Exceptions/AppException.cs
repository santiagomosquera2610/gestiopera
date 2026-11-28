namespace BillaresPos.Application.Common.Exceptions;

/// <summary>
/// Excepción base de la aplicación. Lleva el código HTTP que debe devolver la API cuando se lanza.
/// </summary>
public abstract class AppException(string message) : Exception(message)
{
    /// <summary>Código HTTP asociado; 500 por defecto.</summary>
    public virtual int StatusCode => 500;
}

/// <summary>
/// El recurso pedido no existe (o no pertenece al negocio actual). Responde 404.
/// </summary>
public sealed class NotFoundException(string message) : AppException(message)
{
    public override int StatusCode => 404;
}

/// <summary>
/// El usuario no tiene permiso para la operación. Responde 403.
/// </summary>
public sealed class ForbiddenException(string message) : AppException(message)
{
    public override int StatusCode => 403;
}

/// <summary>
/// Datos de entrada inválidos o regla de negocio incumplida. Responde 400 con los errores por campo.
/// </summary>
public sealed class ValidationAppException(string message, IReadOnlyDictionary<string, string[]> errors) : AppException(message)
{
    /// <summary>Errores de validación agrupados por nombre de campo.</summary>
    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;
    public override int StatusCode => 400;
}
