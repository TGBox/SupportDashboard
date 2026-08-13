using System;
using System.Collections.Generic;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace SupportDashboard
{
    public class DashboardReportData
    {
        public string OsInfo { get; set; } = "";
        public string Hostname { get; set; } = "";
        public string StorageInfo { get; set; } = "";
        public string UserInfo { get; set; } = "";
        public string AdminInfo { get; set; } = "";
        public string UptimeInfo { get; set; } = "";
        public string WindowsUpdateInfo { get; set; } = "";
        public string LocalIp { get; set; } = "";
        public string WanIp { get; set; } = "";
        public string PingInfo { get; set; } = "";
        public string AntivirusSummary { get; set; } = "";
        public string FirewallSummary { get; set; } = "";
        public string HelloCloudStatus { get; set; } = "";

        public List<AvInfo> AvProducts { get; set; } = new();
        public List<FirewallRuleInfo> BlockedRules { get; set; } = new();
        public List<PortStatusInfo> SupportPorts { get; set; } = new();
        public List<DeviceInfo> Devices { get; set; } = new();
    }

    public class DeviceInfo
    {
        public string Name { get; set; } = "";
        public string Type { get; set; } = "";
        public string DriverVersion { get; set; } = "";
        public string DriverDate { get; set; } = "";
    }

    public static class PdfExporter
    {
        static PdfExporter()
        {
            QuestPDF.Settings.License = LicenseType.Community;
        }

        public static void GeneratePdf(string filePath, DashboardReportData data)
        {
            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(1.5f, Unit.Centimetre);
                    page.PageColor(Colors.White);
                    page.DefaultTextStyle(x => x.FontSize(10).FontFamily("Arial"));

                    // Header
                    page.Header().Column(col =>
                    {
                        col.Item().Row(row =>
                        {
                            row.RelativeItem().Column(titleCol =>
                            {
                                titleCol.Item().Text("Support System-Report")
                                    .FontSize(20)
                                    .Bold()
                                    .FontColor("#1565C0");
                                titleCol.Item().Text($"Erstellt am: {DateTime.Now:dd.MM.yyyy HH:mm:ss}")
                                    .FontSize(9)
                                    .FontColor(Colors.Grey.Medium);
                            });

                            row.ConstantItem(180).AlignRight().Column(metaCol =>
                            {
                                metaCol.Item().Text($"Host: {data.Hostname}").Bold();
                                metaCol.Item().Text($"User: {data.UserInfo}");
                            });
                        });

                        col.Item().PaddingTop(8).LineHorizontal(1.5f).LineColor("#1565C0");
                    });

                    // Content
                    page.Content().PaddingVertical(10).Column(col =>
                    {
                        col.Spacing(12);

                        // Section 1: Overview Cards
                        col.Item().Row(row =>
                        {
                            // System Box
                            row.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2).Background(Colors.Grey.Lighten4).Padding(8).Column(c =>
                            {
                                c.Item().Text("System & OS").Bold().FontSize(12).FontColor("#0D47A1");
                                c.Item().PaddingTop(4).Text(data.OsInfo);
                                c.Item().Text(data.UptimeInfo);
                                c.Item().Text(data.WindowsUpdateInfo);
                                c.Item().Text(data.StorageInfo);
                                c.Item().Text(data.AdminInfo);
                            });

                            row.ConstantItem(15);

                            // Network Box
                            row.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2).Background(Colors.Grey.Lighten4).Padding(8).Column(c =>
                            {
                                c.Item().Text("Netzwerk & Sicherheit").Bold().FontSize(12).FontColor("#0D47A1");
                                c.Item().PaddingTop(4).Text(data.LocalIp);
                                c.Item().Text(data.WanIp);
                                c.Item().Text(data.PingInfo);
                                c.Item().Text(data.AntivirusSummary);
                                c.Item().Text(data.FirewallSummary);
                                c.Item().Text(data.HelloCloudStatus);
                            });
                        });

                        // Section 2: Anti-Virus Table
                        col.Item().Column(sec =>
                        {
                            sec.Item().Text("Installierte Anti-Virus Software").FontSize(12).Bold().FontColor("#1565C0");
                            sec.Item().PaddingTop(4).Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    columns.RelativeColumn(3);
                                    columns.RelativeColumn(2);
                                });

                                table.Header(header =>
                                {
                                    header.Cell().Background("#1E88E5").Padding(5).Text("Software Name").Bold().FontColor(Colors.White);
                                    header.Cell().Background("#1E88E5").Padding(5).Text("Status").Bold().FontColor(Colors.White);
                                });

                                if (data.AvProducts.Count == 0)
                                {
                                    table.Cell().ColumnSpan(2).Padding(6).Text("Keine spezifischen Anti-Viren-Programme via WMI gefunden.").Italic().FontColor(Colors.Grey.Darken1);
                                }
                                else
                                {
                                    foreach (var av in data.AvProducts)
                                    {
                                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(av.Name);
                                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(av.Status);
                                    }
                                }
                            });
                        });

                        // Section 3: Gesperrte Firewall Regeln
                        col.Item().Column(sec =>
                        {
                            sec.Item().Text("Gesperrte Firewall-Regeln & Ports").FontSize(12).Bold().FontColor("#1565C0");
                            sec.Item().PaddingTop(4).Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    columns.RelativeColumn(3);
                                    columns.RelativeColumn(1);
                                    columns.RelativeColumn(1);
                                    columns.RelativeColumn(2);
                                });

                                table.Header(header =>
                                {
                                    header.Cell().Background("#1E88E5").Padding(5).Text("Regelname").Bold().FontColor(Colors.White);
                                    header.Cell().Background("#1E88E5").Padding(5).Text("Richtung").Bold().FontColor(Colors.White);
                                    header.Cell().Background("#1E88E5").Padding(5).Text("Protokoll").Bold().FontColor(Colors.White);
                                    header.Cell().Background("#1E88E5").Padding(5).Text("Gesperrte Ports").Bold().FontColor(Colors.White);
                                });

                                if (data.BlockedRules.Count == 0)
                                {
                                    table.Cell().ColumnSpan(4).Padding(6).Text("Keine expliziten Port-Sperrregeln aktiv.").Italic().FontColor(Colors.Grey.Darken1);
                                }
                                else
                                {
                                    foreach (var rule in data.BlockedRules)
                                    {
                                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(rule.RuleName);
                                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(rule.Direction);
                                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(rule.Protocol);
                                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(rule.Ports);
                                    }
                                }
                            });
                        });

                        // Section 4: Standard Support Ports
                        col.Item().Column(sec =>
                        {
                            sec.Item().Text("Standard Support-Ports Status").FontSize(12).Bold().FontColor("#1565C0");
                            sec.Item().PaddingTop(4).Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    columns.ConstantColumn(50);
                                    columns.RelativeColumn(2);
                                    columns.ConstantColumn(60);
                                    columns.RelativeColumn(2);
                                    columns.RelativeColumn(3);
                                });

                                table.Header(header =>
                                {
                                    header.Cell().Background("#1E88E5").Padding(5).Text("Port").Bold().FontColor(Colors.White);
                                    header.Cell().Background("#1E88E5").Padding(5).Text("Beschreibung").Bold().FontColor(Colors.White);
                                    header.Cell().Background("#1E88E5").Padding(5).Text("Proto").Bold().FontColor(Colors.White);
                                    header.Cell().Background("#1E88E5").Padding(5).Text("Status").Bold().FontColor(Colors.White);
                                    header.Cell().Background("#1E88E5").Padding(5).Text("Details").Bold().FontColor(Colors.White);
                                });

                                foreach (var p in data.SupportPorts)
                                {
                                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(p.Port.ToString());
                                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(p.Description);
                                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(p.Protocol);
                                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(p.Status);
                                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(p.Details);
                                }
                            });
                        });

                        // Section 5: Peripheriegeräte
                        col.Item().Column(sec =>
                        {
                            sec.Item().Text("Erfasste Peripheriegeräte").FontSize(12).Bold().FontColor("#1565C0");
                            sec.Item().PaddingTop(4).Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    columns.RelativeColumn(3);
                                    columns.RelativeColumn(2);
                                    columns.RelativeColumn(2);
                                    columns.RelativeColumn(2);
                                });

                                table.Header(header =>
                                {
                                    header.Cell().Background("#1E88E5").Padding(5).Text("Gerät").Bold().FontColor(Colors.White);
                                    header.Cell().Background("#1E88E5").Padding(5).Text("Typ").Bold().FontColor(Colors.White);
                                    header.Cell().Background("#1E88E5").Padding(5).Text("Treiber Version").Bold().FontColor(Colors.White);
                                    header.Cell().Background("#1E88E5").Padding(5).Text("Treiber Datum").Bold().FontColor(Colors.White);
                                });

                                if (data.Devices.Count == 0)
                                {
                                    table.Cell().ColumnSpan(4).Padding(6).Text("Keine kompatiblen Peripheriegeräte gefunden.").Italic().FontColor(Colors.Grey.Darken1);
                                }
                                else
                                {
                                    foreach (var dev in data.Devices)
                                    {
                                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(dev.Name);
                                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(dev.Type);
                                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(dev.DriverVersion);
                                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(dev.DriverDate);
                                    }
                                }
                            });
                        });
                    });

                    // Footer
                    page.Footer().Column(col =>
                    {
                        col.Item().LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
                        col.Item().PaddingTop(4).Row(row =>
                        {
                            row.RelativeItem().Text("Support Dashboard System-Bericht").FontSize(8).FontColor(Colors.Grey.Darken1);
                            row.RelativeItem().AlignRight().Text(x =>
                            {
                                x.Span("Seite ").FontSize(8).FontColor(Colors.Grey.Darken1);
                                x.CurrentPageNumber().FontSize(8).FontColor(Colors.Grey.Darken1);
                                x.Span(" von ").FontSize(8).FontColor(Colors.Grey.Darken1);
                                x.TotalPages().FontSize(8).FontColor(Colors.Grey.Darken1);
                            });
                        });
                    });
                });
            });

            document.GeneratePdf(filePath);
        }
    }
}
