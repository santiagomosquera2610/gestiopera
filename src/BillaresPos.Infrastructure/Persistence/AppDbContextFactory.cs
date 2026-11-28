using BillaresPos.Application.Common.Abstractions;
using BillaresPos.Infrastructure.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BillaresPos.Infrastructure.Persistence;

/// <summary>
/// Fábrica que usan las herramientas de EF Core (dotnet ef migrations) en tiempo de diseño,
/// cuando no existe el contenedor de dependencias de la API.
/// </summary>
public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    /// <summary>
    /// Crea el contexto contra la base local de desarrollo, sin tenant ni usuario.
    /// </summary>
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Port=5432;Database=billares_pos;Username=billares_pos;Password=billares_pos_dev")
            .Options;

        return new AppDbContext(options, new DesignTimeCurrentTenant(), new DesignTimeCurrentUser(), new SystemClock());
    }

    /// <summary>
    /// Usuario vacío (no autenticado) para tiempo de diseño.
    /// </summary>
    private sealed class DesignTimeCurrentUser : ICurrentUser
    {
        public Guid? UserId => null;
        public Guid? TenantId => null;
        public string? Email => null;
        public bool IsAuthenticated => false;
        public bool IsInRole(string role) => false;
    }

    /// <summary>
    /// Tenant sin resolver para tiempo de diseño (valores por defecto de Colombia).
    /// </summary>
    private sealed class DesignTimeCurrentTenant : ICurrentTenant
    {
        public Guid? TenantId => null;
        public string? Slug => null;
        public string TimeZoneId => "America/Bogota";
        public string Currency => "COP";
        public bool IsResolved => false;
    }
}
