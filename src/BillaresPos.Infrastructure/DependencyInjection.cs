using BillaresPos.Application.Common.Abstractions;
using BillaresPos.Infrastructure.Common;
using BillaresPos.Infrastructure.Identity;
using BillaresPos.Infrastructure.Persistence;
using BillaresPos.Infrastructure.Reporting;
using BillaresPos.Infrastructure.Notifications;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BillaresPos.Infrastructure;

/// <summary>
/// Registro de los servicios de la capa de infraestructura en el contenedor de dependencias.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registra AppDbContext sobre PostgreSQL (Npgsql) usando la cadena de conexión "DefaultConnection".
    /// </summary>
    public static IServiceCollection AddPostgresPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("DefaultConnection")));
        return services;
    }

    /// <summary>
    /// Registra reloj, generador de PDF, servicios de notificación (reales o falsos según configuración)
    /// e ASP.NET Identity con la política de contraseñas y bloqueo de cuentas.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IPdfService, QuestPdfService>();
        // Push: Firebase real si Firebase:Enabled=true; si no, una implementación falsa que solo escribe en el log.
        if (bool.Parse(configuration["Firebase:Enabled"] ?? "false"))
            services.AddSingleton<IPushNotificationService, FirebasePushNotificationService>();
        else
            services.AddSingleton<IPushNotificationService, FakePushNotificationService>();
        // Correo: con Email:Enabled=true usa Brevo (Email:Provider=Brevo) o SMTP; si está apagado, el servicio deshabilitado.
        if (bool.Parse(configuration["Email:Enabled"] ?? "false"))
        {
            if (string.Equals(configuration["Email:Provider"], "Brevo", StringComparison.OrdinalIgnoreCase))
                services.AddSingleton<IEmailService>(serviceProvider => new BrevoEmailService(
                    new HttpClient(),
                    configuration,
                    serviceProvider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<BrevoEmailService>>()));
            else
                services.AddSingleton<IEmailService, SmtpEmailService>();
        }
        else
            services.AddSingleton<IEmailService, DisabledEmailService>();
        // WhatsApp: Meta Cloud API si WhatsApp:Enabled=true; si no, implementación falsa que solo escribe en el log.
        if (bool.Parse(configuration["WhatsApp:Enabled"] ?? "false"))
            services.AddSingleton<IWhatsAppService>(serviceProvider => new MetaWhatsAppService(
                new HttpClient(),
                configuration,
                serviceProvider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<MetaWhatsAppService>>()));
        else
            services.AddSingleton<IWhatsAppService, FakeWhatsAppService>();
        // Identity: contraseña de 10+ caracteres con mayúscula, minúscula, dígito y símbolo; el correo no es único
        // globalmente (lo es por negocio vía índice); bloqueo de 10 minutos tras 5 intentos fallidos.
        services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.Password.RequiredLength = 10;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.User.RequireUniqueEmail = false;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>();

        return services;
    }
}


