using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using Microsoft.Win32;

namespace KATASystem_1_0.Helpers
{
    public class ExportColumn
    {
        public string Header { get; set; } = string.Empty;
        public bool IsNumeric { get; set; }
        public double Weight { get; set; } = 1.0;
    }

    /// <summary>
    /// محرك التصدير والطباعة الموحد عالي الاحترافية وفق معايير أنظمة الـ ERP (Qoyod / Daftra / Odoo / ZATCA):
    /// - التوجيه التلقائي لوضع A4 أفقي (Landscape) للتقارير متعددة الأعمدة (كميزان المراجعة) وعمودي (Portrait) للقوائم المالية.
    /// - جداول محاسبية نظيفة بفواصل أفقية خفيفة وتسطير مزدوج (Double Underline) للمجاميع النهائية.
    /// - ترويسة تنفيذية متوسطة ثنائية اللغة (عربي / إنجليزي) + تذييل متكرر في أسفل كل صفحة (المستخدم + التوقيت + صفحة X من Y).
    /// - تصدير Excel (.xlsx OpenXML RTL) حقيقي ومباشر.
    /// </summary>
    public static class ReportExporter
    {
        internal static readonly Brush NavyDark = new SolidColorBrush(Color.FromRgb(11, 37, 69));
        internal static readonly Brush NavyMid = new SolidColorBrush(Color.FromRgb(22, 58, 99));
        internal static readonly Brush GoldAccent = new SolidColorBrush(Color.FromRgb(197, 155, 39));
        internal static readonly Brush TitlePillBg = new SolidColorBrush(Color.FromRgb(238, 244, 250));
        internal static readonly Brush SoftSlateBg = new SolidColorBrush(Color.FromRgb(248, 250, 252));
        internal static readonly Brush SummaryBg = new SolidColorBrush(Color.FromRgb(235, 242, 249));
        internal static readonly Brush BorderLight = new SolidColorBrush(Color.FromRgb(226, 232, 240));
        internal static readonly Brush BorderMed = new SolidColorBrush(Color.FromRgb(203, 213, 225));
        internal static readonly Brush MutedText = new SolidColorBrush(Color.FromRgb(100, 116, 139));
        internal static readonly Brush TextPrimary = new SolidColorBrush(Color.FromRgb(15, 23, 42));

        public const double A4PortraitWidthDip = 793.7;
        public const double A4PortraitHeightDip = 1122.5;
        public const double A4LandscapeWidthDip = 1122.5;
        public const double A4LandscapeHeightDip = 793.7;
        public const double FooterHeightDip = 44.0;

        /// <summary>عزل نص رقمي/تاريخي باتجاه LTR داخل فقرة عربية RTL لمنع انقلاب أو تداخل التاريخ والوقت</summary>
        public static string Ltr(string value) => $"\u2066{value}\u2069";

        public static string FormatPeriod(DateTime? from, DateTime? to, string? prefix = null)
        {
            string range;
            if (from != null && to != null)
                range = $"من {Ltr(from.Value.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture))} إلى {Ltr(to.Value.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture))}";
            else if (to != null)
                range = $"حتى تاريخ {Ltr(to.Value.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture))}";
            else if (from != null)
                range = $"من تاريخ {Ltr(from.Value.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture))}";
            else
                range = "كامل الفترة";

            return string.IsNullOrWhiteSpace(prefix) ? $"فترة التقرير: {range}" : $"{prefix}   |   فترة التقرير: {range}";
        }

        private static string ResolveEnglishSubtitle(string arabicTitle)
        {
            if (arabicTitle.Contains("ميزان المراجعة")) return "TRIAL BALANCE";
            if (arabicTitle.Contains("قائمة الدخل")) return "INCOME STATEMENT";
            if (arabicTitle.Contains("الميزانية العمومية")) return "BALANCE SHEET";
            if (arabicTitle.Contains("كشف حساب")) return "ACCOUNT STATEMENT";
            if (arabicTitle.Contains("فواتير المبيعات")) return "SALES INVOICES REPORT";
            if (arabicTitle.Contains("المبيعات حسب العميل")) return "SALES BY CUSTOMER";
            if (arabicTitle.Contains("المبيعات حسب الفترة")) return "SALES BY PERIOD";
            if (arabicTitle.Contains("حركة حساب العملاء")) return "CUSTOMERS STATEMENT SUMMARY";
            if (arabicTitle.Contains("فواتير المشتريات")) return "PURCHASE INVOICES REPORT";
            if (arabicTitle.Contains("المشتريات حسب المورد")) return "PURCHASES BY SUPPLIER";
            if (arabicTitle.Contains("مرتجعات المشتريات")) return "PURCHASE RETURNS REPORT";
            if (arabicTitle.Contains("حركة حساب الموردين")) return "SUPPLIERS STATEMENT SUMMARY";
            if (arabicTitle.Contains("تقييم المخزون")) return "INVENTORY VALUATION REPORT";
            if (arabicTitle.Contains("حركة الصنف")) return "ITEM MOVEMENT CARD";
            if (arabicTitle.Contains("الصلاحية")) return "STOCK EXPIRY REPORT";
            return "FINANCIAL & ERP REPORT";
        }

