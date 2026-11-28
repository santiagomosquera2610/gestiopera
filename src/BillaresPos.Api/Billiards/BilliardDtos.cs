using BillaresPos.Domain.Billiards;
using BillaresPos.Api.Sales;
using BillaresPos.Domain.Sales;

namespace BillaresPos.Api.Billiards;

/// <summary>
/// Solicitud para crear una mesa: nombre, tarifa por hora, fracción de cobro en minutos y tipo
/// (Billiard = mesa de billar con tiempo; Regular = mesa de bar, solo consumo).
/// </summary>
public sealed record CreateBilliardTableRequest(string Name, decimal HourlyRate, int BillingIncrementMinutes, BilliardTableKind Kind = BilliardTableKind.Billiard);

/// <summary>
/// Solicitud para editar nombre, tarifa por hora y fracción de cobro de una mesa existente (el tipo no cambia).
/// </summary>
public sealed record UpdateBilliardTableRequest(string Name, decimal HourlyRate, int BillingIncrementMinutes);

/// <summary>
/// Estado de una mesa para el tablero: datos de la mesa, sesión activa (si hay), tiempo pausado acumulado
/// y ConsumptionTotal = total consumido en la cuenta abierta de la sesión activa.
/// </summary>
public sealed record BilliardTableResponse(
    Guid Id,
    string Name,
    decimal HourlyRate,
    int BillingIncrementMinutes,
    BilliardTableStatus Status,
    Guid? ActiveSessionId,
    DateTimeOffset? StartedAtUtc,
    long TotalPausedSeconds,
    DateTimeOffset? PausedAtUtc,
    BilliardTableKind Kind,
    decimal ConsumptionTotal);

/// <summary>
/// Solicitud para agregar un producto (y su cantidad) a la cuenta de una sesión abierta.
/// </summary>
public sealed record AddBilliardConsumptionRequest(Guid ProductId, decimal Quantity);

/// <summary>
/// Solicitud para cambiar la cantidad de un consumo ya registrado en la sesión.
/// </summary>
public sealed record UpdateBilliardConsumptionRequest(decimal Quantity);

/// <summary>
/// Solicitud para cerrar una sesión y cobrarla: lista de pagos (método y monto) y nombre opcional del cliente.
/// </summary>
public sealed record CloseBilliardSessionRequest(IReadOnlyList<CreateSalePaymentRequest> Payments, string? CustomerName);

/// <summary>
/// Resumen de una sesión: tiempo transcurrido, minutos facturables, cobro por tiempo, total de consumos,
/// total general y la venta generada al cerrar (SaleId, null mientras esté abierta).
/// </summary>
public sealed record BilliardSessionResponse(
    Guid SessionId,
    Guid TableId,
    BilliardSessionStatus Status,
    long ElapsedSeconds,
    int BilledMinutes,
    decimal BilliardCharge,
    decimal ConsumptionTotal,
    decimal Total,
    Guid? SaleId,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? EndedAtUtc);



/// <summary>
/// Línea de consumo de una sesión, con la descripción y el precio unitario congelados al momento de agregarla.
/// </summary>
public sealed record BilliardConsumptionResponse(Guid Id, Guid ProductId, string DescriptionSnapshot, decimal Quantity, decimal UnitPrice, decimal Subtotal);

/// <summary>
/// Detalle completo de una sesión: mismos totales que <see cref="BilliardSessionResponse"/> más la lista de consumos.
/// </summary>
public sealed record BilliardSessionDetailResponse(Guid SessionId, Guid TableId, BilliardSessionStatus Status, long ElapsedSeconds, int BilledMinutes, decimal BilliardCharge, decimal ConsumptionTotal, decimal Total, IReadOnlyList<BilliardConsumptionResponse> Consumptions, DateTimeOffset StartedAtUtc, DateTimeOffset? EndedAtUtc);

