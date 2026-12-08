using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KATASystem_1_0.Core.Models;

namespace KATASystem_1_0.Helpers
{
    public class PrintableInvoiceLine
    {
        public string ItemName { get; set; } = string.Empty;
        public string UnitName { get; set; } = string.Empty;
        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal Discount { get; set; }
        public decimal Tax { get; set; }
        public decimal LineTotal { get; set; }
    }

    public class PrintableJournalLine
    {
        public string AccountNumber { get; set; } = string.Empty;
        public string AccountName { get; set; } = string.Empty;
        public decimal Debit { get; set; }
        public decimal Credit { get; set; }
        public string Description { get; set; } = string.Empty;
    }

    /// <summary>طباعة المستندات بنموذج A4 احترافي عربي (RTL) مع ترويسة المنشأة والشعار من إعدادات الشركة</summary>
    public static class DocumentPrinter
    {
        private static readonly Brush HeaderBg = new SolidColorBrush(Color.FromRgb(14, 42, 71));
        private static readonly Brush AltRowBg = new SolidColorBrush(Color.FromRgb(245, 248, 252));
        private static readonly Brush BorderBr = new SolidColorBrush(Color.FromRgb(203, 213, 225));
        private static readonly Brush MutedBr = new SolidColorBrush(Color.FromRgb(100, 116, 139));

        private static string Fmt(decimal v) => v.ToString("N2", CultureInfo.InvariantCulture);

        private static FlowDocument CreateBaseDocument(PrintDialog dlg, CompanySetting? company, string docTitle, string docNumber, DateTime date)
        {
            var doc = new FlowDocument
            {
                FlowDirection = FlowDirection.RightToLeft,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 11.5,
                PageWidth = dlg.PrintableAreaWidth,
                PageHeight = dlg.PrintableAreaHeight,
                ColumnWidth = dlg.PrintableAreaWidth,
                PagePadding = new Thickness(34, 28, 34, 28)
            };

            // ترويسة المنشأة والشعار
            if (company == null || company.ShowCompanyInHeader)
            {
                var headerTable = new Table { CellSpacing = 0, Margin = new Thickness(0, 0, 0, 12) };
                headerTable.Columns.Add(new TableColumn { Width = new GridLength(2.2, GridUnitType.Star) });
                headerTable.Columns.Add(new TableColumn { Width = new GridLength(1.2, GridUnitType.Star) });
                headerTable.Columns.Add(new TableColumn { Width = new GridLength(1.6, GridUnitType.Star) });

                var rg = new TableRowGroup();
                var row = new TableRow();

                var compPara = new Paragraph { Margin = new Thickness(0) };
                compPara.Inlines.Add(new Run((company?.CompanyName ?? "KATA ERP") + "\n") { FontSize = 16, FontWeight = FontWeights.Bold, Foreground = HeaderBg });
                if (!string.IsNullOrWhiteSpace(company?.TradeName))
                    compPara.Inlines.Add(new Run(company.TradeName + "\n") { FontSize = 10.5, Foreground = MutedBr });
                if (!string.IsNullOrWhiteSpace(company?.Address))
                    compPara.Inlines.Add(new Run("العنوان: " + company.Address + "\n") { FontSize = 9.5, Foreground = MutedBr });
                if (!string.IsNullOrWhiteSpace(company?.Phone))
                    compPara.Inlines.Add(new Run("هاتف: " + company.Phone + "   ") { FontSize = 9.5, Foreground = MutedBr });
                if (!string.IsNullOrWhiteSpace(company?.TaxNumber))
                    compPara.Inlines.Add(new Run("الرقم الضريبي: " + company.TaxNumber) { FontSize = 9.5, Foreground = MutedBr });
                row.Cells.Add(new TableCell(compPara) { BorderBrush = HeaderBg, BorderThickness = new Thickness(0, 0, 0, 2), Padding = new Thickness(4, 0, 4, 8) });

                var logoCell = new TableCell { BorderBrush = HeaderBg, BorderThickness = new Thickness(0, 0, 0, 2), Padding = new Thickness(4, 0, 4, 8), TextAlignment = TextAlignment.Center };
                if (company?.ShowLogo == true && !string.IsNullOrWhiteSpace(company.LogoPath) && File.Exists(company.LogoPath))
                {
                    try
                    {
                        var bmp = new BitmapImage();
                        bmp.BeginInit();
                        bmp.CacheOption = BitmapCacheOption.OnLoad;
                        bmp.UriSource = new Uri(company.LogoPath, UriKind.Absolute);
                        bmp.EndInit();
                        var img = new Image { Source = bmp, Height = 52, Stretch = Stretch.Uniform };
                        logoCell.Blocks.Add(new BlockUIContainer(img));
                    }
                    catch { /* تجاهل تعذر قراءة الشعار */ }
                }
                row.Cells.Add(logoCell);

                var docPara = new Paragraph { Margin = new Thickness(0), TextAlignment = TextAlignment.Left };
                docPara.Inlines.Add(new Run(docTitle + "\n") { FontSize = 14.5, FontWeight = FontWeights.Bold, Foreground = HeaderBg });
                docPara.Inlines.Add(new Run($"الرقم: {docNumber}\n") { FontSize = 11, FontWeight = FontWeights.SemiBold });
                docPara.Inlines.Add(new Run($"التاريخ: {date:yyyy/MM/dd}") { FontSize = 10.5, Foreground = MutedBr });
                row.Cells.Add(new TableCell(docPara) { BorderBrush = HeaderBg, BorderThickness = new Thickness(0, 0, 0, 2), Padding = new Thickness(4, 0, 4, 8) });

                rg.Rows.Add(row);
                headerTable.RowGroups.Add(rg);
                doc.Blocks.Add(headerTable);
            }

            return doc;
        }