        internal static string ResolveUserName(string? explicitUser)
        {
            if (!string.IsNullOrWhiteSpace(explicitUser)) return explicitUser.Trim();
            if (App.Services?.GetService(typeof(ICurrentUser)) is ICurrentUser cur && !string.IsNullOrWhiteSpace(cur.UserName))
                return cur.UserName!;
            return "المستخدم";
        }

        internal static string ResolveCompanyName(CompanySetting? company)
        {
            var name = company?.CompanyName?.Trim();
            if (string.IsNullOrWhiteSpace(name) || name.Length < 2)
            {
                var trade = company?.TradeName?.Trim();
                if (!string.IsNullOrWhiteSpace(trade) && trade.Length >= 2) return trade;
                return "نظام KATA المحاسبي";
            }
            return name;
        }

        internal static (string DateStr, string TimeStr) FormatExportStamp(CompanySetting? company, DateTime now)
        {
            var dateStr = now.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
            var timeStr = company?.Use24HourClock == true
                ? now.ToString("HH:mm", CultureInfo.InvariantCulture)
                : now.ToString("hh:mm", CultureInfo.InvariantCulture) + (now.Hour < 12 ? " ص" : " م");
            return (dateStr, timeStr);
        }

        internal static Image? TryLoadLogo(CompanySetting? company, double height = 52)
        {
            if (company?.ShowLogo != true || string.IsNullOrWhiteSpace(company.LogoPath) || !File.Exists(company.LogoPath))
                return null;
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(company.LogoPath, UriKind.Absolute);
                bmp.EndInit();
                return new Image { Source = bmp, Height = height, MaxWidth = 170, Stretch = Stretch.Uniform };
            }
            catch { return null; }
        }

        // ==================== تصدير Excel (.xlsx OpenXML RTL) ====================

        public static string? ExportToExcel(
            string reportTitle,
            string defaultFileName,
            IReadOnlyList<ExportColumn> columns,
            IReadOnlyList<IReadOnlyList<string>> rows,
            IReadOnlyList<string>? summaryRow = null,
            string? subtitle = null,
            CompanySetting? company = null,
            string? exportedBy = null)
        {
            var dlg = new SaveFileDialog
            {
                Filter = "ملف Excel (*.xlsx)|*.xlsx",
                FileName = $"{defaultFileName}_{DateTime.Now:yyyyMMdd_HHmm}.xlsx",
                Title = "تصدير إلى Excel"
            };
            if (dlg.ShowDialog() != true) return null;

            WriteXlsx(dlg.FileName, reportTitle, subtitle, columns, rows, summaryRow, company, exportedBy);
            return dlg.FileName;
        }

