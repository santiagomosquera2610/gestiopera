namespace BillaresPos.Api.Inventory;

/// <summary>
/// Solicitud para confirmar un conteo físico de inventario con la lista de productos contados.
/// </summary>
public sealed record ConfirmPhysicalCountRequest(IReadOnlyList<PhysicalCountItemRequest> Items);
/// <summary>
/// Cantidad contada físicamente de un producto.
/// </summary>
public sealed record PhysicalCountItemRequest(Guid ProductId, decimal PhysicalQuantity);
/// <summary>
/// Resultado del conteo: id, fecha, número de productos contados y cuántos tuvieron ajuste.
/// </summary>
public sealed record PhysicalCountResponse(Guid Id, DateTimeOffset CountedAt, int ItemCount, int AdjustedItemCount);