        private static TableCell Cell(string text, bool bold = false, TextAlignment align = TextAlignment.Center, Brush? bg = null, Brush? fg = null)
        {
            var p = new Paragraph(new Run(text))
            {
                Margin = new Thickness(0),
                TextAlignment = align,
                FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
                Foreground = fg ?? Brushes.Black
            };
            return new TableCell(p)
            {
                BorderBrush = BorderBr,
                BorderThickness = new Thickness(0.5),
                Padding = new Thickness(6, 5, 6, 5),
                Background = bg ?? Brushes.Transparent
            };
        }

        private static void AddSignatures(FlowDocument doc, string rightLabel, string centerLabel, string leftLabel)
        {
            var t = new Table { CellSpacing = 0, Margin = new Thickness(0, 28, 0, 0) };
            for (int i = 0; i < 3; i++) t.Columns.Add(new TableColumn { Width = new GridLength(1, GridUnitType.Star) });
            var rg = new TableRowGroup();
            var r = new TableRow();
            foreach (var lbl in new[] { rightLabel, centerLabel, leftLabel })
            {
                var p = new Paragraph { TextAlignment = TextAlignment.Center, Margin = new Thickness(0) };
                p.Inlines.Add(new Run(lbl + "\n\n") { FontWeight = FontWeights.SemiBold, Foreground = MutedBr });
                p.Inlines.Add(new Run("........................................") { Foreground = BorderBr });
                r.Cells.Add(new TableCell(p) { Padding = new Thickness(8, 4, 8, 4) });
            }
            rg.Rows.Add(r);
            t.RowGroups.Add(rg);
            doc.Blocks.Add(t);
        }