        public static void WriteXlsx(
            string filePath,
            string sheetTitle,
            string? subtitle,
            IReadOnlyList<ExportColumn> columns,
            IReadOnlyList<IReadOnlyList<string>> rows,
            IReadOnlyList<string>? summaryRow = null,
            CompanySetting? company = null,
            string? exportedBy = null)
        {
            if (File.Exists(filePath)) File.Delete(filePath);

            using var zip = ZipFile.Open(filePath, ZipArchiveMode.Create);

            void AddEntry(string name, string xml)
            {
                var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
                using var sw = new StreamWriter(entry.Open(), new UTF8Encoding(false));
                sw.Write(xml);
            }

            AddEntry("[Content_Types].xml",
                """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/><Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/></Types>""");

            AddEntry("_rels/.rels",
                """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>""");

            AddEntry("xl/_rels/workbook.xml.rels",
                """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/><Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/></Relationships>""");

            var safeSheetName = SanitizeSheetName(sheetTitle);
            AddEntry("xl/workbook.xml",
                $"""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="{Xml(safeSheetName)}" sheetId="1" r:id="rId1"/></sheets></workbook>""");

            var numFmt = AmountFormat.ShowDecimals ? "4" : "3";
            AddEntry("xl/styles.xml",
                $"""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><fonts count="5"><font><sz val="11"/><name val="Segoe UI"/></font><font><b/><sz val="14"/><color rgb="FF0B2545"/><name val="Segoe UI"/></font><font><b/><sz val="11"/><color rgb="FFFFFFFF"/><name val="Segoe UI"/></font><font><b/><sz val="11"/><color rgb="FF0B2545"/><name val="Segoe UI"/></font><font><sz val="10"/><color rgb="FF64748B"/><name val="Segoe UI"/></font></fonts><fills count="4"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill><fill><patternFill patternType="solid"><fgColor rgb="FF0B2545"/></patternFill></fill><fill><patternFill patternType="solid"><fgColor rgb="FFEBF2F9"/></patternFill></fill></fills><borders count="3"><border><left/><right/><top/><bottom/><diagonal/></border><border><left/><right/><top/><bottom style="thin"><color rgb="FFE2E8F0"/></bottom></border><border><left/><right/><top style="thin"><color rgb="FF0B2545"/></top><bottom style="double"><color rgb="FF0B2545"/></bottom></border></borders><cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs><cellXfs count="7"><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/><xf numFmtId="0" fontId="1" fillId="0" borderId="0" xfId="0"><alignment horizontal="center" vertical="center"/></xf><xf numFmtId="0" fontId="2" fillId="2" borderId="1" xfId="0"><alignment horizontal="center" vertical="center"/></xf><xf numFmtId="0" fontId="0" fillId="0" borderId="1" xfId="0"><alignment horizontal="center" vertical="center"/></xf><xf numFmtId="{numFmt}" fontId="0" fillId="0" borderId="1" xfId="0"><alignment horizontal="center" vertical="center"/></xf><xf numFmtId="{numFmt}" fontId="3" fillId="3" borderId="2" xfId="0"><alignment horizontal="center" vertical="center"/></xf><xf numFmtId="0" fontId="4" fillId="0" borderId="0" xfId="0"><alignment horizontal="center" vertical="center"/></xf></cellXfs></styleSheet>""");

            var now = DateTime.Now;
            var (dateStr, timeStr) = FormatExportStamp(company, now);
            var user = ResolveUserName(exportedBy);
            var compName = ResolveCompanyName(company);
            var lastCol = ColRef(Math.Max(0, columns.Count - 1));
            var merges = new List<string>();

            var sb = new StringBuilder();
            sb.Append("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetViews><sheetView rightToLeft="1" workbookViewId="0"/></sheetViews>""");

            sb.Append("<cols>");
            for (int c = 0; c < columns.Count; c++)
            {
                var width = Math.Clamp(columns[c].Weight * 16.0, 11.0, 44.0);
                sb.Append($"<col min=\"{c + 1}\" max=\"{c + 1}\" width=\"{width.ToString("0.0", CultureInfo.InvariantCulture)}\" customWidth=\"1\"/>");
            }
            sb.Append("</cols><sheetData>");

            int rIndex = 1;
            sb.Append($"<row r=\"{rIndex}\" ht=\"26\" customHeight=\"1\"><c r=\"A{rIndex}\" t=\"inlineStr\" s=\"1\"><is><t>{Xml(compName)}</t></is></c></row>");
            if (columns.Count > 1) merges.Add($"A{rIndex}:{lastCol}{rIndex}");
            rIndex++;

            sb.Append($"<row r=\"{rIndex}\" ht=\"24\" customHeight=\"1\"><c r=\"A{rIndex}\" t=\"inlineStr\" s=\"1\"><is><t>{Xml(sheetTitle)}</t></is></c></row>");
            if (columns.Count > 1) merges.Add($"A{rIndex}:{lastCol}{rIndex}");
            rIndex++;

            var cleanSub = (subtitle ?? string.Empty).Replace("\u2066", "").Replace("\u2069", "").Trim();
            var metaLine = string.IsNullOrWhiteSpace(cleanSub)
                ? $"تاريخ التصدير: {dateStr} | الوقت: {timeStr} | المستخدم: {user}"
                : $"{cleanSub}  |  تاريخ التصدير: {dateStr}  |  الوقت: {timeStr}  |  المستخدم: {user}";
            sb.Append($"<row r=\"{rIndex}\" ht=\"20\" customHeight=\"1\"><c r=\"A{rIndex}\" t=\"inlineStr\" s=\"6\"><is><t>{Xml(metaLine)}</t></is></c></row>");
            if (columns.Count > 1) merges.Add($"A{rIndex}:{lastCol}{rIndex}");
            rIndex += 2;

            sb.Append($"<row r=\"{rIndex}\" ht=\"25\" customHeight=\"1\">");
            for (int c = 0; c < columns.Count; c++)
                sb.Append($"<c r=\"{ColRef(c)}{rIndex}\" t=\"inlineStr\" s=\"2\"><is><t>{Xml(columns[c].Header)}</t></is></c>");
            sb.Append("</row>");
            rIndex++;

            foreach (var row in rows)
            {
                sb.Append($"<row r=\"{rIndex}\">");
                for (int c = 0; c < columns.Count; c++)
                {
                    var val = c < row.Count ? (row[c] ?? string.Empty) : string.Empty;
                    AppendCell(sb, c, rIndex, val, columns[c].IsNumeric, isSummary: false);
                }
                sb.Append("</row>");
                rIndex++;
            }

            if (summaryRow != null)
            {
                sb.Append($"<row r=\"{rIndex}\" ht=\"24\" customHeight=\"1\">");
                for (int c = 0; c < columns.Count; c++)
                {
                    var val = c < summaryRow.Count ? (summaryRow[c] ?? string.Empty) : string.Empty;
                    AppendCell(sb, c, rIndex, val, columns[c].IsNumeric, isSummary: true);
                }
                sb.Append("</row>");
            }

            sb.Append("</sheetData>");
            if (merges.Count > 0)
            {
                sb.Append($"<mergeCells count=\"{merges.Count}\">");
                foreach (var m in merges) sb.Append($"<mergeCell ref=\"{m}\"/>");
                sb.Append("</mergeCells>");
            }
            sb.Append("</worksheet>");
            AddEntry("xl/worksheets/sheet1.xml", sb.ToString());
        }

