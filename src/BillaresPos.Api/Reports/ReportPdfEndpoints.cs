using BillaresPos.Application.Common;
using BillaresPos.Application.Common.Abstractions;
using BillaresPos.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace BillaresPos.Api.Reports;

/// <summary>
/// Endpoint HTTP para descargar en PDF el reporte de un rango de fechas.
/// </summary>
public static class ReportPdfEndpoints
{
    /// <summary>
    /// Registra GET /api/reports/pdf con la política "AdministratorOrOwner"; responde application/pdf.
    /// </summary>
    public static void MapReportPdfEndpoints(this WebApplication app)
    {
        app.MapGet("/api/reports/pdf", GetPdfAsync)
            .RequireAuthorization("AdministratorOrOwner")
            .WithTags("Reports")
            .Produces(200, contentType: "application/pdf");
    }

    /// <summary>
    /// Genera al vuelo el PDF del reporte (rango actual vs. periodo anterior) y lo devuelve como archivo.
    /// </summary>
    /// <remarks>
    /// GET /api/reports/pdf?from=&amp;to=. Política "AdministratorOrOwner". Reutiliza <see cref="ReportEndpoints.GetAsync"/>
    /// con las mismas validaciones; si ese resultado no es un reporte (p. ej. 401) lo devuelve tal cual.
    /// No guarda el documento. Nombre de archivo: reporte-yyyyMMdd-yyyyMMdd.pdf.
    /// </remarks>
    private static async Task<IResult> GetPdfAsync(
        DateOnly? from,
        DateOnly? to,
        AppDbContext db,
        BillaresPos.Application.Common.Abstractions.ICurrentTenant currentTenant,
        BillaresPos.Application.Common.Abstractions.IClock clock,
        IPdfService pdfService,
        CancellationToken ct)
    {
        var result = await ReportEndpoints.GetAsync(from, to, db, currentTenant, clock, ct);
        if (result is not IValueHttpResult valueResult || valueResult.Value is not ReportResponse report)
            return result;

        var tenant = await db.Tenants.AsNoTracking().SingleAsync(x => x.Id == currentTenant.TenantId!.Value, ct);
        var model = new MonthlyReportPdfModel(
            tenant.Name,
            tenant.Currency,
            report.From,
            report.To,
            ToPdfMetrics(report.Current),
            ToPdfMetrics(report.Previous),
            report.PreviousFrom,
            report.PreviousTo,
            BuildSections(report, tenant.Currency),
            LocalNow(tenant.TimeZoneId, clock.UtcNow));
        var bytes = pdfService.CreateMonthlyReport(model);
        return Results.File(bytes, "application/pdf", $"reporte-{report.From:yyyyMMdd}-{report.To:yyyyMMdd}.pdf");
    }