        public static bool PrintInvoiceA4(
            CompanySetting? company,
            string title,
            string number,
            DateTime date,
            string partyLabel,
            string partyName,
            string warehouseName,
            string paymentMethod,
            string status,
            string? notes,
            IReadOnlyList<PrintableInvoiceLine> lines,
            decimal subtotal,
            decimal discount,
            decimal tax,
            decimal grandTotal,
            decimal paid,
            decimal remaining)
        {
            var dlg = new PrintDialog();
            if (dlg.ShowDialog() != true) return false;

            var doc = CreateBaseDocument(dlg, company, title, number, date);

            var meta = new Paragraph { Margin = new Thickness(0, 0, 0, 12), Background = AltRowBg, Padding = new Thickness(10, 7, 10, 7) };
            meta.Inlines.Add(new Run($"{partyLabel}: ") { FontWeight = FontWeights.Bold });
            meta.Inlines.Add(new Run(partyName + "      "));
            meta.Inlines.Add(new Run("المستودع: ") { FontWeight = FontWeights.Bold });
            meta.Inlines.Add(new Run(warehouseName + "      "));
            meta.Inlines.Add(new Run("الدفع: ") { FontWeight = FontWeights.Bold });
            meta.Inlines.Add(new Run(paymentMethod + "      "));
            meta.Inlines.Add(new Run("الحالة: ") { FontWeight = FontWeights.Bold });
            meta.Inlines.Add(new Run(status));
            if (!string.IsNullOrWhiteSpace(notes))
            {
                meta.Inlines.Add(new Run("\nالبيان: ") { FontWeight = FontWeights.Bold });
                meta.Inlines.Add(new Run(notes));
            }
            doc.Blocks.Add(meta);

            var table = new Table { CellSpacing = 0, Margin = new Thickness(0, 0, 0, 14) };
            foreach (var w in new[] { 0.5, 2.8, 1.0, 0.9, 1.1, 0.9, 0.9, 1.2 })
                table.Columns.Add(new TableColumn { Width = new GridLength(w, GridUnitType.Star) });

            var rg = new TableRowGroup();
            var hr = new TableRow();
            foreach (var h in new[] { "#", "الصنف", "الوحدة", "الكمية", "السعر", "الخصم", "الضريبة", "الإجمالي" })
                hr.Cells.Add(Cell(h, bold: true, bg: HeaderBg, fg: Brushes.White));
            rg.Rows.Add(hr);

            for (int i = 0; i < lines.Count; i++)
            {
                var l = lines[i];
                var bg = i % 2 == 1 ? AltRowBg : Brushes.Transparent;
                var row = new TableRow();
                row.Cells.Add(Cell((i + 1).ToString(), bg: bg));
                row.Cells.Add(Cell(l.ItemName, align: TextAlignment.Right, bg: bg));
                row.Cells.Add(Cell(l.UnitName, bg: bg));
                row.Cells.Add(Cell(Fmt(l.Quantity), bg: bg));
                row.Cells.Add(Cell(Fmt(l.UnitPrice), bg: bg));
                row.Cells.Add(Cell(Fmt(l.Discount), bg: bg));
                row.Cells.Add(Cell(Fmt(l.Tax), bg: bg));
                row.Cells.Add(Cell(Fmt(l.LineTotal), bold: true, bg: bg));
                rg.Rows.Add(row);
            }
            table.RowGroups.Add(rg);
            doc.Blocks.Add(table);

            var sumTable = new Table { CellSpacing = 0 };
            sumTable.Columns.Add(new TableColumn { Width = new GridLength(1.6, GridUnitType.Star) });
            sumTable.Columns.Add(new TableColumn { Width = new GridLength(1.0, GridUnitType.Star) });
            sumTable.Columns.Add(new TableColumn { Width = new GridLength(1.0, GridUnitType.Star) });
            var srg = new TableRowGroup();

            void AddSum(string label, decimal val, bool highlight = false)
            {
                var r = new TableRow();
                r.Cells.Add(new TableCell { BorderThickness = new Thickness(0) });
                r.Cells.Add(Cell(label, bold: true, align: TextAlignment.Right, bg: highlight ? HeaderBg : AltRowBg, fg: highlight ? Brushes.White : Brushes.Black));
                r.Cells.Add(Cell(Fmt(val), bold: true, align: TextAlignment.Center, bg: highlight ? HeaderBg : Brushes.Transparent, fg: highlight ? Brushes.White : Brushes.Black));
                srg.Rows.Add(r);
            }

            AddSum("الإجمالي قبل الخصم", subtotal);
            AddSum("إجمالي الخصم", discount);
            AddSum("إجمالي الضريبة", tax);
            AddSum("الصافي النهائي", grandTotal, highlight: true);
            AddSum("المدفوع", paid);
            AddSum("المتبقي", remaining);
            sumTable.RowGroups.Add(srg);
            doc.Blocks.Add(sumTable);

            AddSignatures(doc, "المحاسب / البائع", "أمين المستودع", "المستلم");

            dlg.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, $"{title} - {number}");
            return true;
        }

