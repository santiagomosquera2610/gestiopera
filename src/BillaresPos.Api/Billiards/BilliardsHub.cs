using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace BillaresPos.Api.Billiards;

/// <summary>
/// Hub de SignalR para notificar en tiempo real los cambios de mesas y sesiones de billar.
/// Requiere usuario autenticado; cada conexión se agrupa por negocio.
/// </summary>
[Authorize]
public sealed class BilliardsHub : Hub
{
    /// <summary>
    /// Al conectarse, agrega la conexión al grupo "tenant:{tenant_id}" según el claim del JWT,
    /// para que solo reciba los eventos de su propio negocio.
    /// </summary>
    public override async Task OnConnectedAsync()
    {
        var tenantId = Context.User?.FindFirstValue("tenant_id");
        if (!string.IsNullOrWhiteSpace(tenantId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"tenant:{tenantId}");
        }

        await base.OnConnectedAsync();
    }
}