    /// <summary>
    /// Arma las secciones de detalle del informe PDF a partir de las métricas del período actual:
    /// indicadores clave, ventas agrupadas por día/semana/mes (según el largo del período), productos más vendidos,
    /// medios de pago, ventas por empleado y uso de mesas de billar. Todos los valores salen ya formateados.
    /// </summary>
    private static IReadOnlyList<ReportPdfSection> BuildSections(ReportResponse report, string currency)
    {
        var m = report.Current;
        string Money(decimal value) => $"{currency} {ColombianFormat.Number(value)}";
        string Count(int value, string one, string many) => $"{value} {(value == 1 ? one : many)}";
        string Hours(decimal hours) { var minutes = (int)Math.Round(hours * 60); return minutes < 60 ? $"{minutes} min" : $"{minutes / 60} h {minutes % 60:00} min"; }
        // Nombres en español escritos a mano: la imagen de Docker corre sin datos de cultura (modo invariante).
        string[] dayNames = ["domingo", "lunes", "martes", "miércoles", "jueves", "viernes", "sábado"];
        string[] monthNames = ["enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre"];
        string Day(DateOnly d) => $"{dayNames[(int)d.DayOfWeek]} {d.Day} de {monthNames[d.Month - 1]}";
        string ShortDay(DateOnly d) => $"{dayNames[(int)d.DayOfWeek][..3]} {d.Day} {monthNames[d.Month - 1][..3]}";
        var products = m.SalesByProduct.Where(x => x.ProductId is not null).ToList();

        var bestDay = m.SalesByDay.OrderByDescending(x => x.Amount).FirstOrDefault();
        var peakHour = m.SalesByHour.OrderByDescending(x => x.Amount).FirstOrDefault();
        var topProduct = products.OrderByDescending(x => x.Revenue).FirstOrDefault();
        var topTable = m.BilliardByTable.OrderByDescending(x => x.Hours).FirstOrDefault();
        var highlights = new List<ReportPdfRow>
        {
            new("Mejor día en ventas", bestDay is null ? "—" : Money(bestDay.Amount), (bestDay is null ? null : Day(bestDay.Date))),
            new("Hora pico", peakHour is null ? "—" : Money(peakHour.Amount), peakHour is null ? null : $"{peakHour.Hour:00}:00 – {(peakHour.Hour + 1) % 24:00}:00 · {Count(peakHour.SalesCount, "venta", "ventas")}"),
            new("Producto estrella", topProduct is null ? "—" : Money(topProduct.Revenue), topProduct?.ProductName),
            new("Mesa más usada", topTable is null ? "—" : Hours(topTable.Hours), topTable is null ? null : $"{topTable.TableName} · {Count(topTable.Sessions, "sesión", "sesiones")}"),
            new("Ticket promedio", m.CompletedSales == 0 ? "—" : Money(m.GrossSales / m.CompletedSales), Count(m.CompletedSales, "venta completada", "ventas completadas")),
            new("Margen bruto", m.GrossSales == 0 ? "—" : $"{ColombianFormat.Number(m.GrossProfit / m.GrossSales * 100, "0.0")}%", $"Utilidad {Money(m.GrossProfit)}")
        };

        // Agrupación de ventas según el largo del período: por día (≤ 31 días), por semana (≤ ~6 meses) o por mes.
        var days = report.To.DayNumber - report.From.DayNumber + 1;
        List<ReportPdfRow> timeline;
        string timelineTitle;
        if (days <= 31)
        {
            timelineTitle = "Ventas por día";
            timeline = m.SalesByDay.Select(x => new ReportPdfRow(ShortDay(x.Date), Money(x.Amount))).ToList();
        }
        else if (days <= 186)
        {
            timelineTitle = "Ventas por semana";
            timeline = m.SalesByDay
                .GroupBy(x => x.Date.AddDays(-(((int)x.Date.DayOfWeek + 6) % 7)))
                .OrderBy(x => x.Key)
                .Select(x => new ReportPdfRow($"Semana del {x.Key.Day} {monthNames[x.Key.Month - 1][..3]}", Money(x.Sum(d => d.Amount)), Count(x.Count(), "día con ventas", "días con ventas")))
                .ToList();
        }
        else
        {
            timelineTitle = "Ventas por mes";
            timeline = m.SalesByDay
                .GroupBy(x => new DateOnly(x.Date.Year, x.Date.Month, 1))
                .OrderBy(x => x.Key)
                .Select(x => new ReportPdfRow($"{monthNames[x.Key.Month - 1]} {x.Key.Year}", Money(x.Sum(d => d.Amount)), Count(x.Count(), "día con ventas", "días con ventas")))
                .ToList();
        }

        return
        [
            new("Indicadores clave", highlights),
            new(timelineTitle, timeline),
            new("Productos más vendidos", products.Take(15).Select(x => new ReportPdfRow(x.ProductName, Money(x.Revenue), $"{ColombianFormat.Number(x.Quantity)} {(x.Quantity == 1 ? "unidad" : "unidades")} · utilidad {Money(x.GrossProfit)}")).ToList()),
            new("Medios de pago", m.PaymentBreakdown.Select(x => new ReportPdfRow(PaymentName(x.Method), Money(x.Amount))).ToList()),
            new("Ventas por empleado", m.SalesByEmployee.Select(x => new ReportPdfRow(x.EmployeeName, Money(x.Amount), Count(x.SalesCount, "venta", "ventas"))).ToList()),
            new("Uso de mesas de billar", m.BilliardByTable.Select(x => new ReportPdfRow(x.TableName, Hours(x.Hours), Count(x.Sessions, "sesión", "sesiones"))).ToList())
        ];
    }

    /// <summary>Hora actual en la zona horaria del negocio (para el "Generado el" del informe).</summary>
    private static DateTimeOffset LocalNow(string timeZoneId, DateTimeOffset utcNow)
    {
        try { return TimeZoneInfo.ConvertTime(utcNow, TimeZoneInfo.FindSystemTimeZoneById(timeZoneId)); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.ConvertTime(utcNow, TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time")); }
    }

    /// <summary>Nombre en español del medio de pago.</summary>
    private static string PaymentName(Domain.Sales.PaymentMethod method) => method switch
    {
        Domain.Sales.PaymentMethod.Cash => "Efectivo",
        Domain.Sales.PaymentMethod.Nequi => "Nequi",
        Domain.Sales.PaymentMethod.Daviplata => "Daviplata",
        Domain.Sales.PaymentMethod.Card => "Tarjeta",
        Domain.Sales.PaymentMethod.BankTransfer => "Transferencia",
        _ => "Otro"
    };

    /// <summary>
    /// Copia las métricas del reporte al modelo que consume el generador de PDF (sin los desgloses).
    /// </summary>
    private static ReportPdfMetrics ToPdfMetrics(ReportMetrics metrics) => new(
        metrics.GrossSales,
        metrics.ProductRevenue,
        metrics.BilliardRevenue,
        metrics.CostOfGoodsSold,
        metrics.GrossProfit,
        metrics.Expenses,
        metrics.OperatingResult,
        metrics.CashPayments,
        metrics.ElectronicPayments,
        metrics.BilliardHours,
        metrics.CompletedSales,
        metrics.CancelledSales);
}