        private static void AppendCell(StringBuilder sb, int colIdx, int rowIdx, string val, bool isNumeric, bool isSummary)
        {
            var cellRef = $"{ColRef(colIdx)}{rowIdx}";
            if (isNumeric && decimal.TryParse(val.Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out var num))
            {
                var style = isSummary ? 5 : 4;
                sb.Append($"<c r=\"{cellRef}\" s=\"{style}\"><v>{num.ToString(CultureInfo.InvariantCulture)}</v></c>");
                return;
            }
            var safe = val;
            if (safe.Length > 0 && (safe[0] is '=' or '+' or '@' || (safe[0] == '-' && !decimal.TryParse(safe, NumberStyles.Number, CultureInfo.InvariantCulture, out _))))
                safe = "'" + safe;
            var strStyle = isSummary ? 5 : 3;
            sb.Append($"<c r=\"{cellRef}\" t=\"inlineStr\" s=\"{strStyle}\"><is><t>{Xml(safe)}</t></is></c>");
        }

        private static string ColRef(int index)
        {
            var sb = new StringBuilder();
            index++;
            while (index > 0)
            {
                index--;
                sb.Insert(0, (char)('A' + (index % 26)));
                index /= 26;
            }
            return sb.ToString();
        }

        private static string SanitizeSheetName(string name)
        {
            var invalid = new[] { '\\', '/', '?', '*', '[', ']', ':' };
            var clean = new string(name.Where(c => !invalid.Contains(c)).ToArray()).Trim();
            if (clean.Length == 0) clean = "Report";
            return clean.Length > 31 ? clean[..31] : clean;
        }

        private static string Xml(string s) => SecurityElement.Escape(s) ?? string.Empty;

        // ==================== بناء التقرير المحاسبي (معيار Qoyod / Odoo / Big-4) ====================

