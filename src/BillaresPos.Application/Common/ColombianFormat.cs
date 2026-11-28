using System.Globalization;

namespace BillaresPos.Application.Common;

/// <summary>
/// Formato numérico colombiano: punto como separador de miles y coma como separador decimal.
/// </summary>
public static class ColombianFormat
{
    private static readonly NumberFormatInfo Numbers = new() { NumberGroupSeparator = ".", NumberDecimalSeparator = "," };

    /// <summary>
    /// Formatea un valor con el formato indicado (por defecto "N0", sin decimales), por ejemplo 12500 -> "12.500".
    /// </summary>
    public static string Number(decimal value, string format = "N0") => value.ToString(format, Numbers);
}
