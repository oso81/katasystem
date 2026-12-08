using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Printing;
using System.Security;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KATASystem_1_0.Core.Models;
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
    /// تصدير التقارير المالية والتشغيلية إلى:
    /// 1) Excel حقيقي (.xlsx بصيغة OpenXML مع دعم كامل للعربية RTL وتنسيق الرأس وحماية من حقن الصيغ).
    /// 2) PDF عربي متجهي (عبر Microsoft Print to PDF / نافذة الطباعة بترويسة المنشأة والشعار).
    /// </summary>
    public static class ReportExporter
    {
        private static readonly Brush HeaderBg = new SolidColorBrush(Color.FromRgb(14, 42, 71));
        private static readonly Brush AltRowBg = new SolidColorBrush(Color.FromRgb(245, 248, 252));
        private static readonly Brush BorderBr = new SolidColorBrush(Color.FromRgb(203, 213, 225));
        private static readonly Brush MutedBr = new SolidColorBrush(Color.FromRgb(100, 116, 139));

        /// <summary>تصدير جدول إلى ملف Excel (.xlsx) حقيقي عبر SaveFileDialog. يرجع المسار أو null عند الإلغاء.</summary>
        public static string? ExportToExcel(
            string reportTitle,
            string defaultFileName,
            IReadOnlyList<ExportColumn> columns,
            IReadOnlyList<IReadOnlyList<string>> rows,
            IReadOnlyList<string>? summaryRow = null,
            string? subtitle = null)
        {
            var dlg = new SaveFileDialog
            {
                Filter = "ملف Excel (*.xlsx)|*.xlsx",
                FileName = $"{defaultFileName}_{DateTime.Now:yyyyMMdd_HHmm}.xlsx",
                Title = "تصدير إلى Excel"
            };
            if (dlg.ShowDialog() != true) return null;

            WriteXlsx(dlg.FileName, reportTitle, subtitle, columns, rows, summaryRow);
            return dlg.FileName;
        }

        public static void WriteXlsx(
            string filePath,
            string sheetTitle,
            string? subtitle,
            IReadOnlyList<ExportColumn> columns,
            IReadOnlyList<IReadOnlyList<string>> rows,
            IReadOnlyList<string>? summaryRow = null)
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

            // Styles: 0=default, 1=title, 2=header(navy/white bold), 3=data, 4=numeric, 5=summary(bold tinted)
            AddEntry("xl/styles.xml",
                """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><fonts count="4"><font><sz val="11"/><name val="Segoe UI"/></font><font><b/><sz val="14"/><color rgb="FF0E2A47"/><name val="Segoe UI"/></font><font><b/><sz val="11"/><color rgb="FFFFFFFF"/><name val="Segoe UI"/></font><font><b/><sz val="11"/><color rgb="FF0E2A47"/><name val="Segoe UI"/></font></fonts><fills count="4"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill><fill><patternFill patternType="solid"><fgColor rgb="FF0E2A47"/></patternFill></fill><fill><patternFill patternType="solid"><fgColor rgb="FFEAF1F8"/></patternFill></fill></fills><borders count="2"><border><left/><right/><top/><bottom/><diagonal/></border><border><left style="thin"><color rgb="FFCBD5E1"/></left><right style="thin"><color rgb="FFCBD5E1"/></right><top style="thin"><color rgb="FFCBD5E1"/></top><bottom style="thin"><color rgb="FFCBD5E1"/></bottom></border></borders><cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs><cellXfs count="6"><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/><xf numFmtId="0" fontId="1" fillId="0" borderId="0" xfId="0"><alignment horizontal="right" vertical="center"/></xf><xf numFmtId="0" fontId="2" fillId="2" borderId="1" xfId="0"><alignment horizontal="center" vertical="center"/></xf><xf numFmtId="0" fontId="0" fillId="0" borderId="1" xfId="0"><alignment horizontal="center" vertical="center"/></xf><xf numFmtId="4" fontId="0" fillId="0" borderId="1" xfId="0"><alignment horizontal="center" vertical="center"/></xf><xf numFmtId="4" fontId="3" fillId="3" borderId="1" xfId="0"><alignment horizontal="center" vertical="center"/></xf></cellXfs></styleSheet>""");

            var sb = new StringBuilder();
            sb.Append("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetViews><sheetView rightToLeft="1" workbookViewId="0"/></sheetViews>""");

            // عرض الأعمدة
            sb.Append("<cols>");
            for (int c = 0; c < columns.Count; c++)
            {
                var width = Math.Clamp(columns[c].Weight * 16.0, 10.0, 42.0);
                sb.Append($"<col min=\"{c + 1}\" max=\"{c + 1}\" width=\"{width.ToString("0.0", CultureInfo.InvariantCulture)}\" customWidth=\"1\"/>");
            }
            sb.Append("</cols><sheetData>");

            int rIndex = 1;
            // صف العنوان
            sb.Append($"<row r=\"{rIndex}\" ht=\"26\" customHeight=\"1\"><c r=\"A{rIndex}\" t=\"inlineStr\" s=\"1\"><is><t>{Xml(sheetTitle)}</t></is></c></row>");
            rIndex++;
            if (!string.IsNullOrWhiteSpace(subtitle))
            {
                sb.Append($"<row r=\"{rIndex}\"><c r=\"A{rIndex}\" t=\"inlineStr\" s=\"0\"><is><t>{Xml(subtitle)}</t></is></c></row>");
                rIndex++;
            }
            rIndex++; // سطر فاصل

            // رأس الجدول
            sb.Append($"<row r=\"{rIndex}\" ht=\"24\" customHeight=\"1\">");
            for (int c = 0; c < columns.Count; c++)
                sb.Append($"<c r=\"{ColRef(c)}{rIndex}\" t=\"inlineStr\" s=\"2\"><is><t>{Xml(columns[c].Header)}</t></is></c>");
            sb.Append("</row>");
            rIndex++;

            // الصفوف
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

            sb.Append("</sheetData></worksheet>");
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
            // حماية ضد حقن صيغ Excel (CSV/Formula Injection)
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

        /// <summary>تصدير التقرير إلى PDF (أو الطباعة المباشرة) باستخدام Microsoft Print to PDF بترويسة المنشأة والشعار.</summary>
        public static bool ExportToPdfOrPrint(
            CompanySetting? company,
            string reportTitle,
            string? subtitle,
            IReadOnlyList<ExportColumn> columns,
            IReadOnlyList<IReadOnlyList<string>> rows,
            IReadOnlyList<string>? summaryRow = null,
            bool preferPdfPrinter = true)
        {
            var dlg = new PrintDialog();
            if (preferPdfPrinter)
            {
                try
                {
                    using var server = new LocalPrintServer();
                    var pdfQueue = server.GetPrintQueues()
                        .FirstOrDefault(q => q.Name.Contains("Print to PDF", StringComparison.OrdinalIgnoreCase));
                    if (pdfQueue != null) dlg.PrintQueue = pdfQueue;
                }
                catch { /* fallback to default printer */ }
            }

            if (dlg.ShowDialog() != true) return false;

            var doc = new FlowDocument
            {
                FlowDirection = FlowDirection.RightToLeft,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 10.5,
                PageWidth = dlg.PrintableAreaWidth,
                PageHeight = dlg.PrintableAreaHeight,
                ColumnWidth = dlg.PrintableAreaWidth,
                PagePadding = new Thickness(28, 24, 28, 24)
            };

            // الترويسة
            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var leftStack = new StackPanel();
            leftStack.Children.Add(new TextBlock { Text = company?.CompanyName ?? "KATA ERP", FontSize = 15, FontWeight = FontWeights.Bold, Foreground = HeaderBg });
            leftStack.Children.Add(new TextBlock { Text = reportTitle, FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 0) });
            if (!string.IsNullOrWhiteSpace(subtitle))
                leftStack.Children.Add(new TextBlock { Text = subtitle, FontSize = 9.5, Foreground = MutedBr, Margin = new Thickness(0, 2, 0, 0) });
            leftStack.Children.Add(new TextBlock { Text = $"تاريخ الطباعة: {DateTime.Now:yyyy/MM/dd HH:mm}", FontSize = 9, Foreground = MutedBr, Margin = new Thickness(0, 2, 0, 0) });
            DockPanel.SetDock(leftStack, Dock.Left);
            header.Children.Add(leftStack);

            if (company?.ShowLogo == true && !string.IsNullOrWhiteSpace(company.LogoPath) && File.Exists(company.LogoPath))
            {
                try
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit(); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.UriSource = new Uri(company.LogoPath, UriKind.Absolute); bmp.EndInit();
                    var img = new Image { Source = bmp, Height = 46, Stretch = Stretch.Uniform };
                    DockPanel.SetDock(img, Dock.Right);
                    header.Children.Add(img);
                }
                catch { }
            }
            doc.Blocks.Add(new BlockUIContainer(new Border { Child = header, BorderBrush = HeaderBg, BorderThickness = new Thickness(0, 0, 0, 2), Padding = new Thickness(0, 0, 0, 8) }));

            // الجدول
            var table = new Table { CellSpacing = 0 };
            foreach (var col in columns) table.Columns.Add(new TableColumn { Width = new GridLength(Math.Max(0.5, col.Weight), GridUnitType.Star) });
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
                Padding = new Thickness(4, 4, 4, 4)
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
                    sr.Cells.Add(MakeCell(c < summaryRow.Count ? summaryRow[c] : string.Empty, true, AltRowBg, HeaderBg));
                rg.Rows.Add(sr);
            }

            table.RowGroups.Add(rg);
            doc.Blocks.Add(table);

            dlg.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, reportTitle);
            return true;
        }
    }
}