        private static FlowDocument BuildReportDocument(
            double pageWidth,
            double contentHeight,
            CompanySetting? company,
            string reportTitle,
            string? subtitle,
            IReadOnlyList<ExportColumn> columns,
            IReadOnlyList<IReadOnlyList<string>> rows,
            IReadOnlyList<string>? summaryRow,
            string exportedBy,
            DateTime exportTime)
        {
            const double padX = 32;
            const double padTop = 22;
            const double padBottom = 14;
            var innerWidth = Math.Max(300, pageWidth - padX * 2);

            var doc = new FlowDocument
            {
                FlowDirection = FlowDirection.RightToLeft,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 10.2,
                PageWidth = pageWidth,
                PageHeight = contentHeight,
                ColumnWidth = pageWidth,
                PagePadding = new Thickness(padX, padTop, padX, padBottom),
                Background = Brushes.White
            };

            var compName = ResolveCompanyName(company);
            var (dateStr, timeStr) = FormatExportStamp(company, exportTime);
            var engSub = ResolveEnglishSubtitle(reportTitle);

            // الترويسة التنفيذية المتوسطة (شعار + اسم المنشأة + بيانات ضريبية + عنوان ثنائي اللغة + شريط الفترة والتصدير)
            var topStack = new StackPanel
            {
                Margin = new Thickness(18, 12, 18, 12),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                FlowDirection = FlowDirection.RightToLeft
            };

            var logo = TryLoadLogo(company, 48);
            if (logo != null)
            {
                logo.HorizontalAlignment = HorizontalAlignment.Center;
                logo.Margin = new Thickness(0, 0, 0, 5);
                topStack.Children.Add(logo);
            }

            if (company == null || company.ShowCompanyInHeader)
            {
                topStack.Children.Add(new TextBlock
                {
                    Text = compName,
                    FontSize = 20,
                    FontWeight = FontWeights.Bold,
                    Foreground = NavyDark,
                    TextAlignment = TextAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    TextWrapping = TextWrapping.Wrap
                });

                var contactParts = new List<string>();
                if (!string.IsNullOrWhiteSpace(company?.TradeName) && !string.Equals(company.TradeName.Trim(), compName, StringComparison.OrdinalIgnoreCase))
                    contactParts.Add(company.TradeName.Trim());
                if (!string.IsNullOrWhiteSpace(company?.Address)) contactParts.Add(company.Address.Trim());
                if (!string.IsNullOrWhiteSpace(company?.Phone)) contactParts.Add("هاتف: " + Ltr(company.Phone.Trim()));
                if (!string.IsNullOrWhiteSpace(company?.TaxNumber)) contactParts.Add("الرقم الضريبي: " + Ltr(company.TaxNumber.Trim()));

                if (contactParts.Count > 0)
                {
                    topStack.Children.Add(new TextBlock
                    {
                        Text = string.Join("   •   ", contactParts),
                        FontSize = 9.2,
                        Foreground = MutedText,
                        TextAlignment = TextAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        Margin = new Thickness(0, 3, 0, 0),
                        TextWrapping = TextWrapping.Wrap
                    });
                }
            }

            // عنوان التقرير ثنائي اللغة في شارة أنيقة بالمنتصف
            var titleStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            titleStack.Children.Add(new TextBlock
            {
                Text = reportTitle,
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = NavyDark,
                TextAlignment = TextAlignment.Center
            });
            titleStack.Children.Add(new TextBlock
            {
                Text = engSub,
                FontSize = 8.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = MutedText,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 1, 0, 0)
            });

