using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using KATASystem_1_0.Core.Services;

namespace KATASystem_1_0.Helpers
{
    public class ReceiptLine
    {
        public string Name { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public decimal Qty { get; set; }
        public decimal Price { get; set; }
        public decimal Total { get; set; }
    }

    /// <summary>طباعة إيصال بسيط عبر نافذة الطباعة القياسية في ويندوز (يجب استدعاؤها من خيط الواجهة).</summary>
    public static class ReceiptPrinter
    {
        /// <summary>يرجع true إن أرسل المستخدم للطابعة، false إن ألغى نافذة الطباعة.</summary>
        public static bool Print(string title, string number, DateTime date, string customer, IReadOnlyList<ReceiptLine> lines,
            decimal subtotal, decimal discount, decimal tax, decimal total, decimal paid, decimal change)
        {
            var dlg = new PrintDialog();
            if (dlg.ShowDialog() != true) return false;
            var doc = new FlowDocument
            {
                FlowDirection = FlowDirection.RightToLeft, FontFamily = new FontFamily("Segoe UI"), FontSize = 12,
                PageWidth = dlg.PrintableAreaWidth, PageHeight = dlg.PrintableAreaHeight, PagePadding = new Thickness(24)
            };
            string N(decimal v) => AmountFormat.Format(v);
            string Q(decimal v) => v.ToString("0.###", CultureInfo.InvariantCulture);
            doc.Blocks.Add(new Paragraph(new Run(title)) { FontSize = 18, FontWeight = FontWeights.Bold, TextAlignment = TextAlignment.Center });
            doc.Blocks.Add(new Paragraph(new Run($"رقم الفاتورة: {number}    التاريخ: {date:yyyy/MM/dd}\nالعميل: {customer}")));
            var t = new Table { CellSpacing = 0 };
            foreach (var w in new[] { 3.0, 1.2, 1.0, 1.4, 1.5 }) t.Columns.Add(new TableColumn { Width = new GridLength(w, GridUnitType.Star) });
            var g = new TableRowGroup();
            TableRow Row(string a, string b, string c, string d, string e, bool head)
            {
                var r = new TableRow();
                if (head) r.FontWeight = FontWeights.Bold;
                foreach (var s in new[] { a, b, c, d, e })
                    r.Cells.Add(new TableCell(new Paragraph(new Run(s))) { BorderBrush = Brushes.Gray, BorderThickness = new Thickness(0, 0, 0, 0.5), Padding = new Thickness(2) });
                return r;
            }
            g.Rows.Add(Row("الصنف", "الوحدة", "الكمية", "السعر", "الإجمالي", true));
            foreach (var l in lines) g.Rows.Add(Row(l.Name, l.Unit, Q(l.Qty), N(l.Price), N(l.Total), false));
            t.RowGroups.Add(g);
            doc.Blocks.Add(t);
            doc.Blocks.Add(new Paragraph(new Run($"الإجمالي قبل الخصم: {N(subtotal)}\nالخصم: {N(discount)}\nالضريبة: {N(tax)}\nالصافي المطلوب: {N(total)}\nالمبلغ المستلم: {N(paid)}\nالباقي للعميل: {N(change)}")) { FontWeight = FontWeights.SemiBold });
            dlg.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, title);
            return true;
        }
    }
}
