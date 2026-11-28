using BillaresPos.Domain.CashManagement;
using BillaresPos.Domain.Sales;

namespace BillaresPos.Api.CashManagement;

/// <summary>
/// Solicitud para abrir un turno de caja con el efectivo inicial (base) del cajón.
/// </summary>
public sealed record OpenCashShiftRequest(decimal OpeningCash);
/// <summary>
/// Solicitud para cerrar un turno de caja con el efectivo contado físicamente (arqueo).
/// </summary>
public sealed record CloseCashShiftRequest(decimal CountedCash);
/// <summary>
/// Solicitud para registrar un gasto (salida de dinero) en el turno abierto: valor, medio de pago, categoría y descripción.
/// </summary>
public sealed record CreateExpenseRequest(decimal Amount, ExpensePaymentMethod PaymentMethod, string Category, string? Description);
/// <summary>
/// Turno de caja: apertura/cierre, base, efectivo esperado, efectivo contado y Difference = contado - esperado.
/// </summary>
public sealed record CashShiftResponse(Guid Id, Guid UserId, DateTimeOffset OpenedAt, DateTimeOffset? ClosedAt, decimal OpeningCash, decimal ExpectedCash, decimal? CountedCash, decimal? Difference, CashShiftStatus Status);
/// <summary>
/// Resumen en vivo de un turno: base, ventas en efectivo, gastos en efectivo y ExpectedCash = base + ventas - gastos.
/// </summary>
public sealed record CashShiftSummaryResponse(Guid Id, decimal OpeningCash, decimal CashSales, decimal CashExpenses, decimal ExpectedCash, CashShiftStatus Status);
/// <summary>
/// Fila del historial de turnos cerrados, con ventas y gastos en efectivo además de los datos del arqueo.
/// </summary>
public sealed record CashShiftHistoryResponse(Guid Id, Guid UserId, DateTimeOffset OpenedAt, DateTimeOffset? ClosedAt, decimal OpeningCash, decimal CashSales, decimal CashExpenses, decimal ExpectedCash, decimal? CountedCash, decimal? Difference, CashShiftStatus Status);
/// <summary>
/// Gasto registrado en caja.
/// </summary>
public sealed record ExpenseResponse(Guid Id, decimal Amount, ExpensePaymentMethod PaymentMethod, string Category, string? Description, DateTimeOffset CreatedAt);
