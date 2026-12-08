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
    /// تصدير وطباعة التقارير المالية والتشغيلية بترويسة وتذييل موحدين واحترافيين:
    /// 1) Excel حقيقي (.xlsx بصيغة OpenXML مع دعم كامل للعربية RTL وترويسة المنشأة وبيانات التوثيق).
    /// 2) PDF قياسي متعدد الصفحات A4 مع ترويسة متوسطة (الشعار + اسم الشركة + عنوان التقرير)
    ///    وتذييل متكرر في أسفل كل صفحة (المستخدم + تاريخ ووقت التصدير + صفحة X من Y + اسم النظام).
    /// 3) طباعة مباشرة بنفس التصميم الموحد.
    /// </summary>
    public static class ReportExporter
    {
        private static readonly Brush HeaderBg = new SolidColorBrush(Color.FromRgb(14, 42, 71));
        private static readonly Brush AccentBr = new SolidColorBrush(Color.FromRgb(202, 138, 4));
        private static readonly Brush BannerBg = new SolidColorBrush(Color.FromRgb(241, 245, 249));
        private static readonly Brush AltRowBg = new SolidColorBrush(Color.FromRgb(248, 250, 252));
        private static readonly Brush BorderBr = new SolidColorBrush(Color.FromRgb(203, 213, 225));
        private static readonly Brush MutedBr = new SolidColorBrush(Color.FromRgb(100, 116, 139));
        private static readonly Brush TextDarkBr = new SolidColorBrush(Color.FromRgb(30, 41, 59));

        /// <summary>عزل نص رقمي/تاريخي باتجاه LTR داخل فقرة عربية RTL لمنع تداخل أو انقلاب التاريخ والوقت</summary>
        public static string Ltr(string value) => $"\u2066{value}\u2069";

        /// <summary>تنسيق فترة تقرير بشكل مرتب ومقروء باتجاه RTL سليم</summary>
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

            return string.IsNullOrWhiteSpace(prefix) ? $"فترة التقرير: {range}" : $"{prefix}  |  فترة التقرير: {range}";
        }

        private static string ResolveUserName(string? explicitUser)
        {
            if (!string.IsNullOrWhiteSpace(explicitUser)) return explicitUser.Trim();
            if (App.Services?.GetService(typeof(ICurrentUser)) is ICurrentUser cur && !string.IsNullOrWhiteSpace(cur.UserName))
                return cur.UserName!;
            return "المستخدم";
        }

        private static string ResolveCompanyName(CompanySetting? company)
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

        private static (string DateStr, string TimeStr) FormatExportStamp(CompanySetting? company, DateTime now)
        {
            var dateStr = now.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
            var timeStr = company?.Use24HourClock == true
                ? now.ToString("HH:mm", CultureInfo.InvariantCulture)
                : now.ToString("hh:mm", CultureInfo.InvariantCulture) + (now.Hour < 12 ? " ص" : " م");
            return (dateStr, timeStr);
        }

        /// <summary>تصدير جدول إلى ملف Excel (.xlsx) حقيقي عبر SaveFileDialog. يرجع المسار أو null عند الإلغاء.</summary>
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

            // Styles: 0=default, 1=title(centered bold), 2=header(navy/white bold), 3=data, 4=numeric, 5=summary(bold tinted), 6=meta(centered muted)
            AddEntry("xl/styles.xml",
                """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><fonts count="5"><font><sz val="11"/><name val="Segoe UI"/></font><font><b/><sz val="14"/><color rgb="FF0E2A47"/><name val="Segoe UI"/></font><font><b/><sz val="11"/><color rgb="FFFFFFFF"/><name val="Segoe UI"/></font><font><b/><sz val="11"/><color rgb="FF0E2A47"/><name val="Segoe UI"/></font><font><sz val="10"/><color rgb="FF64748B"/><name val="Segoe UI"/></font></fonts><fills count="4"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill><fill><patternFill patternType="solid"><fgColor rgb="FF0E2A47"/></patternFill></fill><fill><patternFill patternType="solid"><fgColor rgb="FFEAF1F8"/></patternFill></fill></fills><borders count="2"><border><left/><right/><top/><bottom/><diagonal/></border><border><left style="thin"><color rgb="FFCBD5E1"/></left><right style="thin"><color rgb="FFCBD5E1"/></right><top style="thin"><color rgb="FFCBD5E1"/></top><bottom style="thin"><color rgb="FFCBD5E1"/></bottom></border></borders><cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs><cellXfs count="7"><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/><xf numFmtId="0" fontId="1" fillId="0" borderId="0" xfId="0"><alignment horizontal="center" vertical="center"/></xf><xf numFmtId="0" fontId="2" fillId="2" borderId="1" xfId="0"><alignment horizontal="center" vertical="center"/></xf><xf numFmtId="0" fontId="0" fillId="0" borderId="1" xfId="0"><alignment horizontal="center" vertical="center"/></xf><xf numFmtId="4" fontId="0" fillId="0" borderId="1" xfId="0"><alignment horizontal="center" vertical="center"/></xf><xf numFmtId="4" fontId="3" fillId="3" borderId="1" xfId="0"><alignment horizontal="center" vertical="center"/></xf><xf numFmtId="0" fontId="4" fillId="0" borderId="0" xfId="0"><alignment horizontal="center" vertical="center"/></xf></cellXfs></styleSheet>""");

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
                var width = Math.Clamp(columns[c].Weight * 16.0, 10.0, 42.0);
                sb.Append($"<col min=\"{c + 1}\" max=\"{c + 1}\" width=\"{width.ToString("0.0", CultureInfo.InvariantCulture)}\" customWidth=\"1\"/>");
            }
            sb.Append("</cols><sheetData>");

            int rIndex = 1;
            // اسم الشركة
            sb.Append($"<row r=\"{rIndex}\" ht=\"26\" customHeight=\"1\"><c r=\"A{rIndex}\" t=\"inlineStr\" s=\"1\"><is><t>{Xml(compName)}</t></is></c></row>");
            if (columns.Count > 1) merges.Add($"A{rIndex}:{lastCol}{rIndex}");
            rIndex++;

            // عنوان التقرير
            sb.Append($"<row r=\"{rIndex}\" ht=\"24\" customHeight=\"1\"><c r=\"A{rIndex}\" t=\"inlineStr\" s=\"1\"><is><t>{Xml(sheetTitle)}</t></is></c></row>");
            if (columns.Count > 1) merges.Add($"A{rIndex}:{lastCol}{rIndex}");
            rIndex++;

            // الفترة والبيانات الوصفية
            var cleanSub = (subtitle ?? string.Empty).Replace("\u2066", "").Replace("\u2069", "").Trim();
            var metaLine = string.IsNullOrWhiteSpace(cleanSub)
                ? $"تاريخ التصدير: {dateStr} | الوقت: {timeStr} | المستخدم: {user}"
                : $"{cleanSub}  |  تاريخ التصدير: {dateStr}  |  الوقت: {timeStr}  |  المستخدم: {user}";
            sb.Append($"<row r=\"{rIndex}\" ht=\"20\" customHeight=\"1\"><c r=\"A{rIndex}\" t=\"inlineStr\" s=\"6\"><is><t>{Xml(metaLine)}</t></is></c></row>");
            if (columns.Count > 1) merges.Add($"A{rIndex}:{lastCol}{rIndex}");
            rIndex += 2;

            // رأس الجدول
            sb.Append($"<row r=\"{rIndex}\" ht=\"24\" customHeight=\"1\">");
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
                sb.Append($"<row r=\"{rIndex}\" ht=\"22\" customHeight=\"1\">");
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

        // ==================== بناء مستند التقرير الموحد (PDF + طباعة) ====================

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
            const double padX = 28;
            const double padTop = 22;
            const double padBottom = 14;
            var innerWidth = Math.Max(300, pageWidth - padX * 2);

            var doc = new FlowDocument
            {
                FlowDirection = FlowDirection.RightToLeft,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 10.5,
                PageWidth = pageWidth,
                PageHeight = contentHeight,
                ColumnWidth = pageWidth,
                PagePadding = new Thickness(padX, padTop, padX, padBottom),
                Background = Brushes.White
            };

            var compName = ResolveCompanyName(company);
            var (dateStr, timeStr) = FormatExportStamp(company, exportTime);

            // 1. بطاقة الترويسة المتوسطة الأنيقة (بعرض كامل للصفحة لمنع أي انضغاط أو ظهور حرف منفرد)
            var headerStack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                FlowDirection = FlowDirection.RightToLeft
            };

            // الشعار في أعلى المنتصف إن وجد
            if (company?.ShowLogo == true && !string.IsNullOrWhiteSpace(company.LogoPath) && File.Exists(company.LogoPath))
            {
                try
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.UriSource = new Uri(company.LogoPath, UriKind.Absolute);
                    bmp.EndInit();
                    headerStack.Children.Add(new Image
                    {
                        Source = bmp,
                        Height = 48,
                        MaxWidth = 160,
                        Stretch = Stretch.Uniform,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Margin = new Thickness(0, 0, 0, 6)
                    });
                }
                catch { /* تجاهل تعذر تحميل الشعار */ }
            }

            // اسم الشركة (وسط وبخط كبير وعريض)
            if (company == null || company.ShowCompanyInHeader)
            {
                headerStack.Children.Add(new TextBlock
                {
                    Text = compName,
                    FontSize = 19,
                    FontWeight = FontWeights.Bold,
                    Foreground = HeaderBg,
                    TextAlignment = TextAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    TextWrapping = TextWrapping.Wrap
                });

                if (!string.IsNullOrWhiteSpace(company?.TradeName) &&
                    !string.Equals(company.TradeName.Trim(), compName, StringComparison.OrdinalIgnoreCase))
                {
                    headerStack.Children.Add(new TextBlock
                    {
                        Text = company.TradeName.Trim(),
                        FontSize = 11,
                        FontWeight = FontWeights.Medium,
                        Foreground = MutedBr,
                        TextAlignment = TextAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        Margin = new Thickness(0, 2, 0, 0)
                    });
                }

                var contactParts = new List<string>();
                if (!string.IsNullOrWhiteSpace(company?.Address)) contactParts.Add(company.Address.Trim());
                if (!string.IsNullOrWhiteSpace(company?.Phone)) contactParts.Add("هاتف: " + Ltr(company.Phone.Trim()));
                if (!string.IsNullOrWhiteSpace(company?.TaxNumber)) contactParts.Add("الرقم الضريبي: " + Ltr(company.TaxNumber.Trim()));

                if (contactParts.Count > 0)
                {
                    headerStack.Children.Add(new TextBlock
                    {
                        Text = string.Join("   •   ", contactParts),
                        FontSize = 9.5,
                        Foreground = MutedBr,
                        TextAlignment = TextAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        Margin = new Thickness(0, 3, 0, 0),
                        TextWrapping = TextWrapping.Wrap
                    });
                }
            }

            // خط فاصل ذهبي قصير أنيق
            headerStack.Children.Add(new Border
            {
                Height = 2.5,
                Width = 110,
                CornerRadius = new CornerRadius(1.5),
                Background = AccentBr,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 8, 0, 8)
            });

            // عنوان التقرير (وسط وبخط كبير وواضح)
            headerStack.Children.Add(new TextBlock
            {
                Text = reportTitle,
                FontSize = 16.5,
                FontWeight = FontWeights.Bold,
                Foreground = TextDarkBr,
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                TextWrapping = TextWrapping.Wrap
            });

            // شريط البيانات الوصفية (الفترة + تاريخ/وقت التصدير + المستخدم) باتجاه RTL منظم بدون تداخل
            var metaGrid = new Grid
            {
                Margin = new Thickness(0, 10, 0, 0),
                FlowDirection = FlowDirection.RightToLeft
            };
            metaGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            metaGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var periodText = string.IsNullOrWhiteSpace(subtitle) ? "فترة التقرير: كامل الفترة" : subtitle.Trim();
            var rightMeta = new TextBlock
            {
                Text = periodText,
                FontSize = 9.8,
                FontWeight = FontWeights.SemiBold,
                Foreground = HeaderBg,
                HorizontalAlignment = HorizontalAlignment.Left, // في RTL: Left تعني بداية السطر (يمين الصفحة)
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetColumn(rightMeta, 0);
            metaGrid.Children.Add(rightMeta);

            var leftMeta = new TextBlock
            {
                Text = $"تاريخ التصدير: {Ltr(dateStr)}   |   الوقت: {Ltr(timeStr)}   |   المستخدم: {exportedBy}",
                FontSize = 9.5,
                Foreground = MutedBr,
                HorizontalAlignment = HorizontalAlignment.Right, // في RTL: Right تعني نهاية السطر (يسار الصفحة)
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetColumn(leftMeta, 1);
            metaGrid.Children.Add(leftMeta);

            var metaBar = new Border
            {
                Child = metaGrid,
                Background = BannerBg,
                BorderBrush = BorderBr,
                BorderThickness = new Thickness(0, 1, 0, 0),
                CornerRadius = new CornerRadius(0, 0, 7, 7),
                Padding = new Thickness(12, 7, 12, 7)
            };

            var topStack = new StackPanel
            {
                Margin = new Thickness(14, 12, 14, 10),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                FlowDirection = FlowDirection.RightToLeft
            };
            while (headerStack.Children.Count > 0)
            {
                var ch = headerStack.Children[0];
                headerStack.Children.RemoveAt(0);
                topStack.Children.Add(ch);
            }

            var outerStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Stretch };
            outerStack.Children.Add(topStack);
            outerStack.Children.Add(metaBar);

            var headerCard = new Border
            {
                Width = innerWidth,
                Child = outerStack,
                Background = Brushes.White,
                BorderBrush = HeaderBg,
                BorderThickness = new Thickness(0.8, 0.8, 0.8, 2.5),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(0)
            };

            doc.Blocks.Add(new BlockUIContainer(headerCard) { Margin = new Thickness(0, 0, 0, 12) });

            // 2. جدول البيانات (مع الحفاظ التام على تنسيق الأعمدة الحالي)
            var table = new Table { CellSpacing = 0 };
            foreach (var col in columns)
                table.Columns.Add(new TableColumn { Width = new GridLength(Math.Max(0.5, col.Weight), GridUnitType.Star) });

            var rg = new TableRowGroup();

            TableCell MakeCell(string text, bool bold, Brush bg, Brush fg) => new(new Paragraph(new Run(text))
            {
                Margin = new Thickness(0),
                TextAlignment = TextAlignment.Center,
                FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
                Foreground = fg
            })
            {
                Background = bg,
                BorderBrush = BorderBr,
                BorderThickness = new Thickness(0.5),
                Padding = new Thickness(4, 4.5, 4, 4.5)
            };

            var hr = new TableRow();
            foreach (var col in columns) hr.Cells.Add(MakeCell(col.Header, true, HeaderBg, Brushes.White));
            rg.Rows.Add(hr);

            for (int i = 0; i < rows.Count; i++)
            {
                var bg = i % 2 == 1 ? AltRowBg : Brushes.Transparent;
                var tr = new TableRow();
                for (int c = 0; c < columns.Count; c++)
                    tr.Cells.Add(MakeCell(c < rows[i].Count ? rows[i][c] : string.Empty, false, bg, Brushes.Black));
                rg.Rows.Add(tr);
            }

            if (summaryRow != null)
            {
                var sr = new TableRow();
                for (int c = 0; c < columns.Count; c++)
                    sr.Cells.Add(MakeCell(c < summaryRow.Count ? summaryRow[c] : string.Empty, true, BannerBg, HeaderBg));
                rg.Rows.Add(sr);
            }

            table.RowGroups.Add(rg);
            doc.Blocks.Add(table);
            return doc;
        }

        /// <summary>
        /// مغلّف DocumentPaginator يضيف تذييلاً موحداً أسفل كل صفحة (المستخدم + تاريخ/وقت التصدير + صفحة X من Y + اسم النظام)
        /// ويعمل بتطابق تام في كلٍ من التصدير إلى PDF والطباعة المباشرة.
        /// </summary>
        private sealed class ReportFooterPaginator : DocumentPaginator
        {
            private const double FooterHeight = 42;
            private const double MarginX = 28;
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
                _inner.PageSize = new Size(fullPageSize.Width, Math.Max(200, fullPageSize.Height - FooterHeight));
            }

            public override bool IsPageCountValid => _inner.IsPageCountValid;
            public override int PageCount => _inner.PageCount;
            public override Size PageSize
            {
                get => _fullPageSize;
                set => _inner.PageSize = new Size(value.Width, Math.Max(200, value.Height - FooterHeight));
            }
            public override IDocumentPaginatorSource Source => _inner.Source;

            public override DocumentPage GetPage(int pageNumber)
            {
                var innerPage = _inner.GetPage(pageNumber);
                var container = new ContainerVisual();

                // خلفية بيضاء صافية للصفحة بالكامل
                var bg = new DrawingVisual();
                using (var dc = bg.RenderOpen())
                    dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, _fullPageSize.Width, _fullPageSize.Height));
                container.Children.Add(bg);

                // محتوى الصفحة الأصلي
                container.Children.Add(innerPage.Visual);

                // شريط التذييل أسفل الصفحة
                var footer = new DrawingVisual();
                using (var dc = footer.RenderOpen())
                {
                    double yLine = _fullPageSize.Height - FooterHeight + 6;
                    double yText = yLine + 7;
                    double usableW = Math.Max(200, _fullPageSize.Width - MarginX * 2);

                    dc.DrawLine(new Pen(BorderBr, 1.0), new Point(MarginX, yLine), new Point(_fullPageSize.Width - MarginX, yLine));

                    var tfNormal = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
                    var tfBold = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
                    var culture = CultureInfo.CurrentCulture;
                    const double ppd = 1.0;

                    // يمين الصفحة (في العربية): بيانات المستخدم وتاريخ/وقت التصدير
                    var rightText = new FormattedText(
                        $"المستخدم: {_exportedBy}   |   التصدير: {Ltr(_dateStr)}  {Ltr(_timeStr)}",
                        culture, FlowDirection.RightToLeft, tfNormal, 9.0, MutedBr, ppd);
                    dc.DrawText(rightText, new Point(_fullPageSize.Width - MarginX, yText));

                    // منتصف الصفحة: ترقيم الصفحات (صفحة X من Y)
                    int total = Math.Max(1, _inner.PageCount);
                    var pageLabel = new FormattedText(
                        $"صفحة {pageNumber + 1} من {total}",
                        culture, FlowDirection.RightToLeft, tfBold, 9.5, HeaderBg, ppd);
                    dc.DrawText(pageLabel, new Point((_fullPageSize.Width + pageLabel.Width) / 2.0, yText - 0.5));

                    // يسار الصفحة: اسم النظام
                    var leftText = new FormattedText(
                        "KATA System 1.0 — نظام محاسبي وإداري",
                        culture, FlowDirection.RightToLeft, tfNormal, 9.0, MutedBr, ppd);
                    dc.DrawText(leftText, new Point(MarginX + leftText.Width, yText));
                }
                container.Children.Add(footer);

                return new DocumentPage(container, _fullPageSize, new Rect(_fullPageSize), new Rect(_fullPageSize));
            }
        }

        /// <summary>تصدير التقرير مباشرة إلى ملف PDF (A4 متعدد الصفحات) عبر SaveFileDialog بدون فتح نافذة الطابعة.</summary>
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
            var dlg = new SaveFileDialog
            {
                Filter = "ملف PDF (*.pdf)|*.pdf",
                FileName = $"{defaultFileName}_{DateTime.Now:yyyyMMdd_HHmm}.pdf",
                Title = "تصدير إلى PDF"
            };
            if (dlg.ShowDialog() != true) return null;

            const double a4WidthDip = 793.7;
            const double a4HeightDip = 1122.5;
            const double footerHeight = 42.0;
            const double dpi = 192.0;
            int pxW = (int)Math.Round(a4WidthDip * dpi / 96.0);
            int pxH = (int)Math.Round(a4HeightDip * dpi / 96.0);

            var now = DateTime.Now;
            var user = ResolveUserName(exportedBy);
            var (dateStr, timeStr) = FormatExportStamp(company, now);

            var doc = BuildReportDocument(a4WidthDip, a4HeightDip - footerHeight, company, reportTitle, subtitle, columns, rows, summaryRow, user, now);
            var innerPaginator = ((IDocumentPaginatorSource)doc).DocumentPaginator;
            innerPaginator.PageSize = new Size(a4WidthDip, a4HeightDip - footerHeight);
            innerPaginator.ComputePageCount();

            var wrapped = new ReportFooterPaginator(innerPaginator, new Size(a4WidthDip, a4HeightDip), user, dateStr, timeStr);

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

            WritePdfFromJpegs(dlg.FileName, jpegPages, pxW, pxH);
            return dlg.FileName;
        }

        private static void WritePdfFromJpegs(string filePath, IReadOnlyList<byte[]> pages, int pxW, int pxH)
        {
            const string a4W = "595.28";
            const string a4H = "841.89";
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

                var streamCmd = $"q {a4W} 0 0 {a4H} 0 0 cm /Im0 Do Q\n";
                offsets[contentId] = fs.Position;
                WriteAscii($"{contentId} 0 obj\n<< /Length {streamCmd.Length} >>\nstream\n{streamCmd}endstream\nendobj\n");

                offsets[pageId] = fs.Position;
                WriteAscii($"{pageId} 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {a4W} {a4H}] /Resources << /XObject << /Im0 {imgId} 0 R >> >> /Contents {contentId} 0 R >>\nendobj\n");
            }

            long xrefPos = fs.Position;
            WriteAscii($"xref\n0 {totalObjs + 1}\n");
            WriteAscii("0000000000 65535 f \n");
            for (int id = 1; id <= totalObjs; id++)
                WriteAscii($"{offsets[id]:D10} 00000 n \n");

            WriteAscii($"trailer\n<< /Size {totalObjs + 1} /Root 1 0 R >>\nstartxref\n{xrefPos}\n%%EOF\n");
        }

        /// <summary>طباعة التقرير مباشرة عبر نافذة الطباعة في ويندوز بنفس الترويسة والتذييل الموحدين.</summary>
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
            if (dlg.ShowDialog() != true) return false;

            const double footerHeight = 42.0;
            var now = DateTime.Now;
            var user = ResolveUserName(exportedBy);
            var (dateStr, timeStr) = FormatExportStamp(company, now);

            var doc = BuildReportDocument(dlg.PrintableAreaWidth, Math.Max(200, dlg.PrintableAreaHeight - footerHeight), company, reportTitle, subtitle, columns, rows, summaryRow, user, now);
            var inner = ((IDocumentPaginatorSource)doc).DocumentPaginator;
            inner.PageSize = new Size(dlg.PrintableAreaWidth, Math.Max(200, dlg.PrintableAreaHeight - footerHeight));
            inner.ComputePageCount();

            var wrapped = new ReportFooterPaginator(inner, new Size(dlg.PrintableAreaWidth, dlg.PrintableAreaHeight), user, dateStr, timeStr);
            dlg.PrintDocument(wrapped, reportTitle);
            return true;
        }
    }
}