            topStack.Children.Add(new Border
            {
                Background = TitlePillBg,
                BorderBrush = GoldAccent,
                BorderThickness = new Thickness(0, 0, 0, 2.5),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(26, 6, 26, 6),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 10, 0, 0),
                Child = titleStack
            });

            // شريط البيانات الوصفية (الفترة + تاريخ/وقت التصدير المعزول + المستخدم)
            var metaGrid = new Grid { FlowDirection = FlowDirection.RightToLeft };
            metaGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            metaGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var periodText = string.IsNullOrWhiteSpace(subtitle) ? "فترة التقرير: كامل الفترة" : subtitle.Trim();
            var rightMeta = new TextBlock
            {
                Text = periodText,
                FontSize = 9.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = NavyMid,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetColumn(rightMeta, 0);
            metaGrid.Children.Add(rightMeta);

            var leftMeta = new TextBlock
            {
                Text = $"تاريخ التصدير: {Ltr(dateStr)}   |   الوقت: {Ltr(timeStr)}   |   المستخدم: {exportedBy}",
                FontSize = 9.2,
                Foreground = MutedText,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetColumn(leftMeta, 1);
            metaGrid.Children.Add(leftMeta);

            var metaBar = new Border
            {
                Child = metaGrid,
                Background = SoftSlateBg,
                BorderBrush = BorderLight,
                BorderThickness = new Thickness(0, 1, 0, 0),
                CornerRadius = new CornerRadius(0, 0, 7, 7),
                Padding = new Thickness(14, 6.5, 14, 6.5)
            };

            var outerStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Stretch };
            outerStack.Children.Add(new Border { Height = 5, Background = NavyDark, CornerRadius = new CornerRadius(7, 7, 0, 0) });
            outerStack.Children.Add(new Border { Height = 2, Background = GoldAccent });
            outerStack.Children.Add(topStack);
            outerStack.Children.Add(metaBar);

            var headerCard = new Border
            {
                Width = innerWidth,
                Child = outerStack,
                Background = Brushes.White,
                BorderBrush = BorderMed,
                BorderThickness = new Thickness(0.9),
                CornerRadius = new CornerRadius(8)
            };

            doc.Blocks.Add(new BlockUIContainer(headerCard) { Margin = new Thickness(0, 0, 0, 14) });

            // الجدول المحاسبي النظيف (فواصل أفقية رفيعة بدون خطوط عمودية مزدحمة + تسطير مزدوج للمجاميع)
            var table = new Table { CellSpacing = 0 };
            foreach (var col in columns)
                table.Columns.Add(new TableColumn { Width = new GridLength(Math.Max(0.5, col.Weight), GridUnitType.Star) });

            var rg = new TableRowGroup();

            TableCell MakeCell(string text, bool bold, Brush bg, Brush fg, TextAlignment align, Thickness border, Brush borderBr) =>
                new(new Paragraph(new Run(text))
                {
                    Margin = new Thickness(0),
                    TextAlignment = align,
                    FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
                    Foreground = fg
                })
                {
                    Background = bg,
                    BorderBrush = borderBr,
                    BorderThickness = border,
                    Padding = new Thickness(6, 6, 6, 6)
                };

            var hr = new TableRow();
            foreach (var col in columns)
                hr.Cells.Add(MakeCell(col.Header, true, NavyDark, Brushes.White, TextAlignment.Center, new Thickness(0, 0, 0, 2), GoldAccent));
            rg.Rows.Add(hr);

            for (int i = 0; i < rows.Count; i++)
            {
                var bg = i % 2 == 1 ? SoftSlateBg : Brushes.White;
                var tr = new TableRow();
                for (int c = 0; c < columns.Count; c++)
                {
                    var txt = c < rows[i].Count ? rows[i][c] : string.Empty;
                    var align = columns[c].IsNumeric ? TextAlignment.Center : (columns[c].Weight >= 1.6 ? TextAlignment.Right : TextAlignment.Center);
                    tr.Cells.Add(MakeCell(txt, false, bg, TextPrimary, align, new Thickness(0, 0, 0, 0.7), BorderLight));
                }
                rg.Rows.Add(tr);
            }

            if (summaryRow != null)
            {
                // صف المجموع النهائي بخلفية مميزة وخط علوي كحلي وخط سفلي مزدوج (عرف محاسبي)
                var sr = new TableRow();
                for (int c = 0; c < columns.Count; c++)
                {
                    var txt = c < summaryRow.Count ? summaryRow[c] : string.Empty;
                    sr.Cells.Add(MakeCell(txt, true, SummaryBg, NavyDark, TextAlignment.Center, new Thickness(0, 1.8, 0, 2.5), NavyDark));
                }
                rg.Rows.Add(sr);

                // الخط الثاني من التسطير المزدوج (Double Bottom Border)
                var dbl = new TableRow();
                for (int c = 0; c < columns.Count; c++)
                    dbl.Cells.Add(new TableCell { BorderBrush = NavyDark, BorderThickness = new Thickness(0, 0, 0, 1.0), Padding = new Thickness(0, 1.5, 0, 0) });
                rg.Rows.Add(dbl);
            }

            table.RowGroups.Add(rg);
            doc.Blocks.Add(table);

            // ملاحظة تدقيقية ختامية أنيقة
            doc.Blocks.Add(new Paragraph(new Run("ملاحظة: هذا التقرير مستخرج آلياً من نظام KATA ERP المحاسبي ولا يتطلب ختماً إلا عند الاعتماد الرسمي."))
            {
                FontSize = 8.8,
                Foreground = MutedText,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 14, 0, 0)
            });

            return doc;
        }

        /// <summary>تذييل متكرر موحد أسفل كل صفحة (المستخدم + تاريخ/وقت التصدير + صفحة X من Y + اسم النظام)</summary>
        internal sealed class ReportFooterPaginator : DocumentPaginator
        {
            private const double MarginX = 32;
            private readonly DocumentPaginator _inner;
            private readonly Size _fullPageSize;
            private readonly string _exportedBy;
            private readonly string _dateStr;
            private readonly string _timeStr;

            public ReportFooterPaginator(DocumentPaginator inner, Size fullPageSize, string exportedBy, string dateStr, string timeStr)
            {
                _inner = inner;
                _fullPageSize = fullPageSize;
                _exportedBy = exportedBy;
                _dateStr = dateStr;
                _timeStr = timeStr;
                _inner.PageSize = new Size(fullPageSize.Width, Math.Max(200, fullPageSize.Height - FooterHeightDip));
            }

            public override bool IsPageCountValid => _inner.IsPageCountValid;
            public override int PageCount => _inner.PageCount;
            public override Size PageSize
            {
                get => _fullPageSize;
                set => _inner.PageSize = new Size(value.Width, Math.Max(200, value.Height - FooterHeightDip));
            }
            public override IDocumentPaginatorSource Source => _inner.Source;

            public override DocumentPage GetPage(int pageNumber)
            {
                var innerPage = _inner.GetPage(pageNumber);
                var container = new ContainerVisual();

                var bg = new DrawingVisual();
                using (var dc = bg.RenderOpen())
                    dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, _fullPageSize.Width, _fullPageSize.Height));
                container.Children.Add(bg);

                container.Children.Add(innerPage.Visual);

                var footer = new DrawingVisual();
                using (var dc = footer.RenderOpen())
                {
                    double yLine = _fullPageSize.Height - FooterHeightDip + 6;
                    double yText = yLine + 8;

                    dc.DrawLine(new Pen(GoldAccent, 1.2), new Point(MarginX, yLine), new Point(_fullPageSize.Width - MarginX, yLine));

                    var tfNormal = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
                    var tfBold = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
                    var culture = CultureInfo.CurrentCulture;
                    const double ppd = 1.0;

                    var rightText = new FormattedText(
                        $"المستخدم: {_exportedBy}   |   التصدير: {Ltr(_dateStr)}  {Ltr(_timeStr)}",
                        culture, FlowDirection.RightToLeft, tfNormal, 8.8, MutedText, ppd);
                    dc.DrawText(rightText, new Point(_fullPageSize.Width - MarginX, yText));

                    int total = Math.Max(1, _inner.PageCount);
                    var pageLabel = new FormattedText(
                        $"صفحة {pageNumber + 1} من {total}",
                        culture, FlowDirection.RightToLeft, tfBold, 9.4, NavyDark, ppd);
                    dc.DrawText(pageLabel, new Point((_fullPageSize.Width + pageLabel.Width) / 2.0, yText - 0.5));

                    var leftText = new FormattedText(
                        "KATA System 1.0 — نظام محاسبي وإداري",
                        culture, FlowDirection.RightToLeft, tfNormal, 8.8, MutedText, ppd);
                    dc.DrawText(leftText, new Point(MarginX + leftText.Width, yText));
                }
                container.Children.Add(footer);

                return new DocumentPage(container, _fullPageSize, new Rect(_fullPageSize), new Rect(_fullPageSize));
            }
        }

        /// <summary>تصدير أي FlowDocument مباشرة إلى ملف PDF A4 (عمودي أو أفقي) عبر SaveFileDialog.</summary>
        internal static string? RenderFlowDocumentToPdfFile(
            FlowDocument doc,
            string defaultFileName,
            CompanySetting? company,
            bool landscape = false,
            string? exportedBy = null,
            DateTime? exportTime = null)
        {
            var dlg = new SaveFileDialog
            {
                Filter = "ملف PDF (*.pdf)|*.pdf",
                FileName = $"{defaultFileName}_{DateTime.Now:yyyyMMdd_HHmm}.pdf",
                Title = "تصدير إلى PDF"
            };
            if (dlg.ShowDialog() != true) return null;

            double pageW = landscape ? A4LandscapeWidthDip : A4PortraitWidthDip;
            double pageH = landscape ? A4LandscapeHeightDip : A4PortraitHeightDip;
            const double dpi = 192.0;
            int pxW = (int)Math.Round(pageW * dpi / 96.0);
            int pxH = (int)Math.Round(pageH * dpi / 96.0);

            var now = exportTime ?? DateTime.Now;
            var user = ResolveUserName(exportedBy);
            var (dateStr, timeStr) = FormatExportStamp(company, now);

            var innerPaginator = ((IDocumentPaginatorSource)doc).DocumentPaginator;
            innerPaginator.PageSize = new Size(pageW, pageH - FooterHeightDip);
            innerPaginator.ComputePageCount();

            var wrapped = new ReportFooterPaginator(innerPaginator, new Size(pageW, pageH), user, dateStr, timeStr);

            var jpegPages = new List<byte[]>();
            for (int p = 0; p < wrapped.PageCount; p++)
            {
                using var page = wrapped.GetPage(p);
                var rtb = new RenderTargetBitmap(pxW, pxH, dpi, dpi, PixelFormats.Pbgra32);
                rtb.Render(page.Visual);

                var enc = new JpegBitmapEncoder { QualityLevel = 92 };
                enc.Frames.Add(BitmapFrame.Create(rtb));
                using var ms = new MemoryStream();
                enc.Save(ms);
                jpegPages.Add(ms.ToArray());
            }

            WritePdfFromJpegs(dlg.FileName, jpegPages, pxW, pxH, landscape);
            return dlg.FileName;
        }

        internal static bool PrintFlowDocumentWithFooter(
            PrintDialog dlg,
            FlowDocument doc,
            string jobTitle,
            CompanySetting? company,
            string? exportedBy = null,
            DateTime? exportTime = null)
        {
            var now = exportTime ?? DateTime.Now;
            var user = ResolveUserName(exportedBy);
            var (dateStr, timeStr) = FormatExportStamp(company, now);

            var inner = ((IDocumentPaginatorSource)doc).DocumentPaginator;
            inner.PageSize = new Size(dlg.PrintableAreaWidth, Math.Max(200, dlg.PrintableAreaHeight - FooterHeightDip));
            inner.ComputePageCount();

            var wrapped = new ReportFooterPaginator(inner, new Size(dlg.PrintableAreaWidth, dlg.PrintableAreaHeight), user, dateStr, timeStr);
            dlg.PrintDocument(wrapped, jobTitle);
            return true;
        }

        public static string? ExportToPdfFile(
            CompanySetting? company,
            string reportTitle,
            string defaultFileName,
            string? subtitle,
            IReadOnlyList<ExportColumn> columns,
            IReadOnlyList<IReadOnlyList<string>> rows,
            IReadOnlyList<string>? summaryRow = null,
            string? exportedBy = null)
        {
            // التوجيه الذكي: وضع أفقي A4 Landscape للتقارير ذات 7 أعمدة أو أكثر (كميزان المراجعة)
            bool landscape = columns.Count >= 7;
            double pageW = landscape ? A4LandscapeWidthDip : A4PortraitWidthDip;
            double pageH = landscape ? A4LandscapeHeightDip : A4PortraitHeightDip;

            var now = DateTime.Now;
            var user = ResolveUserName(exportedBy);
            var doc = BuildReportDocument(pageW, pageH - FooterHeightDip, company, reportTitle, subtitle, columns, rows, summaryRow, user, now);
            return RenderFlowDocumentToPdfFile(doc, defaultFileName, company, landscape, user, now);
        }

        public static bool PrintReport(
            CompanySetting? company,
            string reportTitle,
            string? subtitle,
            IReadOnlyList<ExportColumn> columns,
            IReadOnlyList<IReadOnlyList<string>> rows,
            IReadOnlyList<string>? summaryRow = null,
            string? exportedBy = null)
        {
            var dlg = new PrintDialog();
            if (columns.Count >= 7)
            {
                try { dlg.PrintTicket.PageOrientation = System.Printing.PageOrientation.Landscape; } catch { }
            }
            if (dlg.ShowDialog() != true) return false;

            var now = DateTime.Now;
            var user = ResolveUserName(exportedBy);
            var doc = BuildReportDocument(dlg.PrintableAreaWidth, Math.Max(200, dlg.PrintableAreaHeight - FooterHeightDip), company, reportTitle, subtitle, columns, rows, summaryRow, user, now);
            return PrintFlowDocumentWithFooter(dlg, doc, reportTitle, company, user, now);
        }

        internal static void WritePdfFromJpegs(string filePath, IReadOnlyList<byte[]> pages, int pxW, int pxH, bool landscape)
        {
            string wPt = landscape ? "841.89" : "595.28";
            string hPt = landscape ? "595.28" : "841.89";
            int n = pages.Count;
            int totalObjs = 2 + n * 3;
            var offsets = new long[totalObjs + 1];

            using var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None);
            void WriteAscii(string s) { var b = Encoding.ASCII.GetBytes(s); fs.Write(b, 0, b.Length); }

            WriteAscii("%PDF-1.4\n%\xE2\xE3\xCF\xD3\n");

            offsets[1] = fs.Position;
            WriteAscii("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");

            var kids = new StringBuilder();
            for (int i = 0; i < n; i++)
            {
                int pageObjId = 3 + i * 3 + 2;
                if (i > 0) kids.Append(' ');
                kids.Append(pageObjId).Append(" 0 R");
            }
            offsets[2] = fs.Position;
            WriteAscii($"2 0 obj\n<< /Type /Pages /Kids [{kids}] /Count {n} >>\nendobj\n");

            for (int i = 0; i < n; i++)
            {
                int imgId = 3 + i * 3;
                int contentId = imgId + 1;
                int pageId = imgId + 2;
                var imgBytes = pages[i];

                offsets[imgId] = fs.Position;
                WriteAscii($"{imgId} 0 obj\n<< /Type /XObject /Subtype /Image /Width {pxW} /Height {pxH} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {imgBytes.Length} >>\nstream\n");
                fs.Write(imgBytes, 0, imgBytes.Length);
                WriteAscii("\nendstream\nendobj\n");

                var streamCmd = $"q {wPt} 0 0 {hPt} 0 0 cm /Im0 Do Q\n";
                offsets[contentId] = fs.Position;
                WriteAscii($"{contentId} 0 obj\n<< /Length {streamCmd.Length} >>\nstream\n{streamCmd}endstream\nendobj\n");

                offsets[pageId] = fs.Position;
                WriteAscii($"{pageId} 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {wPt} {hPt}] /Resources << /XObject << /Im0 {imgId} 0 R >> >> /Contents {contentId} 0 R >>\nendobj\n");
            }

            long xrefPos = fs.Position;
            WriteAscii($"xref\n0 {totalObjs + 1}\n");
            WriteAscii("0000000000 65535 f \n");
            for (int id = 1; id <= totalObjs; id++)
                WriteAscii($"{offsets[id]:D10} 00000 n \n");

            WriteAscii($"trailer\n<< /Size {totalObjs + 1} /Root 1 0 R >>\nstartxref\n{xrefPos}\n%%EOF\n");
        }
    }
}
