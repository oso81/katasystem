using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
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

    /// <summary>
    /// طباعة وتصدير المستندات (فواتير، مرتجعات، سندات قبض/صرف، قيود يومية) بتصميم تنفيذي احترافي A4:
    /// - طباعة مباشرة (Print)
    /// - تصدير PDF مباشر (SaveFileDialog *.pdf) بنفس التصميم الاحترافي والتذييل المتكرر
    /// - تصدير Excel (.xlsx) منسق بالكامل
    /// </summary>
    public static class DocumentPrinter
    {
        private static readonly Brush NavyDark = ReportExporter.NavyDark;
        private static readonly Brush NavyMid = ReportExporter.NavyMid;
        private static readonly Brush GoldAccent = ReportExporter.GoldAccent;
        private static readonly Brush TitlePillBg = ReportExporter.TitlePillBg;
        private static readonly Brush SoftSlateBg = ReportExporter.SoftSlateBg;
        private static readonly Brush SummaryBg = ReportExporter.SummaryBg;
        private static readonly Brush BorderLight = ReportExporter.BorderLight;
        private static readonly Brush MutedText = ReportExporter.MutedText;
        private static readonly Brush TextPrimary = ReportExporter.TextPrimary;
        private static readonly Brush SuccessBg = new SolidColorBrush(Color.FromRgb(220, 252, 231));
        private static readonly Brush SuccessFg = new SolidColorBrush(Color.FromRgb(21, 128, 61));
        private static readonly Brush WarningBg = new SolidColorBrush(Color.FromRgb(254, 243, 199));
        private static readonly Brush WarningFg = new SolidColorBrush(Color.FromRgb(180, 83, 9));
        private static readonly Brush DangerBg = new SolidColorBrush(Color.FromRgb(254, 226, 226));
        private static readonly Brush DangerFg = new SolidColorBrush(Color.FromRgb(185, 28, 28));

        private static string Fmt(decimal v) => v.ToString("N2", CultureInfo.InvariantCulture);

        private static FlowDocument CreateBaseDocument(
            double pageWidth,
            double contentHeight,
            CompanySetting? company,
            string docTitle,
            string docNumber,
            DateTime date,
            string status,
            string? currencyName = null)
        {
            const double padX = 28;
            const double padTop = 20;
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

            var compName = ReportExporter.ResolveCompanyName(company);
            var dateStr = date.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);

            // ترويسة تنفيذية من 3 أعمدة (بيانات الشركة | الشعار وعنوان المستند في المنتصف | بطاقة الرقم والتاريخ والحالة)
            var headerGrid = new Grid
            {
                Margin = new Thickness(16, 14, 16, 14),
                FlowDirection = FlowDirection.RightToLeft
            };
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.45, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });

            // عمود 0 (يمين في RTL): بيانات المنشأة
            var compStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            if (company == null || company.ShowCompanyInHeader)
            {
                compStack.Children.Add(new TextBlock
                {
                    Text = compName,
                    FontSize = 16.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = NavyDark,
                    TextWrapping = TextWrapping.Wrap
                });
                if (!string.IsNullOrWhiteSpace(company?.TradeName) &&
                    !string.Equals(company.TradeName.Trim(), compName, StringComparison.OrdinalIgnoreCase))
                {
                    compStack.Children.Add(new TextBlock
                    {
                        Text = company.TradeName.Trim(),
                        FontSize = 10,
                        Foreground = MutedText,
                        Margin = new Thickness(0, 2, 0, 0)
                    });
                }
                if (!string.IsNullOrWhiteSpace(company?.Address))
                    compStack.Children.Add(new TextBlock { Text = company.Address.Trim(), FontSize = 9.2, Foreground = MutedText, Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap });
                if (!string.IsNullOrWhiteSpace(company?.Phone))
                    compStack.Children.Add(new TextBlock { Text = "هاتف: " + ReportExporter.Ltr(company.Phone.Trim()), FontSize = 9.2, Foreground = MutedText, Margin = new Thickness(0, 1, 0, 0) });
                if (!string.IsNullOrWhiteSpace(company?.TaxNumber))
                    compStack.Children.Add(new TextBlock { Text = "الرقم الضريبي: " + ReportExporter.Ltr(company.TaxNumber.Trim()), FontSize = 9.2, FontWeight = FontWeights.SemiBold, Foreground = NavyMid, Margin = new Thickness(0, 2, 0, 0) });
            }
            Grid.SetColumn(compStack, 0);
            headerGrid.Children.Add(compStack);

            // عمود 1 (وسط): الشعار + شارة عنوان المستند
            var centerStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            var logo = ReportExporter.TryLoadLogo(company, 50);
            if (logo != null)
            {
                logo.HorizontalAlignment = HorizontalAlignment.Center;
                logo.Margin = new Thickness(0, 0, 0, 6);
                centerStack.Children.Add(logo);
            }
            centerStack.Children.Add(new Border
            {
                Background = TitlePillBg,
                BorderBrush = GoldAccent,
                BorderThickness = new Thickness(0, 0, 0, 2.5),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(18, 6, 18, 6),
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = new TextBlock
                {
                    Text = docTitle,
                    FontSize = 15.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = NavyDark,
                    TextAlignment = TextAlignment.Center
                }
            });
            Grid.SetColumn(centerStack, 1);
            headerGrid.Children.Add(centerStack);

            // عمود 2 (يسار في RTL): بطاقة رقم المستند والتاريخ والحالة
            var metaStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            void AddMetaLine(string lbl, string val, bool bold = false)
            {
                var p = new TextBlock { FontSize = 9.8, Margin = new Thickness(0, 1.5, 0, 1.5), TextAlignment = TextAlignment.Left };
                p.Inlines.Add(new Run(lbl + ": ") { Foreground = MutedText, FontWeight = FontWeights.SemiBold });
                p.Inlines.Add(new Run(val) { Foreground = bold ? NavyDark : TextPrimary, FontWeight = bold ? FontWeights.Bold : FontWeights.SemiBold });
                metaStack.Children.Add(p);
            }
            AddMetaLine("رقم المستند", ReportExporter.Ltr(string.IsNullOrWhiteSpace(docNumber) ? "-" : docNumber), bold: true);
            AddMetaLine("التاريخ", ReportExporter.Ltr(dateStr));
            if (!string.IsNullOrWhiteSpace(currencyName))
                AddMetaLine("العملة", currencyName);

            bool isPosted = status.Contains("معتمد") || status.Contains("مرحل") && !status.Contains("غير");
            bool isCancelled = status.Contains("ملغ");
            var stBg = isCancelled ? DangerBg : isPosted ? SuccessBg : WarningBg;
            var stFg = isCancelled ? DangerFg : isPosted ? SuccessFg : WarningFg;
            metaStack.Children.Add(new Border
            {
                Background = stBg,
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 2.5, 10, 2.5),
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 4, 0, 0),
                Child = new TextBlock { Text = status, FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = stFg }
            });

            var metaBox = new Border
            {
                Background = SoftSlateBg,
                BorderBrush = BorderLight,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 7, 10, 7),
                Child = metaStack
            };
            Grid.SetColumn(metaBox, 2);
            headerGrid.Children.Add(metaBox);

            var outer = new StackPanel();
            outer.Children.Add(new Border { Height = 6, Background = NavyDark, CornerRadius = new CornerRadius(7, 7, 0, 0) });
            outer.Children.Add(new Border { Height = 2, Background = GoldAccent });
            outer.Children.Add(headerGrid);

            var headerCard = new Border
            {
                Width = innerWidth,
                Child = outer,
                Background = Brushes.White,
                BorderBrush = BorderLight,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8)
            };

            doc.Blocks.Add(new BlockUIContainer(headerCard) { Margin = new Thickness(0, 0, 0, 12) });
            return doc;
        }

        private static TableCell Cell(string text, bool bold = false, TextAlignment align = TextAlignment.Center, Brush? bg = null, Brush? fg = null, double topBorder = 0.5, Brush? borderBrush = null)
        {
            var p = new Paragraph(new Run(text))
            {
                Margin = new Thickness(0),
                TextAlignment = align,
                FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
                Foreground = fg ?? TextPrimary
            };
            return new TableCell(p)
            {
                BorderBrush = borderBrush ?? BorderLight,
                BorderThickness = new Thickness(0.5, topBorder, 0.5, 0.5),
                Padding = new Thickness(6, 5.5, 6, 5.5),
                Background = bg ?? Brushes.White
            };
        }

        private static void AddSignatures(FlowDocument doc, double innerWidth, string rightLabel, string centerLabel, string leftLabel)
        {
            var grid = new Grid { Width = innerWidth, FlowDirection = FlowDirection.RightToLeft };
            for (int i = 0; i < 3; i++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var labels = new[] { rightLabel, centerLabel, leftLabel };
            for (int i = 0; i < 3; i++)
            {
                var st = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(8, 0, 8, 0) };
                st.Children.Add(new TextBlock { Text = labels[i], FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = NavyMid, TextAlignment = TextAlignment.Center });
                st.Children.Add(new Border { Height = 24 });
                st.Children.Add(new Border { Height = 1, Width = 145, Background = BorderLight });
                st.Children.Add(new TextBlock { Text = "الاسم والتوقيع", FontSize = 8.5, Foreground = MutedText, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 3, 0, 0) });
                Grid.SetColumn(st, i);
                grid.Children.Add(st);
            }

            doc.Blocks.Add(new BlockUIContainer(grid) { Margin = new Thickness(0, 24, 0, 0) });
        }

        // ==================== الفواتير والمرتجعات (A4 Print + PDF + Excel) ====================

        private static FlowDocument BuildInvoiceDocument(
            double pageWidth,
            double contentHeight,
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
            decimal remaining,
            string? currencyName = null,
            string paidLabel = "المدفوع",
            string remainingLabel = "المتبقي")
        {
            var innerWidth = Math.Max(300, pageWidth - 56);
            var doc = CreateBaseDocument(pageWidth, contentHeight, company, title, number, date, status, currencyName);

            // بطاقتان جانبيتان: بيانات الطرف + تفاصيل المستند
            var infoGrid = new Grid { Width = innerWidth, FlowDirection = FlowDirection.RightToLeft };
            infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border InfoCard(string cardTitle, IEnumerable<(string K, string V)> pairs)
            {
                var st = new StackPanel();
                st.Children.Add(new TextBlock { Text = cardTitle, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = NavyDark, Margin = new Thickness(0, 0, 0, 5) });
                st.Children.Add(new Border { Height = 1, Background = BorderLight, Margin = new Thickness(0, 0, 0, 6) });
                foreach (var (k, v) in pairs)
                {
                    var tb = new TextBlock { FontSize = 10, Margin = new Thickness(0, 1.5, 0, 1.5), TextWrapping = TextWrapping.Wrap };
                    tb.Inlines.Add(new Run(k + ": ") { Foreground = MutedText, FontWeight = FontWeights.SemiBold });
                    tb.Inlines.Add(new Run(v) { Foreground = TextPrimary, FontWeight = FontWeights.SemiBold });
                    st.Children.Add(tb);
                }
                return new Border
                {
                    Background = SoftSlateBg,
                    BorderBrush = BorderLight,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(12, 8, 12, 8),
                    Child = st
                };
            }

            var leftCard = InfoCard($"بيانات {partyLabel}", new[]
            {
                (partyLabel, partyName),
                ("طريقة الدفع", paymentMethod)
            });
            Grid.SetColumn(leftCard, 0);
            infoGrid.Children.Add(leftCard);

            var rightPairs = new List<(string, string)> { ("المستودع", warehouseName) };
            if (!string.IsNullOrWhiteSpace(notes)) rightPairs.Add(("البيان / ملاحظات", notes.Trim()));
            else rightPairs.Add(("عدد الأصناف", $"{lines.Count} صنف"));
            var rightCard = InfoCard("تفاصيل المستند", rightPairs);
            Grid.SetColumn(rightCard, 2);
            infoGrid.Children.Add(rightCard);

            doc.Blocks.Add(new BlockUIContainer(infoGrid) { Margin = new Thickness(0, 0, 0, 12) });

            // جدول الأصناف الاحترافي
            var table = new Table { CellSpacing = 0, Margin = new Thickness(0, 0, 0, 14) };
            foreach (var w in new[] { 0.45, 2.9, 0.95, 0.85, 1.05, 0.9, 0.9, 1.25 })
                table.Columns.Add(new TableColumn { Width = new GridLength(w, GridUnitType.Star) });

            var rg = new TableRowGroup();
            var hr = new TableRow();
            foreach (var h in new[] { "#", "الصنف", "الوحدة", "الكمية", "السعر", "الخصم", "الضريبة", "الإجمالي" })
                hr.Cells.Add(Cell(h, bold: true, bg: NavyDark, fg: Brushes.White));
            rg.Rows.Add(hr);

            for (int i = 0; i < lines.Count; i++)
            {
                var l = lines[i];
                var bg = i % 2 == 1 ? SoftSlateBg : Brushes.White;
                var row = new TableRow();
                row.Cells.Add(Cell((i + 1).ToString(), bg: bg));
                row.Cells.Add(Cell(l.ItemName, bold: true, align: TextAlignment.Right, bg: bg));
                row.Cells.Add(Cell(l.UnitName, bg: bg));
                row.Cells.Add(Cell(Fmt(l.Quantity), bg: bg));
                row.Cells.Add(Cell(Fmt(l.UnitPrice), bg: bg));
                row.Cells.Add(Cell(l.Discount > 0 ? Fmt(l.Discount) : "-", bg: bg));
                row.Cells.Add(Cell(l.Tax > 0 ? Fmt(l.Tax) : "-", bg: bg));
                row.Cells.Add(Cell(Fmt(l.LineTotal), bold: true, bg: bg, fg: NavyDark));
                rg.Rows.Add(row);
            }
            table.RowGroups.Add(rg);
            doc.Blocks.Add(table);

            // صف الخلاصة السفلي: ملاحظات على اليمين + بطاقة الإجماليات المالية على اليسار
            var bottomGrid = new Grid { Width = innerWidth, FlowDirection = FlowDirection.RightToLeft };
            bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
            bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });

            var notesStack = new StackPanel();
            notesStack.Children.Add(new TextBlock { Text = "ملخص وملاحظات المستند", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = NavyDark, Margin = new Thickness(0, 0, 0, 5) });
            notesStack.Children.Add(new Border { Height = 1, Background = BorderLight, Margin = new Thickness(0, 0, 0, 6) });
            notesStack.Children.Add(new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(notes) ? "لا توجد ملاحظات إضافية على هذا المستند." : notes.Trim(),
                FontSize = 9.8,
                Foreground = MutedText,
                TextWrapping = TextWrapping.Wrap
            });
            notesStack.Children.Add(new TextBlock
            {
                Text = $"إجمالي الكميات: {Fmt(lines.Sum(l => l.Quantity))}   •   عدد البنود: {lines.Count}",
                FontSize = 9.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = NavyMid,
                Margin = new Thickness(0, 10, 0, 0)
            });

            var notesCard = new Border
            {
                Background = SoftSlateBg,
                BorderBrush = BorderLight,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(12, 10, 12, 10),
                VerticalAlignment = VerticalAlignment.Top,
                Child = notesStack
            };
            Grid.SetColumn(notesCard, 0);
            bottomGrid.Children.Add(notesCard);

            var sumStack = new StackPanel();
            void AddSumRow(string lbl, decimal val, bool highlight = false, Brush? valBrush = null)
            {
                var rowGrid = new Grid { FlowDirection = FlowDirection.RightToLeft };
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var tLbl = new TextBlock
                {
                    Text = lbl,
                    FontSize = highlight ? 11.5 : 10,
                    FontWeight = highlight ? FontWeights.Bold : FontWeights.SemiBold,
                    Foreground = highlight ? Brushes.White : MutedText,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var tVal = new TextBlock
                {
                    Text = Fmt(val),
                    FontSize = highlight ? 13 : 10.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = highlight ? GoldAccent : (valBrush ?? TextPrimary),
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(tLbl, 0);
                Grid.SetColumn(tVal, 1);
                rowGrid.Children.Add(tLbl);
                rowGrid.Children.Add(tVal);

                sumStack.Children.Add(new Border
                {
                    Background = highlight ? NavyDark : Brushes.Transparent,
                    BorderBrush = BorderLight,
                    BorderThickness = highlight ? new Thickness(0) : new Thickness(0, 0, 0, 0.7),
                    CornerRadius = highlight ? new CornerRadius(5) : new CornerRadius(0),
                    Padding = highlight ? new Thickness(10, 7, 10, 7) : new Thickness(10, 5, 10, 5),
                    Margin = highlight ? new Thickness(0, 4, 0, 4) : new Thickness(0),
                    Child = rowGrid
                });
            }

            AddSumRow("الإجمالي قبل الخصم", subtotal);
            AddSumRow("إجمالي الخصم", discount);
            AddSumRow("إجمالي الضريبة", tax);
            AddSumRow("الصافي النهائي", grandTotal, highlight: true);
            AddSumRow(paidLabel, paid, valBrush: SuccessFg);
            AddSumRow(remainingLabel, remaining, valBrush: remaining > 0 ? DangerFg : SuccessFg);

            var sumCard = new Border
            {
                Background = Brushes.White,
                BorderBrush = NavyDark,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(6, 6, 6, 6),
                Child = sumStack
            };
            Grid.SetColumn(sumCard, 2);
            bottomGrid.Children.Add(sumCard);

            doc.Blocks.Add(new BlockUIContainer(bottomGrid) { Margin = new Thickness(0, 4, 0, 0) });

            AddSignatures(doc, innerWidth, "المحاسب / البائع", "أمين المستودع", "المستلم");
            return doc;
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
            decimal remaining,
            string? currencyName = null,
            string paidLabel = "المدفوع",
            string remainingLabel = "المتبقي")
        {
            var dlg = new PrintDialog();
            if (dlg.ShowDialog() != true) return false;

            var doc = BuildInvoiceDocument(
                dlg.PrintableAreaWidth, Math.Max(200, dlg.PrintableAreaHeight - ReportExporter.FooterHeightDip),
                company, title, number, date, partyLabel, partyName, warehouseName, paymentMethod, status, notes,
                lines, subtotal, discount, tax, grandTotal, paid, remaining, currencyName, paidLabel, remainingLabel);

            return ReportExporter.PrintFlowDocumentWithFooter(dlg, doc, $"{title} - {number}", company);
        }

        public static string? ExportInvoicePdf(
            CompanySetting? company,
            string title,
            string filePrefix,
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
            decimal remaining,
            string? currencyName = null,
            string paidLabel = "المدفوع",
            string remainingLabel = "المتبقي")
        {
            var doc = BuildInvoiceDocument(
                ReportExporter.A4WidthDip, ReportExporter.A4HeightDip - ReportExporter.FooterHeightDip,
                company, title, number, date, partyLabel, partyName, warehouseName, paymentMethod, status, notes,
                lines, subtotal, discount, tax, grandTotal, paid, remaining, currencyName, paidLabel, remainingLabel);

            var safeNum = string.IsNullOrWhiteSpace(number) ? "Draft" : number.Replace("/", "-").Replace("\\", "-");
            return ReportExporter.RenderFlowDocumentToPdfFile(doc, $"{filePrefix}_{safeNum}", company);
        }

        public static string? ExportInvoiceExcel(
            CompanySetting? company,
            string title,
            string filePrefix,
            string number,
            DateTime date,
            string partyLabel,
            string partyName,
            string warehouseName,
            string paymentMethod,
            string status,
            IReadOnlyList<PrintableInvoiceLine> lines,
            decimal subtotal,
            decimal discount,
            decimal tax,
            decimal grandTotal,
            decimal paid,
            decimal remaining)
        {
            var cols = new List<ExportColumn>
            {
                new() { Header = "#", Weight = 0.5 },
                new() { Header = "الصنف", Weight = 2.4 },
                new() { Header = "الوحدة", Weight = 1.0 },
                new() { Header = "الكمية", IsNumeric = true, Weight = 0.9 },
                new() { Header = "السعر", IsNumeric = true, Weight = 1.1 },
                new() { Header = "الخصم", IsNumeric = true, Weight = 1.0 },
                new() { Header = "الضريبة", IsNumeric = true, Weight = 1.0 },
                new() { Header = "الإجمالي", IsNumeric = true, Weight = 1.2 }
            };

            var rows = lines.Select((l, i) => (IReadOnlyList<string>)new[]
            {
                (i + 1).ToString(), l.ItemName, l.UnitName,
                Fmt(l.Quantity), Fmt(l.UnitPrice), Fmt(l.Discount), Fmt(l.Tax), Fmt(l.LineTotal)
            }).ToList();

            var summary = new List<string>
            {
                "", $"الإجمالي (مدفوع: {Fmt(paid)} | متبقي: {Fmt(remaining)})", "",
                Fmt(lines.Sum(l => l.Quantity)), Fmt(subtotal), Fmt(discount), Fmt(tax), Fmt(grandTotal)
            };

            var sub = $"رقم: {number} | التاريخ: {date:yyyy/MM/dd} | {partyLabel}: {partyName} | المستودع: {warehouseName} | الدفع: {paymentMethod} | الحالة: {status}";
            var safeNum = string.IsNullOrWhiteSpace(number) ? "Draft" : number.Replace("/", "-").Replace("\\", "-");
            return ReportExporter.ExportToExcel($"{title} - {number}", $"{filePrefix}_{safeNum}", cols, rows, summary, sub, company);
        }

        // ==================== سندات القبض والصرف (A4 Print + PDF + Excel) ====================

        private static FlowDocument BuildVoucherDocument(
            double pageWidth,
            double contentHeight,
            CompanySetting? company,
            string title,
            string number,
            DateTime date,
            string status,
            string partyName,
            string cashBoxName,
            string paymentMethod,
            decimal amount,
            string currencyName,
            string? receiverName,
            string? description,
            string? remarks)
        {
            var innerWidth = Math.Max(300, pageWidth - 56);
            var doc = CreateBaseDocument(pageWidth, contentHeight, company, title, number, date, status, currencyName);

            // بطاقة المبلغ البارزة
            var amtBanner = new Border
            {
                Width = innerWidth,
                Background = NavyDark,
                BorderBrush = GoldAccent,
                BorderThickness = new Thickness(0, 0, 0, 3),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(18, 12, 18, 12),
                Child = new StackPanel
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Children =
                    {
                        new TextBlock { Text = "مبلغ السند", FontSize = 10.5, Foreground = BorderLight, TextAlignment = TextAlignment.Center },
                        new TextBlock { Text = $"{Fmt(amount)}   {currencyName}", FontSize = 20, FontWeight = FontWeights.Bold, Foreground = GoldAccent, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 3, 0, 0) }
                    }
                }
            };
            doc.Blocks.Add(new BlockUIContainer(amtBanner) { Margin = new Thickness(0, 0, 0, 14) });

            var t = new Table { CellSpacing = 0, Margin = new Thickness(0, 0, 0, 14) };
            t.Columns.Add(new TableColumn { Width = new GridLength(1.2, GridUnitType.Star) });
            t.Columns.Add(new TableColumn { Width = new GridLength(2.8, GridUnitType.Star) });
            var rg = new TableRowGroup();

            void AddRow(string lbl, string val)
            {
                var r = new TableRow();
                r.Cells.Add(Cell(lbl, bold: true, align: TextAlignment.Right, bg: SoftSlateBg, fg: NavyDark));
                r.Cells.Add(Cell(val, bold: false, align: TextAlignment.Right, bg: Brushes.White));
                rg.Rows.Add(r);
            }

            AddRow("الطرف / المستفيد", partyName);
            AddRow("الصندوق / البنك", cashBoxName);
            AddRow("طريقة الدفع", paymentMethod);
            if (!string.IsNullOrWhiteSpace(receiverName)) AddRow("اسم المستلم / المسلّم", receiverName);
            if (!string.IsNullOrWhiteSpace(description)) AddRow("البيان", description);
            if (!string.IsNullOrWhiteSpace(remarks)) AddRow("ملاحظات", remarks);
            t.RowGroups.Add(rg);
            doc.Blocks.Add(t);

            AddSignatures(doc, innerWidth, "أمين الصندوق", "المحاسب", "المستلم");
            return doc;
        }

        public static bool PrintVoucherA4(
            CompanySetting? company, string title, string number, DateTime date, string status,
            string partyName, string cashBoxName, string paymentMethod, decimal amount, string currencyName,
            string? receiverName, string? description, string? remarks)
        {
            var dlg = new PrintDialog();
            if (dlg.ShowDialog() != true) return false;
            var doc = BuildVoucherDocument(dlg.PrintableAreaWidth, Math.Max(200, dlg.PrintableAreaHeight - ReportExporter.FooterHeightDip),
                company, title, number, date, status, partyName, cashBoxName, paymentMethod, amount, currencyName, receiverName, description, remarks);
            return ReportExporter.PrintFlowDocumentWithFooter(dlg, doc, $"{title} - {number}", company);
        }

        public static string? ExportVoucherPdf(
            CompanySetting? company, string title, string number, DateTime date, string status,
            string partyName, string cashBoxName, string paymentMethod, decimal amount, string currencyName,
            string? receiverName, string? description, string? remarks)
        {
            var doc = BuildVoucherDocument(ReportExporter.A4WidthDip, ReportExporter.A4HeightDip - ReportExporter.FooterHeightDip,
                company, title, number, date, status, partyName, cashBoxName, paymentMethod, amount, currencyName, receiverName, description, remarks);
            var safeNum = string.IsNullOrWhiteSpace(number) ? "Draft" : number.Replace("/", "-").Replace("\\", "-");
            return ReportExporter.RenderFlowDocumentToPdfFile(doc, $"Voucher_{safeNum}", company);
        }

        public static string? ExportVoucherExcel(
            CompanySetting? company, string title, string number, DateTime date, string status,
            string partyName, string cashBoxName, string paymentMethod, decimal amount, string currencyName,
            string? receiverName, string? description, string? remarks)
        {
            var cols = new List<ExportColumn>
            {
                new() { Header = "البند", Weight = 1.4 },
                new() { Header = "القيمة", Weight = 2.8 }
            };
            var rows = new List<IReadOnlyList<string>>
            {
                new[] { "رقم السند", number },
                new[] { "التاريخ", date.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture) },
                new[] { "الحالة", status },
                new[] { "الطرف / المستفيد", partyName },
                new[] { "المبلغ", $"{Fmt(amount)} {currencyName}" },
                new[] { "الصندوق / البنك", cashBoxName },
                new[] { "طريقة الدفع", paymentMethod },
                new[] { "المستلم / المسلّم", receiverName ?? "-" },
                new[] { "البيان", description ?? "-" },
                new[] { "ملاحظات", remarks ?? "-" }
            };
            var safeNum = string.IsNullOrWhiteSpace(number) ? "Draft" : number.Replace("/", "-").Replace("\\", "-");
            return ReportExporter.ExportToExcel($"{title} - {number}", $"Voucher_{safeNum}", cols, rows, null, $"التاريخ: {date:yyyy/MM/dd}", company);
        }

        // ==================== قيد اليومية (A4 Print + PDF + Excel) ====================

        private static FlowDocument BuildJournalDocument(
            double pageWidth, double contentHeight, CompanySetting? company,
            string number, DateTime date, string? reference, string? description, string status,
            IReadOnlyList<PrintableJournalLine> lines, decimal totalDebit, decimal totalCredit)
        {
            var innerWidth = Math.Max(300, pageWidth - 56);
            var doc = CreateBaseDocument(pageWidth, contentHeight, company, "قيد يومية محاسبي", number, date, status);

            if (!string.IsNullOrWhiteSpace(reference) || !string.IsNullOrWhiteSpace(description))
            {
                var st = new StackPanel();
                if (!string.IsNullOrWhiteSpace(reference))
                    st.Children.Add(new TextBlock { Text = "المرجع: " + reference.Trim(), FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = NavyMid });
                if (!string.IsNullOrWhiteSpace(description))
                    st.Children.Add(new TextBlock { Text = "البيان: " + description.Trim(), FontSize = 10, Foreground = TextPrimary, Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap });
                doc.Blocks.Add(new BlockUIContainer(new Border
                {
                    Width = innerWidth, Background = SoftSlateBg, BorderBrush = BorderLight, BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(7), Padding = new Thickness(12, 8, 12, 8), Child = st
                }) { Margin = new Thickness(0, 0, 0, 12) });
            }

            var t = new Table { CellSpacing = 0 };
            foreach (var w in new[] { 0.45, 1.2, 2.3, 1.2, 1.2, 2.2 })
                t.Columns.Add(new TableColumn { Width = new GridLength(w, GridUnitType.Star) });
            var rg = new TableRowGroup();
            var hr = new TableRow();
            foreach (var h in new[] { "#", "رقم الحساب", "اسم الحساب", "مدين", "دائن", "البيان" })
                hr.Cells.Add(Cell(h, bold: true, bg: NavyDark, fg: Brushes.White));
            rg.Rows.Add(hr);

            for (int i = 0; i < lines.Count; i++)
            {
                var l = lines[i];
                var bg = i % 2 == 1 ? SoftSlateBg : Brushes.White;
                var r = new TableRow();
                r.Cells.Add(Cell((i + 1).ToString(), bg: bg));
                r.Cells.Add(Cell(l.AccountNumber, bg: bg));
                r.Cells.Add(Cell(l.AccountName, bold: true, align: TextAlignment.Right, bg: bg));
                r.Cells.Add(Cell(l.Debit > 0 ? Fmt(l.Debit) : "-", bold: l.Debit > 0, bg: bg));
                r.Cells.Add(Cell(l.Credit > 0 ? Fmt(l.Credit) : "-", bold: l.Credit > 0, bg: bg));
                r.Cells.Add(Cell(l.Description, align: TextAlignment.Right, bg: bg));
                rg.Rows.Add(r);
            }

            var tr = new TableRow();
            tr.Cells.Add(Cell("", bg: SummaryBg, fg: NavyDark, topBorder: 1.5, borderBrush: NavyDark));
            tr.Cells.Add(Cell("", bg: SummaryBg, fg: NavyDark, topBorder: 1.5, borderBrush: NavyDark));
            tr.Cells.Add(Cell("الإجمالي", bold: true, bg: SummaryBg, fg: NavyDark, topBorder: 1.5, borderBrush: NavyDark));
            tr.Cells.Add(Cell(Fmt(totalDebit), bold: true, bg: SummaryBg, fg: NavyDark, topBorder: 1.5, borderBrush: NavyDark));
            tr.Cells.Add(Cell(Fmt(totalCredit), bold: true, bg: SummaryBg, fg: NavyDark, topBorder: 1.5, borderBrush: NavyDark));
            tr.Cells.Add(Cell(totalDebit == totalCredit ? "متوازن" : "غير متوازن", bold: true, bg: SummaryBg, fg: totalDebit == totalCredit ? SuccessFg : DangerFg, topBorder: 1.5, borderBrush: NavyDark));
            rg.Rows.Add(tr);

            t.RowGroups.Add(rg);
            doc.Blocks.Add(t);

            AddSignatures(doc, innerWidth, "مُعد القيد", "المراجع المالي", "المدير المالي");
            return doc;
        }

        public static bool PrintJournalA4(
            CompanySetting? company, string number, DateTime date, string? reference, string? description, string status,
            IReadOnlyList<PrintableJournalLine> lines, decimal totalDebit, decimal totalCredit)
        {
            var dlg = new PrintDialog();
            if (dlg.ShowDialog() != true) return false;
            var doc = BuildJournalDocument(dlg.PrintableAreaWidth, Math.Max(200, dlg.PrintableAreaHeight - ReportExporter.FooterHeightDip),
                company, number, date, reference, description, status, lines, totalDebit, totalCredit);
            return ReportExporter.PrintFlowDocumentWithFooter(dlg, doc, $"قيد يومية - {number}", company);
        }

        public static string? ExportJournalPdf(
            CompanySetting? company, string number, DateTime date, string? reference, string? description, string status,
            IReadOnlyList<PrintableJournalLine> lines, decimal totalDebit, decimal totalCredit)
        {
            var doc = BuildJournalDocument(ReportExporter.A4WidthDip, ReportExporter.A4HeightDip - ReportExporter.FooterHeightDip,
                company, number, date, reference, description, status, lines, totalDebit, totalCredit);
            var safeNum = string.IsNullOrWhiteSpace(number) ? "Draft" : number.Replace("/", "-").Replace("\\", "-");
            return ReportExporter.RenderFlowDocumentToPdfFile(doc, $"Journal_{safeNum}", company);
        }

        public static string? ExportJournalExcel(
            CompanySetting? company, string number, DateTime date, string? reference, string? description, string status,
            IReadOnlyList<PrintableJournalLine> lines, decimal totalDebit, decimal totalCredit)
        {
            var cols = new List<ExportColumn>
            {
                new() { Header = "#", Weight = 0.5 },
                new() { Header = "رقم الحساب", Weight = 1.2 },
                new() { Header = "اسم الحساب", Weight = 2.2 },
                new() { Header = "مدين", IsNumeric = true, Weight = 1.2 },
                new() { Header = "دائن", IsNumeric = true, Weight = 1.2 },
                new() { Header = "البيان", Weight = 2.2 }
            };
            var rows = lines.Select((l, i) => (IReadOnlyList<string>)new[]
            {
                (i + 1).ToString(), l.AccountNumber, l.AccountName, Fmt(l.Debit), Fmt(l.Credit), l.Description
            }).ToList();
            var summary = new List<string> { "", "", "الإجمالي", Fmt(totalDebit), Fmt(totalCredit), status };
            var sub = $"قيد رقم: {number} | التاريخ: {date:yyyy/MM/dd} | المرجع: {reference ?? "-"} | البيان: {description ?? "-"}";
            var safeNum = string.IsNullOrWhiteSpace(number) ? "Draft" : number.Replace("/", "-").Replace("\\", "-");
            return ReportExporter.ExportToExcel($"قيد يومية - {number}", $"Journal_{safeNum}", cols, rows, summary, sub, company);
        }
    }
}
