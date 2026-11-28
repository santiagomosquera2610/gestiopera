using BillaresPos.Domain.Sales;
using BillaresPos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BillaresPos.Api.Billiards;

/// <summary>
/// Datos de la sesión de billar asociada a una venta: nombre de la mesa, inicio y fin de la sesión.
/// </summary>
public sealed record BilliardSaleInfo(string TableName, DateTimeOffset StartedAtUtc, DateTimeOffset? EndedAtUtc);

/// <summary>
/// Utilidad para encontrar la sesión de billar que originó una venta (usada, por ejemplo, en los PDF de venta).
/// </summary>
public static class BilliardSaleLookup
{
    // Prefijo que el cierre de sesión escribe en Sale.Notes ("Billiard session {id}") para enlazar la venta con su sesión.
    private const string SessionPrefix = "Billiard session ";

    /// <summary>
    /// Si las notas de la venta tienen el formato "Billiard session {guid}", busca esa sesión y su mesa
    /// (ignorando los filtros globales pero restringiendo al mismo TenantId de la venta).
    /// </summary>
    /// <returns>La información de la sesión, o null si la venta no viene de una sesión de billar o la sesión no existe.</returns>
    public static async Task<BilliardSaleInfo?> FindAsync(AppDbContext db, Sale sale, CancellationToken ct)
    {
        if (sale.Notes?.StartsWith(SessionPrefix, StringComparison.Ordinal) != true ||
            !Guid.TryParse(sale.Notes[SessionPrefix.Length..], out var sessionId))
            return null;

        return await db.BilliardSessions.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.Id == sessionId && x.TenantId == sale.TenantId)
            .Join(db.BilliardTables.IgnoreQueryFilters().AsNoTracking(), session => session.BilliardTableId, table => table.Id,
                (session, table) => new BilliardSaleInfo(table.Name, session.StartedAtUtc, session.EndedAtUtc))
            .SingleOrDefaultAsync(ct);
    }
}
