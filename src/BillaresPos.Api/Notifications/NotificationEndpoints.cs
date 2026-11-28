using BillaresPos.Application.Common.Abstractions;
using BillaresPos.Domain.Notifications;
using BillaresPos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BillaresPos.Api.Notifications;

/// <summary>
/// Endpoints HTTP de la bandeja de notificaciones in-app del usuario actual.
/// </summary>
public static class NotificationEndpoints
{
    /// <summary>
    /// Registra el grupo /api/notifications (política "CashierOrAbove") con el listado y la marca de leída.
    /// </summary>
    public static void MapNotificationEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/notifications")
            .RequireAuthorization("CashierOrAbove");

        // GET /api/notifications?unreadOnly=&pageSize=: notificaciones InApp del usuario actual, más recientes primero.
        // pageSize por defecto 50, limitado entre 1 y 100; unreadOnly=true devuelve solo las no leídas. Solo lectura.
        group.MapGet("", async (
            bool? unreadOnly,
            int? pageSize,
            AppDbContext dbContext,
            ICurrentUser currentUser,
            CancellationToken cancellationToken) =>
        {
            var size = Math.Clamp(pageSize ?? 50, 1, 100);
            var query = dbContext.Notifications.AsNoTracking()
                .Where(x => x.RecipientUserId == currentUser.UserId)
                .Where(x => x.Channel == NotificationChannel.InApp);

            if (unreadOnly == true)
            {
                query = query.Where(x => x.ReadAt == null);
            }

            var notifications = await query
                .OrderByDescending(x => x.CreatedAt)
                .Take(size)
                .Select(x => new NotificationResponse(
                    x.Id, x.Channel, x.Type, x.Status, x.Title, x.Body,
                    x.ReferenceType, x.ReferenceId, x.CreatedAt, x.SentAt, x.ReadAt))
                .ToListAsync(cancellationToken);

            return Results.Ok(notifications);
        });

        // POST /api/notifications/{id}/read: marca como leída una notificación del usuario actual (solo la primera vez
        // fija ReadAt). 404 si no existe o es de otro usuario; 204 si todo sale bien.
        group.MapPost("/{id:guid}/read", async (
            Guid id,
            AppDbContext dbContext,
            ICurrentUser currentUser,
            IClock clock,
            CancellationToken cancellationToken) =>
        {
            var notification = await dbContext.Notifications
                .SingleOrDefaultAsync(x => x.Id == id && x.RecipientUserId == currentUser.UserId, cancellationToken);

            if (notification is null)
            {
                return Results.NotFound();
            }

            notification.ReadAt ??= clock.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
            return Results.NoContent();
        });
    }
}

/// <summary>
/// Notificación para la bandeja del usuario: canal, tipo, estado de envío, contenido, entidad referenciada
/// (p. ej. "Product" o "Sale" con su id) y fechas de creación, envío y lectura.
/// </summary>
public sealed record NotificationResponse(
    Guid Id,
    NotificationChannel Channel,
    NotificationType Type,
    NotificationStatus Status,
    string Title,
    string Body,
    string? ReferenceType,
    Guid? ReferenceId,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SentAt,
    DateTimeOffset? ReadAt);
