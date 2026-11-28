namespace BillaresPos.Domain.Sales;

/// <summary>
/// Medio con el que el cliente paga una venta.
/// </summary>
public enum PaymentMethod
{
    /// <summary>Efectivo (es el que cuenta para el cuadre de caja).</summary>
    Cash = 1,
    /// <summary>Billetera digital Nequi.</summary>
    Nequi = 2,
    /// <summary>Billetera digital Daviplata.</summary>
    Daviplata = 3,
    /// <summary>Tarjeta débito o crédito.</summary>
    Card = 4,
    /// <summary>Transferencia bancaria.</summary>
    BankTransfer = 5,
    /// <summary>Cualquier otro medio.</summary>
    Other = 6
}

