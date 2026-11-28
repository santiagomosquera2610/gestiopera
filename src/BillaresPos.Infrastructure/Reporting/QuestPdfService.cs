using BillaresPos.Application.Common;
using BillaresPos.Application.Common.Abstractions;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace BillaresPos.Infrastructure.Reporting;

/// <summary>
/// Implementación de IPdfService con la librería QuestPDF (licencia Community).
/// </summary>
public sealed class QuestPdfService : IPdfService
{
    /// <summary>
    /// Configura la licencia Community de QuestPDF, requerida antes de generar documentos.
    /// </summary>
    public QuestPdfService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    /// <summary>
    /// Genera el comprobante de venta en A5 con el estilo de los informes: franja azul marino con el negocio y el
    /// número de venta, recuadro con los datos (fecha, cajero, cliente, mesa y horas de la sesión), tabla de productos
    /// con filas alternas, totales con banda de color, medios de pago y nota de documento interno (no es factura DIAN).
    /// En la línea de tiempo de billar se muestran los minutos jugados en vez de un precio por minuto.
    /// </summary>
    public byte[] CreateSalesReceipt(SalesReceiptPdfModel model)
    {
        var document = Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A5);
            page.MarginVertical(22);
            page.MarginHorizontal(24);
            page.DefaultTextStyle(x => x.FontSize(8.5f).FontColor(Navy));
            page.Content().Column(column =>
            {
                column.Spacing(10);

                // Franja de encabezado: negocio a la izquierda, número de venta a la derecha.
                column.Item().Column(header =>
                {
                    header.Item().Background(Navy).PaddingVertical(12).PaddingHorizontal(14).Row(row =>
                    {
                        row.RelativeItem().Column(left =>
                        {
                            left.Item().Text(model.BusinessName).FontSize(15).Bold().FontColor("#FFFFFF");
                            left.Item().Text("Comprobante de venta").FontSize(9).FontColor("#BFE8F0");
                        });
                        row.ConstantItem(96).Background("#FFFFFF").PaddingVertical(6).PaddingHorizontal(8).Column(box =>
                        {
                            box.Item().AlignCenter().Text("VENTA").FontSize(6.5f).Bold().FontColor(Teal).LetterSpacing(0.08f);
                            box.Item().AlignCenter().Text($"#{model.SaleNumber}").FontSize(14).Bold();
                        });
                    });
                    header.Item().Height(3).Background(Teal);
                });

                // Datos de la venta en dos columnas sobre fondo suave.
                var details = new List<(string Label, string Value)> { ("Fecha", $"{model.CreatedAt:dd/MM/yyyy HH:mm}"), ("Atendido por", model.CashierName) };
                if (!string.IsNullOrWhiteSpace(model.CustomerName)) details.Add(("A nombre de", model.CustomerName));
                if (!string.IsNullOrWhiteSpace(model.TableName)) details.Add(("Mesa", model.TableName));
                if (model.BilliardStartedAt is not null) details.Add(("Inicio", $"{model.BilliardStartedAt:dd/MM/yyyy HH:mm}"));
                if (model.BilliardEndedAt is not null) details.Add(("Final", $"{model.BilliardEndedAt:dd/MM/yyyy HH:mm}"));
                column.Item().Background(Zebra).BorderLeft(3).BorderColor(Teal).Padding(10).Table(table =>
                {
                    table.ColumnsDefinition(columns => { columns.RelativeColumn(); columns.RelativeColumn(); });
                    foreach (var (label, value) in details)
                        table.Cell().PaddingVertical(3).Column(cell =>
                        {
                            cell.Item().Text(label.ToUpperInvariant()).FontSize(6.5f).Bold().FontColor(Muted).LetterSpacing(0.05f);
                            cell.Item().Text(value).Bold();
                        });
                });

                // Productos y tiempo de mesa.
                column.Item().Table(table =>
                {
                    table.ColumnsDefinition(columns => { columns.RelativeColumn(3); columns.RelativeColumn(1); columns.RelativeColumn(1.4f); columns.RelativeColumn(1.5f); });
                    table.Header(header =>
                    {
                        header.Cell().Background(Navy).PaddingVertical(5).PaddingHorizontal(6).Text("Descripción").FontColor("#FFFFFF").Bold();
                        foreach (var title in new[] { "Cant.", "Precio", "Total" })
                            header.Cell().Background(Navy).PaddingVertical(5).PaddingHorizontal(6).AlignRight().Text(title).FontColor("#FFFFFF").Bold();
                    });
                    for (var i = 0; i < model.Items.Count; i++)
                    {
                        var item = model.Items[i];
                        var background = i % 2 == 0 ? "#FFFFFF" : Zebra;
                        table.Cell().Background(background).PaddingVertical(5).PaddingHorizontal(6).Text(item.Description);
                        table.Cell().Background(background).PaddingVertical(5).PaddingHorizontal(6).AlignRight().Text(item.IsBilliardTime ? $"{ColombianFormat.Number(item.Quantity)} min" : ColombianFormat.Number(item.Quantity, "0.###"));
                        table.Cell().Background(background).PaddingVertical(5).PaddingHorizontal(6).AlignRight().Text(item.IsBilliardTime ? "—" : Money(item.UnitPrice, model.Currency)).FontColor(Muted);
                        table.Cell().Background(background).PaddingVertical(5).PaddingHorizontal(6).AlignRight().Text(Money(item.Subtotal, model.Currency)).Bold();
                    }
                });

                // Totales: subtotal y descuento, y el total en una banda azul marino.
                column.Item().AlignRight().Width(210).Column(totals =>
                {
                    totals.Item().PaddingVertical(3).PaddingHorizontal(8).Row(row => { row.RelativeItem().Text("Subtotal").FontColor(Muted); row.AutoItem().Text(Money(model.Subtotal, model.Currency)); });
                    if (model.Discount > 0)
                        totals.Item().PaddingVertical(3).PaddingHorizontal(8).Row(row => { row.RelativeItem().Text("Descuento").FontColor(Muted); row.AutoItem().Text($"− {Money(model.Discount, model.Currency)}").FontColor(Bad); });
                    totals.Item().PaddingTop(3).Background(Navy).PaddingVertical(7).PaddingHorizontal(8).Row(row =>
                    {
                        row.RelativeItem().Text("TOTAL").FontSize(10).Bold().FontColor("#FFFFFF");
                        row.AutoItem().Text(Money(model.Total, model.Currency)).FontSize(12).Bold().FontColor("#FFFFFF");
                    });
                });

                // Medios de pago.
                column.Item().Column(block =>
                {
                    block.Spacing(4);
                    SectionTitle(block, "Medios de pago");
                    foreach (var payment in model.Payments)
                        block.Item().Background(TealSoft).PaddingVertical(5).PaddingHorizontal(8).Row(row =>
                        {
                            row.RelativeItem().Text(payment.Method).Bold().FontColor(Teal);
                            row.AutoItem().Text(Money(payment.Amount, model.Currency)).Bold();
                        });
                });

                column.Item().PaddingTop(6).LineHorizontal(0.75f).LineColor(Line);
                column.Item().AlignCenter().Text("¡Gracias por su visita!").FontSize(9).Bold().FontColor(Teal);
                column.Item().AlignCenter().Text("Documento interno. No es factura electrónica DIAN.").FontSize(7).Italic().FontColor(Muted);
            });
        }));

        return document.GeneratePdf();
    }

    // Paleta del informe (colores de la app): azul marino para encabezados, azul petróleo para acentos,
    // fondos suaves para tarjetas y filas alternas, verde/rojo para variaciones.
    private const string Navy = "#102A43";
    private const string Teal = "#16728E";
    private const string TealSoft = "#E7F3F6";
    private const string Zebra = "#F5F8FA";
    private const string Line = "#DCE4EA";
    private const string Muted = "#62758A";
    private const string Good = "#16805C";
    private const string Bad = "#B94242";

    /// <summary>
    /// Genera el informe de operación en A4 con estilo de extracto bancario: franja de encabezado azul marino con el
    /// negocio y un recuadro con el período, tarjetas de resumen con su variación, tabla comparativa contra el
    /// período anterior con filas alternas y, si vienen, las secciones de detalle. Pie con número de página.
    /// </summary>
    public byte[] CreateMonthlyReport(MonthlyReportPdfModel model)
    {
        var generated = model.GeneratedAt ?? DateTimeOffset.Now;
        var document = Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.MarginVertical(28);
            page.MarginHorizontal(32);
            page.DefaultTextStyle(x => x.FontSize(9).FontColor(Navy));

            // Encabezado grande solo en la primera página, como en los extractos; las demás llevan el pie con nombre y página.
            page.Header().ShowOnce().Column(header =>
            {
                header.Item().Background(Navy).Padding(16).Row(row =>
                {
                    row.RelativeItem().Column(left =>
                    {
                        left.Item().Text(model.BusinessName).FontSize(20).Bold().FontColor(Colors.White);
                        left.Item().PaddingTop(2).Text("Informe de operación").FontSize(11).FontColor("#BFE8F0");
                    });
                    row.ConstantItem(190).Background(Colors.White).Padding(10).Column(box =>
                    {
                        box.Item().Text("PERÍODO").FontSize(7).Bold().FontColor(Teal).LetterSpacing(0.08f);
                        box.Item().Text($"{model.From:dd/MM/yyyy} – {model.To:dd/MM/yyyy}").FontSize(11).Bold();
                        if (model.PreviousFrom is not null && model.PreviousTo is not null)
                            box.Item().PaddingTop(3).Text($"Compara con {model.PreviousFrom:dd/MM/yyyy} – {model.PreviousTo:dd/MM/yyyy}").FontSize(7).FontColor(Muted);
                        box.Item().Text($"Generado {generated:dd/MM/yyyy HH:mm}").FontSize(7).FontColor(Muted);
                    });
                });
                header.Item().Height(3).Background(Teal);
            });

            page.Content().PaddingTop(14).Column(column =>
            {
                column.Spacing(16);
                AddSummaryCards(column, model);
                AddComparison(column, model);
                foreach (var section in model.Sections ?? [])
                    AddSection(column, section);
            });

            page.Footer().Column(footer =>
            {
                footer.Item().PaddingBottom(5).LineHorizontal(0.75f).LineColor(Line);
                footer.Item().Row(row =>
                {
                    row.RelativeItem().Text($"{model.BusinessName} · Documento interno de gestión").FontSize(7.5f).FontColor(Muted);
                    row.RelativeItem().AlignRight().Text(text =>
                    {
                        text.DefaultTextStyle(x => x.FontSize(7.5f).FontColor(Muted));
                        text.Span("Página ");
                        text.CurrentPageNumber().Bold().FontColor(Navy);
                        text.Span(" de ");
                        text.TotalPages().Bold().FontColor(Navy);
                    });
                });
            });
        }));

        return document.GeneratePdf();
    }

    /// <summary>Variación porcentual frente al período anterior, o null si el anterior fue cero.</summary>
    private static decimal? Change(decimal current, decimal previous) => previous == 0 ? null : (current - previous) / Math.Abs(previous) * 100;

    /// <summary>Texto de variación ("+12,4%" / "-3,0%" / "—").</summary>
    private static string ChangeText(decimal? change) => change is null ? "—" : $"{(change >= 0 ? "+" : "")}{ColombianFormat.Number(change.Value, "0.0")}%";

    /// <summary>Color de la variación: verde si mejora, rojo si empeora (invertido cuando bajar es bueno, como en costos).</summary>
    private static string ChangeColor(decimal? change, bool lowerIsBetter = false) => change is null ? Muted : (lowerIsBetter ? change <= 0 : change >= 0) ? Good : Bad;

    /// <summary>
    /// Cuatro tarjetas de resumen en fila (ventas brutas, utilidad bruta, resultado operativo y ticket promedio),
    /// con borde de acento, valor grande y su variación frente al período anterior.
    /// </summary>
    private static void AddSummaryCards(ColumnDescriptor column, MonthlyReportPdfModel model)
    {
        var c = model.Current; var p = model.Previous;
        decimal Ticket(ReportPdfMetrics m) => m.CompletedSales == 0 ? 0 : m.GrossSales / m.CompletedSales;
        var cards = new (string Label, decimal Current, decimal Previous, string Accent)[]
        {
            ("Ventas brutas", c.GrossSales, p.GrossSales, Teal),
            ("Utilidad bruta", c.GrossProfit, p.GrossProfit, Good),
            ("Resultado operativo", c.OperatingResult, p.OperatingResult, Navy),
            ("Ticket promedio", Ticket(c), Ticket(p), "#D28B31"),
        };
        column.Item().Row(row =>
        {
            row.Spacing(8);
            foreach (var card in cards)
            {
                var change = Change(card.Current, card.Previous);
                row.RelativeItem().BorderLeft(3).BorderColor(card.Accent).Background(Zebra).PaddingVertical(9).PaddingHorizontal(10).Column(box =>
                {
                    box.Item().Text(card.Label.ToUpperInvariant()).FontSize(6.5f).Bold().FontColor(Muted).LetterSpacing(0.06f);
                    box.Item().PaddingTop(3).Text(Money(card.Current, model.Currency)).FontSize(12.5f).Bold();
                    box.Item().PaddingTop(2).Text($"{ChangeText(change)} vs. anterior").FontSize(7).FontColor(ChangeColor(change));
                });
            }
        });
    }

    /// <summary>Título de sección con barra de acento a la izquierda, al estilo de los extractos bancarios.</summary>
    private static void SectionTitle(ColumnDescriptor block, string title) =>
        block.Item().BorderLeft(3).BorderColor(Teal).PaddingLeft(8).Text(title.ToUpperInvariant()).FontSize(9.5f).Bold().FontColor(Navy).LetterSpacing(0.04f);

    /// <summary>
    /// Tabla comparativa de todos los indicadores: encabezado azul marino, filas alternas y variación coloreada
    /// (verde si mejora, rojo si empeora; en costos, gastos y anulaciones bajar es bueno).
    /// </summary>
    private static void AddComparison(ColumnDescriptor column, MonthlyReportPdfModel model)
    {
        var c = model.Current; var p = model.Previous; var cur = model.Currency;
        var rows = new (string Label, decimal Current, decimal Previous, bool IsMoney, bool LowerIsBetter)[]
        {
            ("Ventas brutas", c.GrossSales, p.GrossSales, true, false),
            ("Ventas de productos", c.ProductRevenue, p.ProductRevenue, true, false),
            ("Ventas de billar", c.BilliardRevenue, p.BilliardRevenue, true, false),
            ("Costo de ventas", c.CostOfGoodsSold, p.CostOfGoodsSold, true, true),
            ("Utilidad bruta", c.GrossProfit, p.GrossProfit, true, false),
            ("Gastos", c.Expenses, p.Expenses, true, true),
            ("Resultado operativo", c.OperatingResult, p.OperatingResult, true, false),
            ("Efectivo", c.CashPayments, p.CashPayments, true, false),
            ("Pagos electrónicos", c.ElectronicPayments, p.ElectronicPayments, true, false),
            ("Horas de billar", c.BilliardHours, p.BilliardHours, false, false),
            ("Ventas completadas", c.CompletedSales, p.CompletedSales, false, false),
            ("Ventas anuladas", c.CancelledSales, p.CancelledSales, false, true),
        };
        column.Item().Column(block =>
        {
            block.Spacing(6);
            SectionTitle(block, "Resumen comparativo");
            block.Item().Table(table =>
            {
                table.ColumnsDefinition(columns => { columns.RelativeColumn(2.3f); columns.RelativeColumn(1.4f); columns.RelativeColumn(1.4f); columns.RelativeColumn(1); });
                table.Header(header =>
                {
                    header.Cell().Background(Navy).PaddingVertical(6).PaddingHorizontal(8).Text("Indicador").FontColor(Colors.White).Bold();
                    foreach (var title in new[] { "Período actual", "Período anterior", "Variación" })
                        header.Cell().Background(Navy).PaddingVertical(6).PaddingHorizontal(8).AlignRight().Text(title).FontColor(Colors.White).Bold();
                });
                for (var i = 0; i < rows.Length; i++)
                {
                    var row = rows[i];
                    var change = Change(row.Current, row.Previous);
                    var background = i % 2 == 0 ? "#FFFFFF" : Zebra;
                    string Format(decimal value) => row.IsMoney ? Money(value, cur) : ColombianFormat.Number(value, "#,0.##");
                    table.Cell().Background(background).PaddingVertical(5).PaddingHorizontal(8).Text(row.Label);
                    table.Cell().Background(background).PaddingVertical(5).PaddingHorizontal(8).AlignRight().Text(Format(row.Current)).Bold();
                    table.Cell().Background(background).PaddingVertical(5).PaddingHorizontal(8).AlignRight().Text(Format(row.Previous)).FontColor(Muted);
                    table.Cell().Background(background).PaddingVertical(5).PaddingHorizontal(8).AlignRight().Text(ChangeText(change)).Bold().FontColor(ChangeColor(change, row.LowerIsBetter));
                }
            });
        });
    }

    /// <summary>
    /// Sección de detalle con estilo de extracto: título con acento, encabezado azul petróleo suave y filas alternas
    /// (etiqueta, detalle en gris y valor en negrita alineado a la derecha). No se parte entre dos páginas.
    /// </summary>
    private static void AddSection(ColumnDescriptor column, ReportPdfSection section)
    {
        column.Item().ShowEntire().Column(block =>
        {
            block.Spacing(6);
            SectionTitle(block, section.Title);
            if (section.Rows.Count == 0)
            {
                block.Item().Background(Zebra).Padding(8).Text("Sin datos en el período.").Italic().FontColor(Muted);
                return;
            }
            block.Item().Table(table =>
            {
                table.ColumnsDefinition(columns => { columns.RelativeColumn(2.4f); columns.RelativeColumn(2); columns.RelativeColumn(1.3f); });
                table.Header(header =>
                {
                    foreach (var (title, right) in new[] { ("Concepto", false), ("Detalle", false), ("Valor", true) })
                    {
                        var cell = header.Cell().Background(TealSoft).BorderBottom(1).BorderColor(Teal).PaddingVertical(5).PaddingHorizontal(8);
                        (right ? cell.AlignRight() : cell).Text(title).FontSize(8).Bold().FontColor(Teal);
                    }
                });
                for (var i = 0; i < section.Rows.Count; i++)
                {
                    var row = section.Rows[i];
                    var background = i % 2 == 0 ? "#FFFFFF" : Zebra;
                    table.Cell().Background(background).PaddingVertical(5).PaddingHorizontal(8).Text(row.Label);
                    table.Cell().Background(background).PaddingVertical(5).PaddingHorizontal(8).Text(row.Detail ?? "").FontColor(Muted);
                    table.Cell().Background(background).PaddingVertical(5).PaddingHorizontal(8).AlignRight().Text(row.Value).Bold();
                }
            });
        });
    }

    /// <summary>
    /// Formatea un valor como moneda sin decimales con el código delante, por ejemplo "COP 25.000".
    /// </summary>
    private static string Money(decimal value, string currency) => $"{currency} {ColombianFormat.Number(value)}";
}