        public static bool PrintVoucherA4(
            CompanySetting? company,
            string title,
            string number,
            DateTime date,
            string partyName,
            string cashBoxName,
            string paymentMethod,
            decimal amount,
            string currencyName,
            string? receiverName,
            string? description,
            string? remarks)
        {
            var dlg = new PrintDialog();
            if (dlg.ShowDialog() != true) return false;

            var doc = CreateBaseDocument(dlg, company, title, number, date);

            var t = new Table { CellSpacing = 0, Margin = new Thickness(0, 6, 0, 14) };
            t.Columns.Add(new TableColumn { Width = new GridLength(1.2, GridUnitType.Star) });
            t.Columns.Add(new TableColumn { Width = new GridLength(2.8, GridUnitType.Star) });
            var rg = new TableRowGroup();

            void AddRow(string lbl, string val, bool hi = false)
            {
                var r = new TableRow();
                r.Cells.Add(Cell(lbl, bold: true, align: TextAlignment.Right, bg: hi ? HeaderBg : AltRowBg, fg: hi ? Brushes.White : Brushes.Black));
                r.Cells.Add(Cell(val, bold: hi, align: TextAlignment.Right, bg: hi ? AltRowBg : Brushes.Transparent));
                rg.Rows.Add(r);
            }

            AddRow("الطرف / المستفيد", partyName);
            AddRow("المبلغ", $"{Fmt(amount)}  {currencyName}", hi: true);
            AddRow("الصندوق / البنك", cashBoxName);
            AddRow("طريقة الدفع", paymentMethod);
            if (!string.IsNullOrWhiteSpace(receiverName)) AddRow("اسم المستلم / المسلّم", receiverName);
            if (!string.IsNullOrWhiteSpace(description)) AddRow("البيان", description);
            if (!string.IsNullOrWhiteSpace(remarks)) AddRow("ملاحظات", remarks);
            t.RowGroups.Add(rg);
            doc.Blocks.Add(t);

            AddSignatures(doc, "أمين الصندوق", "المحاسب", "المستلم");

            dlg.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, $"{title} - {number}");
            return true;
        }

        public static bool PrintJournalA4(
            CompanySetting? company,
            string number,
            DateTime date,
            string? reference,
            string? description,
            string status,
            IReadOnlyList<PrintableJournalLine> lines,
            decimal totalDebit,
            decimal totalCredit)
        {
            var dlg = new PrintDialog();
            if (dlg.ShowDialog() != true) return false;

            var doc = CreateBaseDocument(dlg, company, "قيد يومية محاسبي", number, date);

            var meta = new Paragraph { Margin = new Thickness(0, 0, 0, 12), Background = AltRowBg, Padding = new Thickness(10, 7, 10, 7) };
            meta.Inlines.Add(new Run("الحالة: ") { FontWeight = FontWeights.Bold });
            meta.Inlines.Add(new Run(status + "      "));
            if (!string.IsNullOrWhiteSpace(reference))
            {
                meta.Inlines.Add(new Run("المرجع: ") { FontWeight = FontWeights.Bold });
                meta.Inlines.Add(new Run(reference + "      "));
            }
            if (!string.IsNullOrWhiteSpace(description))
            {
                meta.Inlines.Add(new Run("\nالبيان: ") { FontWeight = FontWeights.Bold });
                meta.Inlines.Add(new Run(description));
            }
            doc.Blocks.Add(meta);

            var t = new Table { CellSpacing = 0 };
            foreach (var w in new[] { 0.5, 1.2, 2.3, 1.2, 1.2, 2.2 })
                t.Columns.Add(new TableColumn { Width = new GridLength(w, GridUnitType.Star) });
            var rg = new TableRowGroup();
            var hr = new TableRow();
            foreach (var h in new[] { "#", "رقم الحساب", "اسم الحساب", "مدين", "دائن", "البيان" })
                hr.Cells.Add(Cell(h, bold: true, bg: HeaderBg, fg: Brushes.White));
            rg.Rows.Add(hr);

            for (int i = 0; i < lines.Count; i++)
            {
                var l = lines[i];
                var bg = i % 2 == 1 ? AltRowBg : Brushes.Transparent;
                var r = new TableRow();
                r.Cells.Add(Cell((i + 1).ToString(), bg: bg));
                r.Cells.Add(Cell(l.AccountNumber, bg: bg));
                r.Cells.Add(Cell(l.AccountName, align: TextAlignment.Right, bg: bg));
                r.Cells.Add(Cell(l.Debit > 0 ? Fmt(l.Debit) : "-", bold: l.Debit > 0, bg: bg));
                r.Cells.Add(Cell(l.Credit > 0 ? Fmt(l.Credit) : "-", bold: l.Credit > 0, bg: bg));
                r.Cells.Add(Cell(l.Description, align: TextAlignment.Right, bg: bg));
                rg.Rows.Add(r);
            }

            var tr = new TableRow();
            tr.Cells.Add(Cell("", bg: HeaderBg, fg: Brushes.White));
            tr.Cells.Add(Cell("", bg: HeaderBg, fg: Brushes.White));
            tr.Cells.Add(Cell("الإجمالي", bold: true, bg: HeaderBg, fg: Brushes.White));
            tr.Cells.Add(Cell(Fmt(totalDebit), bold: true, bg: HeaderBg, fg: Brushes.White));
            tr.Cells.Add(Cell(Fmt(totalCredit), bold: true, bg: HeaderBg, fg: Brushes.White));
            tr.Cells.Add(Cell("", bg: HeaderBg, fg: Brushes.White));
            rg.Rows.Add(tr);

            t.RowGroups.Add(rg);
            doc.Blocks.Add(t);

            AddSignatures(doc, "مُعد القيد", "المراجع المالي", "المدير المالي");

            dlg.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, $"قيد يومية - {number}");
            return true;
        }
    }
}
