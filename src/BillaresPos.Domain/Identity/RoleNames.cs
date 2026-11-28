namespace BillaresPos.Domain.Identity;

/// <summary>
/// Nombres de los roles del sistema, tal como se guardan en ASP.NET Identity y en los tokens.
/// </summary>
public static class RoleNames
{
    /// <summary>Dueño del negocio: acceso total.</summary>
    public const string Owner = "OWNER";
    /// <summary>Administrador del local.</summary>
    public const string Administrator = "ADMINISTRATOR";
    /// <summary>Cajero: opera ventas, mesas y caja.</summary>
    public const string Cashier = "CASHIER";

    /// <summary>Todos los roles; útil para crearlos al arrancar o validar valores.</summary>
    public static readonly string[] All = [Owner, Administrator, Cashier];
}
