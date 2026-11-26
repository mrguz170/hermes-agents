using CoreBridge.Application.Booking;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CoreBridge.Infrastructure.Booking;

public sealed class QuotePdfOptions
{
    public string LogoPath { get; set; } = string.Empty;
}

public sealed class QuestPdfQuoteRenderer(QuotePdfOptions options) : IQuotePdfRenderer
{
    private const string AccentColor = "#CF1F07";
    private const string DarkColor = "#1A1A1A";
    private const string MutedColor = "#6B7280";

    static QuestPdfQuoteRenderer()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] Render(QuotePdfModel model)
    {
        string Money(decimal amount) => $"$ {amount:N2} {model.Currency}";

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.Letter);
                page.Margin(1.6f, Unit.Centimetre);
                page.DefaultTextStyle(x => x.FontSize(10.5f).FontColor(DarkColor));

                var logoBytes = !string.IsNullOrWhiteSpace(options.LogoPath) && File.Exists(options.LogoPath)
                    ? File.ReadAllBytes(options.LogoPath)
                    : null;

                page.Header().Column(header =>
                {
                    header.Item().Row(row =>
                    {
                        row.RelativeItem().Column(col =>
                        {
                            if (logoBytes is not null)
                                col.Item().Height(2.2f, Unit.Centimetre).Image(logoBytes).FitHeight();
                            col.Item().PaddingTop(logoBytes is not null ? 4 : 0).Text(model.TenantName).FontSize(20).Bold().FontColor(AccentColor);
                            col.Item().Text("Cotización de presentación").FontSize(11).FontColor(MutedColor);
                        });
                        row.ConstantItem(200).Column(col =>
                        {
                            col.Item().AlignRight().Text("COTIZACIÓN").FontSize(16).Bold();
                            col.Item().AlignRight().Text($"Folio: {model.Folio}").FontSize(10);
                            col.Item().AlignRight().Text($"Emitida: {model.IssuedAt}").FontSize(9).FontColor(MutedColor);
                        });
                    });
                    header.Item().PaddingVertical(6).LineHorizontal(1).LineColor(AccentColor);
                });

                page.Content().Column(content =>
                {
                    content.Spacing(12);

                    content.Item().Row(row =>
                    {
                        row.RelativeItem().Border(0.75f).BorderColor("#E5E7EB").Padding(10).Column(col =>
                        {
                            col.Item().Text("Cliente").FontSize(9).Bold().FontColor(MutedColor);
                            col.Item().Text(model.ClientName).FontSize(12).Bold();
                        });
                        row.ConstantItem(12).Text("");
                        row.RelativeItem().Border(0.75f).BorderColor("#E5E7EB").Padding(10).Column(col =>
                        {
                            col.Item().Text("Vigencia de la cotización").FontSize(9).Bold().FontColor(MutedColor);
                            col.Item().Text(model.ValidUntil).FontSize(12).Bold();
                        });
                    });

                    content.Item().Border(0.75f).BorderColor("#E5E7EB").Padding(10).Column(col =>
                    {
                        col.Item().Text("Datos del evento").FontSize(9).Bold().FontColor(MutedColor);
                        col.Item().PaddingTop(4).Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.ConstantColumn(110);
                                columns.RelativeColumn();
                            });
                            void Row(string label, string value)
                            {
                                table.Cell().PaddingVertical(2).Text(label).FontColor(MutedColor);
                                table.Cell().PaddingVertical(2).Text(value);
                            }
                            Row("Tipo de evento", model.EventTypeName);
                            Row("Fecha", model.EventDate);
                            Row("Horario", $"{model.StartTime} a {model.EndTime} h");
                            Row("Sede", model.VenueName);
                            Row("Dirección", model.VenueAddress);
                            Row("Ciudad", model.City);
                        });
                    });

                    content.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn();
                            columns.ConstantColumn(130);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Background(AccentColor).Padding(6).Text("Concepto").FontColor(Colors.White).Bold();
                            header.Cell().Background(AccentColor).Padding(6).AlignRight().Text("Importe").FontColor(Colors.White).Bold();
                        });

                        table.Cell().BorderBottom(0.5f).BorderColor("#E5E7EB").Padding(6).Text($"Tarifa base — {model.EventTypeName}");
                        table.Cell().BorderBottom(0.5f).BorderColor("#E5E7EB").Padding(6).AlignRight().Text(Money(model.BasePriceMxn));

                        table.Cell().BorderBottom(0.5f).BorderColor("#E5E7EB").Padding(6).Text($"Logística y traslado — {model.ZoneName}");
                        table.Cell().BorderBottom(0.5f).BorderColor("#E5E7EB").Padding(6).AlignRight().Text(Money(model.SurchargeAmountMxn));

                        table.Cell().Background("#FDF2F5").Padding(6).Text("TOTAL ESTIMADO").Bold();
                        table.Cell().Background("#FDF2F5").Padding(6).AlignRight().Text(Money(model.TotalMxn)).Bold().FontSize(13);
                    });

                    content.Item().Background("#F9FAFB").Padding(10).Column(col =>
                    {
                        col.Item().Text("Condiciones").FontSize(9).Bold().FontColor(MutedColor);
                        col.Item().PaddingTop(3).Text("• Cotización estimada sujeta a confirmación final de la agrupación.").FontSize(9);
                        col.Item().Text("• Los precios están expresados en pesos mexicanos (MXN).").FontSize(9);
                        col.Item().Text("• La fecha queda apartada oficialmente una vez confirmada por la agrupación y registrada en su calendario.").FontSize(9);
                        col.Item().Text("• Anticipo, formas de pago y condiciones específicas se acuerdan directamente con la comitiva.").FontSize(9);
                    });
                });

                page.Footer().Column(footer =>
                {
                    footer.Item().LineHorizontal(0.75f).LineColor("#E5E7EB");
                    footer.Item().PaddingTop(4).Row(row =>
                    {
                        row.RelativeItem().Text($"{model.TenantName} — contrataciones").FontSize(8.5f).FontColor(MutedColor);
                        row.RelativeItem().AlignRight().Text($"Folio {model.Folio}").FontSize(8.5f).FontColor(MutedColor);
                    });
                });
            });
        }).GeneratePdf();
    }
}
