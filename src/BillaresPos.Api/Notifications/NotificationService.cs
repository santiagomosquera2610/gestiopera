using BillaresPos.Domain.Notifications;
using BillaresPos.Infrastructure.Identity;
using BillaresPos.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace BillaresPos.Api.Notifications;

/// <summary>
/// Servicio que crea las notificaciones dirigidas a los propietarios (rol OWNER) de un negocio,
/// una por cada canal habilitado según sus preferencias.
/// </summary>
public sealed class NotificationService(AppDbContext dbContext, IConfiguration configuration)
{
    /// <summary>
    /// Crea (sin guardar) las notificaciones para los propietarios activos del negocio que deban recibir este tipo:
    /// siempre InApp; Push si tiene dispositivos activos y no lo desactivó; Email si Email:Enabled y hay correo
    /// (de preferencias o del usuario); WhatsApp si el tipo lo permite y lo tiene habilitado con número.
    /// </summary>
    /// <remarks>
    /// Solo agrega las entidades al DbContext: quien llama debe ejecutar SaveChangesAsync y encolar la entrega
    /// (<see cref="Jobs.NotificationJobs.DeliverAsync"/>) de los ids devueltos.
    /// </remarks>
    /// <param name="saleAmount">Valor de la venta, usado para el modo "notificar solo ventas por encima de un monto".</param>
    /// <returns>Ids de todas las notificaciones creadas (todos los canales).</returns>
    public async Task<IReadOnlyList<Guid>> CreateForOwnersAsync(
        Guid tenantId, NotificationType type, string title, string body, string referenceType,
        Guid referenceId, DateTimeOffset createdAt, decimal? saleAmount, CancellationToken cancellationToken)
    {
        var ownerRoleId = await dbContext.Roles.Where(x => x.NormalizedName == "OWNER").Select(x => x.Id).SingleAsync(cancellationToken);
        var ownerIds = await (from userRole in dbContext.Set<IdentityUserRole<Guid>>()
            join user in dbContext.Users.IgnoreQueryFilters() on userRole.UserId equals user.Id
            where userRole.RoleId == ownerRoleId && user.TenantId == tenantId && user.IsActive
            select user.Id).Distinct().ToListAsync(cancellationToken);
        var ownerEmails = await dbContext.Users.IgnoreQueryFilters()
            .Where(x => ownerIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.Email, cancellationToken);
        var emailEnabled = bool.Parse(configuration["Email:Enabled"] ?? "false");
        var preferences = await dbContext.NotificationPreferences.IgnoreQueryFilters()
            .Where(x => x.TenantId == tenantId && ownerIds.Contains(x.UserId)).ToDictionaryAsync(x => x.UserId, cancellationToken);
        var deviceUserIds = await dbContext.PushDeviceTokens.IgnoreQueryFilters()
            .Where(x => x.TenantId == tenantId && x.IsActive && ownerIds.Contains(x.UserId))
            .Select(x => x.UserId).Distinct().ToListAsync(cancellationToken);
        var recipients = ownerIds.Where(ownerId => ShouldReceive(type, saleAmount, preferences.GetValueOrDefault(ownerId))).ToList();
        var notifications = new List<Notification>();
        foreach (var ownerId in recipients)
        {
            notifications.Add(CreateNotification(tenantId, ownerId, NotificationChannel.InApp, type, title, body, referenceType, referenceId, createdAt));
            var preference = preferences.GetValueOrDefault(ownerId);
            if (deviceUserIds.Contains(ownerId) && (preference is null || preference.PushEnabled))
                notifications.Add(CreateNotification(tenantId, ownerId, NotificationChannel.Push, type, title, body, referenceType, referenceId, createdAt));
            var emailAddress = preferences.GetValueOrDefault(ownerId)?.EmailAddress ?? ownerEmails.GetValueOrDefault(ownerId);
            if (emailEnabled && !string.IsNullOrWhiteSpace(emailAddress))
                notifications.Add(CreateNotification(tenantId, ownerId, NotificationChannel.Email, type, title, body, referenceType, referenceId, createdAt));
            var whatsappAllowed = type is NotificationType.SaleCompleted or NotificationType.SaleCancelled
                or NotificationType.PurchaseCompleted or NotificationType.StockLow or NotificationType.StockCritical
                or NotificationType.OutOfStock or NotificationType.CashDifference;
            if (whatsappAllowed && preference is { WhatsAppEnabled: true } && !string.IsNullOrWhiteSpace(preference.WhatsAppPhoneNumber))
                notifications.Add(CreateNotification(tenantId, ownerId, NotificationChannel.WhatsApp, type, title, body, referenceType, referenceId, createdAt));
        }
        dbContext.Notifications.AddRange(notifications);
        return notifications.Select(x => x.Id).ToList();
    }

    /// <summary>
    /// Decide si un propietario recibe la notificación. Solo filtra las de venta completada según su modo:
    /// Never = nunca, AboveAmount = si la venta alcanza el monto configurado, cualquier otro = siempre.
    /// Sin preferencias guardadas, o para otros tipos, siempre la recibe.
    /// </summary>
    private static bool ShouldReceive(NotificationType type, decimal? saleAmount, NotificationPreference? preference)
    {
        if (type != NotificationType.SaleCompleted || preference is null) return true;
        return preference.SaleNotificationMode switch
        {
            SaleNotificationMode.Never => false,
            SaleNotificationMode.AboveAmount => saleAmount is not null && saleAmount >= preference.SaleNotificationAmount,
            _ => true
        };
    }

    /// <summary>
    /// Construye una entidad Notification en estado Pending para el destinatario y canal indicados.
    /// </summary>
    private static Notification CreateNotification(
        Guid tenantId, Guid recipientUserId, NotificationChannel channel, NotificationType type,
        string title, string body, string referenceType, Guid referenceId, DateTimeOffset createdAt) => new()
    {
        Id = Guid.NewGuid(), TenantId = tenantId, RecipientUserId = recipientUserId, Channel = channel,
        Type = type, Title = title, Body = body, ReferenceType = referenceType, ReferenceId = referenceId,
        Status = NotificationStatus.Pending, CreatedAt = createdAt
    };
}