namespace BillaresPos.Domain.CashManagement;

/// <summary>
/// Medio con el que se pagó un gasto del negocio.
/// </summary>
public enum ExpensePaymentMethod
{
    /// <summary>Efectivo sacado de la caja.</summary>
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
