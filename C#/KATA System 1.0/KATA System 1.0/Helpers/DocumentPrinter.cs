using System.Globalization;
using System.IO;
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
    public class PrintableInvoiceLine
    {
        public string ItemCode { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public string WarehouseName { get; set; } = string.Empty;
        public string UnitName { get; set; } = string.Empty;
        public decimal Quantity { get; set; }
        public string Note { get; set; } = string.Empty;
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
    /// طباعة وتصدير المستندات وفق معايير الفوترة التجارية والضريبية العربية (ZATCA / Daftra / Qoyod):
    /// - ترويسة ثنائية اللغة + رمز QR حقيقي (ZATCA TLV Base64) قابل للمسح
    /// - تفقيط المبلغ بالحروف العربية (Arabic Tafqeet)
    /// - جدول بنود نظيف بفواصل أفقية خفيفة وملخص ضريبي ومالي احترافي وتسطير مزدوج
    /// - دعم كامل لـ: طباعة A4 + تصدير PDF مباشر + تصدير Excel (.xlsx)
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
        private static readonly Brush BorderMed = ReportExporter.BorderMed;
        private static readonly Brush MutedText = ReportExporter.MutedText;
        private static readonly Brush TextPrimary = ReportExporter.TextPrimary;
        private static readonly Brush SuccessBg = new SolidColorBrush(Color.FromRgb(220, 252, 231));
        private static readonly Brush SuccessFg = new SolidColorBrush(Color.FromRgb(21, 128, 61));
        private static readonly Brush WarningBg = new SolidColorBrush(Color.FromRgb(254, 243, 199));
        private static readonly Brush WarningFg = new SolidColorBrush(Color.FromRgb(180, 83, 9));
        private static readonly Brush DangerBg = new SolidColorBrush(Color.FromRgb(254, 226, 226));
        private static readonly Brush DangerFg = new SolidColorBrush(Color.FromRgb(185, 28, 28));

        private static string Fmt(decimal v) => AmountFormat.Format(v);

        private static string EnglishDocTitle(string arabicTitle)
        {
            if (arabicTitle.Contains("مرتجع مبيعات")) return "CREDIT NOTE / SALES RETURN";
            if (arabicTitle.Contains("مرتجع مشتريات")) return "DEBIT NOTE / PURCHASE RETURN";
            if (arabicTitle.Contains("مشتريات")) return "PURCHASE INVOICE";
            if (arabicTitle.Contains("بيع سريع")) return "SIMPLIFIED TAX INVOICE";
            if (arabicTitle.Contains("مبيعات")) return "TAX INVOICE";
            if (arabicTitle.Contains("قبض")) return "RECEIPT VOUCHER";
            if (arabicTitle.Contains("صرف")) return "PAYMENT VOUCHER";
            if (arabicTitle.Contains("قيد")) return "JOURNAL ENTRY";
            return "COMMERCIAL DOCUMENT";
        }

        private static FlowDocument CreateBaseDocument(
            double pageWidth,
            double contentHeight,
            CompanySetting? company,
            string docTitle,
            string docNumber,
            DateTime date,
            string status,
            string? currencyName = null,
            string? qrPayload = null)
        {
            const double padX = 32;
            const double padTop = 20;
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

            var compName = ReportExporter.ResolveCompanyName(company);
            var dateStr = date.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
            var engTitle = EnglishDocTitle(docTitle);

            // ترويسة تنفيذية (بيانات المنشأة + الشعار يميناً | العنوان ثنائي اللغة وسطاً | بطاقة الرقم + QR يساراً)
            var headerGrid = new Grid
            {
                Margin = new Thickness(16, 14, 16, 14),
                FlowDirection = FlowDirection.RightToLeft
            };
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.45, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.45, GridUnitType.Star) });

            // عمود 0 (يمين في RTL): الشعار + بيانات المنشأة
            var compStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var logo = ReportExporter.TryLoadLogo(company, 44);
            if (logo != null)
            {
                logo.HorizontalAlignment = HorizontalAlignment.Left;
                logo.Margin = new Thickness(0, 0, 0, 5);
                compStack.Children.Add(logo);
            }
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
                    compStack.Children.Add(new TextBlock { Text = company.TradeName.Trim(), FontSize = 9.8, Foreground = MutedText, Margin = new Thickness(0, 1, 0, 0) });
                }
                if (!string.IsNullOrWhiteSpace(company?.Address))
                    compStack.Children.Add(new TextBlock { Text = company.Address.Trim(), FontSize = 9.0, Foreground = MutedText, Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap });
                if (!string.IsNullOrWhiteSpace(company?.Phone))
                    compStack.Children.Add(new TextBlock { Text = "هاتف: " + ReportExporter.Ltr(company.Phone.Trim()), FontSize = 9.0, Foreground = MutedText, Margin = new Thickness(0, 1, 0, 0) });
                if (!string.IsNullOrWhiteSpace(company?.TaxNumber))
                    compStack.Children.Add(new TextBlock { Text = "الرقم الضريبي (VAT): " + ReportExporter.Ltr(company.TaxNumber.Trim()), FontSize = 9.0, FontWeight = FontWeights.SemiBold, Foreground = NavyMid, Margin = new Thickness(0, 2, 0, 0) });
            }
            Grid.SetColumn(compStack, 0);
            headerGrid.Children.Add(compStack);

            // عمود 1 (وسط): العنوان ثنائي اللغة بشارة ذهبية
            var titleStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            titleStack.Children.Add(new TextBlock
            {
                Text = docTitle,
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = NavyDark,
                TextAlignment = TextAlignment.Center
            });
            titleStack.Children.Add(new TextBlock
            {
                Text = engTitle,
                FontSize = 8.2,
                FontWeight = FontWeights.SemiBold,
                Foreground = MutedText,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 2, 0, 0)
            });

            var centerBadge = new Border
            {
                Background = TitlePillBg,
                BorderBrush = GoldAccent,
                BorderThickness = new Thickness(0, 0, 0, 2.5),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(16, 8, 16, 8),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = titleStack
            };
            Grid.SetColumn(centerBadge, 1);
            headerGrid.Children.Add(centerBadge);

            // عمود 2 (يسار في RTL): بطاقة بيانات المستند + رمز QR (ZATCA)
            var leftGrid = new Grid { VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.RightToLeft };
            leftGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            if (!string.IsNullOrWhiteSpace(qrPayload))
                leftGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var metaStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            void AddMetaLine(string lbl, string val, bool bold = false)
            {
                var p = new TextBlock { FontSize = 9.5, Margin = new Thickness(0, 1.5, 0, 1.5), TextAlignment = TextAlignment.Left };
                p.Inlines.Add(new Run(lbl + ": ") { Foreground = MutedText, FontWeight = FontWeights.SemiBold });
                p.Inlines.Add(new Run(val) { Foreground = bold ? NavyDark : TextPrimary, FontWeight = bold ? FontWeights.Bold : FontWeights.SemiBold });
                metaStack.Children.Add(p);
            }
            AddMetaLine("الرقم", ReportExporter.Ltr(string.IsNullOrWhiteSpace(docNumber) ? "-" : docNumber), bold: true);
            AddMetaLine("التاريخ", ReportExporter.Ltr(dateStr));
            if (!string.IsNullOrWhiteSpace(currencyName))
                AddMetaLine("العملة", currencyName);

            bool isPosted = status.Contains("معتمد") || (status.Contains("مرحل") && !status.Contains("غير"));
            bool isCancelled = status.Contains("ملغ");
            var stBg = isCancelled ? DangerBg : isPosted ? SuccessBg : WarningBg;
            var stFg = isCancelled ? DangerFg : isPosted ? SuccessFg : WarningFg;
            metaStack.Children.Add(new Border
            {
                Background = stBg,
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(9, 2, 9, 2),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 4, 0, 0),
                Child = new TextBlock { Text = status, FontSize = 9.0, FontWeight = FontWeights.Bold, Foreground = stFg }
            });
            Grid.SetColumn(metaStack, 0);
            leftGrid.Children.Add(metaStack);

            if (!string.IsNullOrWhiteSpace(qrPayload))
            {
                var qrBmp = QrCodeGenerator.RenderQrBitmap(qrPayload, pixelsPerModule: 3);
                if (qrBmp != null)
                {
                    var qrBorder = new Border
                    {
                        BorderBrush = BorderMed,
                        BorderThickness = new Thickness(0.8),
                        Background = Brushes.White,
                        Padding = new Thickness(3),
                        CornerRadius = new CornerRadius(4),
                        Margin = new Thickness(8, 0, 0, 0),
                        VerticalAlignment = VerticalAlignment.Center,
                        Child = new Image { Source = qrBmp, Width = 72, Height = 72, Stretch = Stretch.Uniform }
                    };
                    Grid.SetColumn(qrBorder, 1);
                    leftGrid.Children.Add(qrBorder);
                }
            }

            var metaBox = new Border
            {
                Background = SoftSlateBg,
                BorderBrush = BorderLight,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 7, 10, 7),
                Child = leftGrid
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
                BorderBrush = BorderMed,
                BorderThickness = new Thickness(0.9),
                CornerRadius = new CornerRadius(8)
            };

            doc.Blocks.Add(new BlockUIContainer(headerCard) { Margin = new Thickness(0, 0, 0, 12) });
            return doc;
        }

        private static TableCell CleanCell(string text, bool bold = false, TextAlignment align = TextAlignment.Center, Brush? bg = null, Brush? fg = null, Thickness? border = null, Brush? borderBrush = null)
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
                BorderThickness = border ?? new Thickness(0, 0, 0, 0.7),
                Padding = new Thickness(6, 6, 6, 6),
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
                st.Children.Add(new TextBlock { Text = labels[i], FontSize = 9.8, FontWeight = FontWeights.SemiBold, Foreground = NavyMid, TextAlignment = TextAlignment.Center });
                st.Children.Add(new Border { Height = 22 });
                st.Children.Add(new Border { Height = 1, Width = 145, Background = BorderMed });
                st.Children.Add(new TextBlock { Text = "الاسم والتوقيع", FontSize = 8.4, Foreground = MutedText, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 3, 0, 0) });
                Grid.SetColumn(st, i);
                grid.Children.Add(st);
            }

            doc.Blocks.Add(new BlockUIContainer(grid) { Margin = new Thickness(0, 22, 0, 0) });
        }

        // ==================== الفواتير والمرتجعات (ZATCA / Daftra / Qoyod A4 + PDF + Excel) ====================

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
            var innerWidth = Math.Max(300, pageWidth - 64);
            var qrPayload = QrCodeGenerator.BuildZatcaTlvBase64(
                ReportExporter.ResolveCompanyName(company),
                company?.TaxNumber ?? string.Empty,
                date.Date == DateTime.Today ? DateTime.Now : date,
                grandTotal,
                tax);

            var doc = CreateBaseDocument(pageWidth, contentHeight, company, title, number, date, status, currencyName, qrPayload);

            // بطاقتان جانبيتان: بيانات الطرف + تفاصيل التوريد والمستودع
            var infoGrid = new Grid { Width = innerWidth, FlowDirection = FlowDirection.RightToLeft };
            infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border InfoCard(string cardTitle, IEnumerable<(string K, string V)> pairs)
            {
                var st = new StackPanel();
                st.Children.Add(new TextBlock { Text = cardTitle, FontSize = 9.8, FontWeight = FontWeights.Bold, Foreground = NavyDark, Margin = new Thickness(0, 0, 0, 4) });
                st.Children.Add(new Border { Height = 1.2, Background = GoldAccent, Width = 50, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 6) });
                foreach (var (k, v) in pairs)
                {
                    var tb = new TextBlock { FontSize = 9.8, Margin = new Thickness(0, 1.5, 0, 1.5), TextWrapping = TextWrapping.Wrap };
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
                ($"اسم {partyLabel}", partyName),
                ("طريقة الدفع", paymentMethod)
            });
            Grid.SetColumn(leftCard, 0);
            infoGrid.Children.Add(leftCard);

            var rightPairs = new List<(string, string)>
            {
                ("المستودع", warehouseName),
                ("عدد البنود / الكمية", $"{lines.Count} بند   •   إجمالي الكمية: {Fmt(lines.Sum(l => l.Quantity))}")
            };
            var rightCard = InfoCard("تفاصيل التوريد والمستودع", rightPairs);
            Grid.SetColumn(rightCard, 2);
            infoGrid.Children.Add(rightCard);

            doc.Blocks.Add(new BlockUIContainer(infoGrid) { Margin = new Thickness(0, 0, 0, 12) });

            // جدول البنود النظيف (فواصل أفقية خفيفة بدون خطوط عمودية مزدحمة)
            var table = new Table { CellSpacing = 0, Margin = new Thickness(0, 0, 0, 14) };
            foreach (var w in new[] { 0.45, 2.9, 0.95, 0.85, 1.05, 0.9, 0.9, 1.25 })
                table.Columns.Add(new TableColumn { Width = new GridLength(w, GridUnitType.Star) });

            var rg = new TableRowGroup();
            var hr = new TableRow();
            foreach (var h in new[] { "م", "الصنف / البيان", "الوحدة", "الكمية", "سعر الوحدة", "الخصم", "الضريبة", "الإجمالي" })
                hr.Cells.Add(CleanCell(h, bold: true, bg: NavyDark, fg: Brushes.White, border: new Thickness(0, 0, 0, 2), borderBrush: GoldAccent));
            rg.Rows.Add(hr);

            for (int i = 0; i < lines.Count; i++)
            {
                var l = lines[i];
                var bg = i % 2 == 1 ? SoftSlateBg : Brushes.White;
                var row = new TableRow();
                row.Cells.Add(CleanCell((i + 1).ToString(), bg: bg));
                row.Cells.Add(CleanCell(l.ItemName, bold: true, align: TextAlignment.Right, bg: bg));
                row.Cells.Add(CleanCell(l.UnitName, bg: bg));
                row.Cells.Add(CleanCell(Fmt(l.Quantity), bg: bg));
                row.Cells.Add(CleanCell(Fmt(l.UnitPrice), bg: bg));
                row.Cells.Add(CleanCell(l.Discount > 0 ? Fmt(l.Discount) : "-", bg: bg));
                row.Cells.Add(CleanCell(l.Tax > 0 ? Fmt(l.Tax) : "-", bg: bg));
                row.Cells.Add(CleanCell(Fmt(l.LineTotal), bold: true, bg: bg, fg: NavyDark));
                rg.Rows.Add(row);
            }
            table.RowGroups.Add(rg);
            doc.Blocks.Add(table);

            // صف الخلاصة السفلي: التفقيط والملاحظات يميناً + الملخص المالي والضريبي يساراً
            var bottomGrid = new Grid { Width = innerWidth, FlowDirection = FlowDirection.RightToLeft };
            bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
            bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });

            var rightColStack = new StackPanel();
            // بطاقة التفقيط العربي
            var tafqeet = ArabicNumberToWords.ToArabicCurrency(grandTotal, currencyName);
            rightColStack.Children.Add(new Border
            {
                Background = TitlePillBg,
                BorderBrush = GoldAccent,
                BorderThickness = new Thickness(0, 0, 3, 0),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 0, 0, 10),
                Child = new StackPanel
                {
                    Children =
                    {
                        new TextBlock { Text = "المبلغ كتابةً (التفقيط)", FontSize = 9.0, FontWeight = FontWeights.SemiBold, Foreground = MutedText },
                        new TextBlock { Text = tafqeet, FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = NavyDark, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) }
                    }
                }
            });

            // بطاقة الملاحظات والشروط
            rightColStack.Children.Add(new Border
            {
                Background = SoftSlateBg,
                BorderBrush = BorderLight,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(12, 8, 12, 8),
                Child = new StackPanel
                {
                    Children =
                    {
                        new TextBlock { Text = "ملاحظات وشروط الفاتورة", FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = NavyDark, Margin = new Thickness(0, 0, 0, 4) },
                        new TextBlock
                        {
                            Text = string.IsNullOrWhiteSpace(notes) ? "هذه الفاتورة صادرة إلكترونياً من نظام KATA ERP، يرجى مراجعة الأصناف عند الاستلام." : notes.Trim(),
                            FontSize = 9.4,
                            Foreground = MutedText,
                            TextWrapping = TextWrapping.Wrap
                        }
                    }
                }
            });
            Grid.SetColumn(rightColStack, 0);
            bottomGrid.Children.Add(rightColStack);

            // بطاقة الملخص المالي والضريبي
            var sumStack = new StackPanel();
            void AddSumRow(string lbl, decimal val, bool highlight = false, Brush? valBrush = null)
            {
                var rowGrid = new Grid { FlowDirection = FlowDirection.RightToLeft };
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var tLbl = new TextBlock
                {
                    Text = lbl,
                    FontSize = highlight ? 11.2 : 9.8,
                    FontWeight = highlight ? FontWeights.Bold : FontWeights.SemiBold,
                    Foreground = highlight ? Brushes.White : MutedText,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var tVal = new TextBlock
                {
                    Text = Fmt(val),
                    FontSize = highlight ? 13 : 10.4,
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
                    BorderBrush = highlight ? GoldAccent : BorderLight,
                    BorderThickness = highlight ? new Thickness(0, 0, 0, 2.5) : new Thickness(0, 0, 0, 0.7),
                    CornerRadius = highlight ? new CornerRadius(5) : new CornerRadius(0),
                    Padding = highlight ? new Thickness(10, 7.5, 10, 7.5) : new Thickness(10, 5, 10, 5),
                    Margin = highlight ? new Thickness(0, 4, 0, 4) : new Thickness(0),
                    Child = rowGrid
                });
            }

            AddSumRow("المجموع قبل الخصم والضريبة", subtotal);
            AddSumRow("إجمالي الخصم", discount);
            AddSumRow("ضريبة القيمة المضافة (VAT)", tax);
            AddSumRow("الإجمالي شامل الضريبة", grandTotal, highlight: true);
            AddSumRow(paidLabel, paid, valBrush: SuccessFg);
            AddSumRow(remainingLabel, remaining, valBrush: remaining > 0 ? DangerFg : SuccessFg);

            var sumCard = new Border
            {
                Background = Brushes.White,
                BorderBrush = NavyDark,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(6),
                VerticalAlignment = VerticalAlignment.Top,
                Child = sumStack
            };
            Grid.SetColumn(sumCard, 2);
            bottomGrid.Children.Add(sumCard);

            doc.Blocks.Add(new BlockUIContainer(bottomGrid) { Margin = new Thickness(0, 2, 0, 0) });

            AddSignatures(doc, innerWidth, "المحاسب / البائع", "أمين المستودع", "توقيع المستلم");
            return doc;
        }

        public static bool PrintInvoiceA4(
            CompanySetting? company, string title, string number, DateTime date,
            string partyLabel, string partyName, string warehouseName, string paymentMethod, string status, string? notes,
            IReadOnlyList<PrintableInvoiceLine> lines,
            decimal subtotal, decimal discount, decimal tax, decimal grandTotal, decimal paid, decimal remaining,
            string? currencyName = null, string paidLabel = "المدفوع", string remainingLabel = "المتبقي")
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
            CompanySetting? company, string title, string filePrefix, string number, DateTime date,
            string partyLabel, string partyName, string warehouseName, string paymentMethod, string status, string? notes,
            IReadOnlyList<PrintableInvoiceLine> lines,
            decimal subtotal, decimal discount, decimal tax, decimal grandTotal, decimal paid, decimal remaining,
            string? currencyName = null, string paidLabel = "المدفوع", string remainingLabel = "المتبقي")
        {
            var doc = BuildInvoiceDocument(
                ReportExporter.A4PortraitWidthDip, ReportExporter.A4PortraitHeightDip - ReportExporter.FooterHeightDip,
                company, title, number, date, partyLabel, partyName, warehouseName, paymentMethod, status, notes,
                lines, subtotal, discount, tax, grandTotal, paid, remaining, currencyName, paidLabel, remainingLabel);

            var safeNum = string.IsNullOrWhiteSpace(number) ? "Draft" : number.Replace("/", "-").Replace("\\", "-");
            return ReportExporter.RenderFlowDocumentToPdfFile(doc, $"{filePrefix}_{safeNum}", company, landscape: false);
        }

        public static string? ExportInvoiceExcel(
            CompanySetting? company, string title, string filePrefix, string number, DateTime date,
            string partyLabel, string partyName, string warehouseName, string paymentMethod, string status,
            IReadOnlyList<PrintableInvoiceLine> lines,
            decimal subtotal, decimal discount, decimal tax, decimal grandTotal, decimal paid, decimal remaining)
        {
            var cols = new List<ExportColumn>
            {
                new() { Header = "م", Weight = 0.5 },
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

        // ==================== فاتورة المبيعات بالتصميم التجاري الكلاسيكي المطابق (A4 + PDF) ====================

        private static readonly Brush ClassicBluePrice = new SolidColorBrush(Color.FromRgb(0, 51, 170));
        private static readonly Brush ClassicRedAmount = new SolidColorBrush(Color.FromRgb(165, 0, 0));
        private static readonly Brush ClassicTableHeaderBg = new SolidColorBrush(Color.FromRgb(217, 230, 242));
        private static readonly Brush ClassicWatermarkFg = new SolidColorBrush(Color.FromRgb(115, 115, 115));
        private static readonly double[] SalesColWeights = { 0.95, 2.65, 0.95, 0.72, 0.65, 0.45, 1.15, 0.95, 1.00 };

        private static string FmtQty(decimal v)
        {
            if (v == Math.Truncate(v)) return ReportExporter.Ltr(((long)v).ToString(CultureInfo.InvariantCulture));
            var s = v.ToString("0.###", CultureInfo.InvariantCulture);
            if (s.StartsWith("0.", StringComparison.Ordinal)) s = s[1..];
            else if (s.StartsWith("-0.", StringComparison.Ordinal)) s = "-" + s[2..];
            return ReportExporter.Ltr(s);
        }

        private static readonly CultureInfo EnUs = CultureInfo.GetCultureInfo("en-US");

        private static void ApplyEuropeanDigits(DependencyObject target)
        {
            NumberSubstitution.SetCultureSource(target, NumberCultureSource.Override);
            NumberSubstitution.SetCultureOverride(target, EnUs);
            NumberSubstitution.SetSubstitution(target, NumberSubstitutionMethod.European);
        }

        private static string ResolveCurrencyCode(string? currencyDisplay)
        {
            if (string.IsNullOrWhiteSpace(currencyDisplay)) return "YER";
            var idx = currencyDisplay.IndexOf('-');
            var code = (idx > 0 ? currencyDisplay[..idx] : currencyDisplay).Trim();
            return string.IsNullOrWhiteSpace(code) ? "YER" : code;
        }

        private static TableCell ClassicGridCell(
            string text,
            int colIndex,
            int colCount,
            bool isHeader = false,
            bool bold = true,
            TextAlignment align = TextAlignment.Center,
            Brush? fg = null,
            Brush? bg = null,
            bool ltrFlow = false)
        {
            var p = new Paragraph(new Run(text))
            {
                Margin = new Thickness(0),
                FlowDirection = ltrFlow ? FlowDirection.LeftToRight : FlowDirection.RightToLeft,
                TextAlignment = align,
                FontFamily = new FontFamily("Arial"),
                FontSize = isHeader ? 9.8 : 9.6,
                FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
                Foreground = fg ?? Brushes.Black
            };
            // في RTL: Left = الحد الأيمن، Right = الحد الأيسر. نرسم حداً أيسر 0.85 لكل عمود عدا الأخير لتفادي التضاعف.
            double leftEdge = 0;
            double rightEdge = colIndex < colCount - 1 ? 0.85 : 0;
            double topEdge = isHeader ? 0.85 : 0;
            double bottomEdge = 0.85;

            return new TableCell(p)
            {
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(leftEdge, topEdge, rightEdge, bottomEdge),
                Padding = isHeader ? new Thickness(4, 4, 4, 4) : new Thickness(4, 3, 4, 3),
                Background = bg ?? (isHeader ? ClassicTableHeaderBg : Brushes.White)
            };
        }

        private static FlowDocument BuildSalesInvoiceDocument(
            double pageWidth,
            double contentHeight,
            CompanySetting? company,
            string title,
            string number,
            DateTime date,
            string customerName,
            string warehouseName,
            string paymentMethod,
            string status,
            string? notes,
            IReadOnlyList<PrintableInvoiceLine> lines,
            decimal subtotal,
            decimal discount,
            decimal tax,
            decimal grandTotal,
            decimal previousBalance,
            decimal netBalance,
            string? currencyDisplay = null)
        {
            const double padX = 22;
            const double padTop = 10;
            const double padBottom = 8;
            var innerWidth = Math.Max(300, pageWidth - padX * 2);
            var arial = new FontFamily("Arial");
            var currCode = ResolveCurrencyCode(currencyDisplay);

            var doc = new FlowDocument
            {
                FlowDirection = FlowDirection.RightToLeft,
                FontFamily = arial,
                FontSize = 10,
                PageWidth = pageWidth,
                PageHeight = contentHeight,
                ColumnWidth = pageWidth,
                PagePadding = new Thickness(padX, padTop, padX, padBottom),
                Background = Brushes.White
            };
            ApplyEuropeanDigits(doc);

            // ==================== 1) مربع الترويسة العلوي بزوايا دائرية وإطار أسود ====================
            var headerGrid = new Grid
            {
                FlowDirection = FlowDirection.RightToLeft,
                Margin = new Thickness(12, 8, 12, 8),
                MinHeight = 76
            };
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.45, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.10, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.45, GridUnitType.Star) });

            // عمود 0 (يمين في RTL): اسم المنشأة والنشاط
            var rightHeader = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
            var compName = ReportExporter.ResolveCompanyName(company);
            if (company == null || company.ShowCompanyInHeader)
            {
                rightHeader.Children.Add(new TextBlock
                {
                    Text = compName,
                    FontFamily = arial,
                    FontSize = 11.8,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.Black,
                    TextWrapping = TextWrapping.Wrap
                });

                if (!string.IsNullOrWhiteSpace(company?.TradeName) &&
                    !string.Equals(company.TradeName.Trim(), compName, StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var line in company.TradeName.Split(new[] { '\r', '\n', '|' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        rightHeader.Children.Add(new TextBlock
                        {
                            Text = line.Trim(),
                            FontFamily = arial,
                            FontSize = 10.6,
                            FontWeight = FontWeights.Bold,
                            Foreground = Brushes.Black,
                            Margin = new Thickness(0, 5, 0, 0),
                            TextWrapping = TextWrapping.Wrap
                        });
                    }
                }

                if (!string.IsNullOrWhiteSpace(company?.TaxNumber))
                {
                    rightHeader.Children.Add(new TextBlock
                    {
                        Text = "الرقم الضريبي : " + ReportExporter.Ltr(company.TaxNumber.Trim()),
                        FontFamily = arial,
                        FontSize = 9.8,
                        FontWeight = FontWeights.Bold,
                        Foreground = Brushes.Black,
                        Margin = new Thickness(0, 4, 0, 0)
                    });
                }
            }
            Grid.SetColumn(rightHeader, 0);
            headerGrid.Children.Add(rightHeader);

            // عمود 1 (وسط): الشعار (إن وجد) + عنوان "فاتورة المبيعات" في الأسفل
            var centerHeader = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom
            };
            var logo = ReportExporter.TryLoadLogo(company, 38);
            if (logo != null)
            {
                logo.HorizontalAlignment = HorizontalAlignment.Center;
                logo.Margin = new Thickness(0, 0, 0, 4);
                centerHeader.Children.Add(logo);
            }
            centerHeader.Children.Add(new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(title) ? "فاتورة المبيعات" : title,
                FontFamily = arial,
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.Black,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 2, 0, 0)
            });
            Grid.SetColumn(centerHeader, 1);
            headerGrid.Children.Add(centerHeader);

            // عمود 2 (يسار في RTL): العنوان وأرقام الهواتف
            var leftHeader = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            if (!string.IsNullOrWhiteSpace(company?.Address))
            {
                foreach (var addrLine in company.Address.Split(new[] { '\r', '\n', '|' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    leftHeader.Children.Add(new TextBlock
                    {
                        Text = addrLine.Trim(),
                        FontFamily = arial,
                        FontSize = 10.6,
                        FontWeight = FontWeights.Bold,
                        Foreground = Brushes.Black,
                        TextAlignment = TextAlignment.Right,
                        Margin = new Thickness(0, 0, 0, 4),
                        TextWrapping = TextWrapping.Wrap
                    });
                }
            }
            var phones = new[] { company?.Phone?.Trim(), company?.Mobile?.Trim() }
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Distinct()
                .ToList();
            foreach (var ph in phones)
            {
                leftHeader.Children.Add(new TextBlock
                {
                    Text = ph!,
                    FlowDirection = FlowDirection.LeftToRight,
                    FontFamily = arial,
                    FontSize = 10.2,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.Black,
                    TextAlignment = TextAlignment.Left,
                    Margin = new Thickness(0, 2, 0, 0)
                });
            }
            if (!string.IsNullOrWhiteSpace(company?.Email))
            {
                leftHeader.Children.Add(new TextBlock
                {
                    Text = company.Email.Trim(),
                    FlowDirection = FlowDirection.LeftToRight,
                    FontFamily = arial,
                    FontSize = 9.2,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.Black,
                    TextAlignment = TextAlignment.Left,
                    Margin = new Thickness(0, 2, 0, 0)
                });
            }
            Grid.SetColumn(leftHeader, 2);
            headerGrid.Children.Add(leftHeader);

            var topHeaderBox = new Border
            {
                Width = innerWidth,
                Background = Brushes.White,
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(1.3),
                CornerRadius = new CornerRadius(9),
                Child = headerGrid
            };
            doc.Blocks.Add(new BlockUIContainer(topHeaderBox) { Margin = new Thickness(0, 0, 0, 5) });

            // ==================== 2) شريط بيانات الفاتورة (الجزء العلوي من الإطار الرئيسي) ====================
            var metaContainer = new Grid
            {
                FlowDirection = FlowDirection.RightToLeft,
                Margin = new Thickness(8, 6, 8, 5)
            };
            metaContainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            metaContainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            metaContainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // الصف الأول: رقم الفاتورة + نوع الفاتورة (يمين) | التاريخ (وسط) | العملة (يسار)
            var metaRow1 = new Grid { FlowDirection = FlowDirection.RightToLeft };
            metaRow1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.9, GridUnitType.Star) });
            metaRow1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
            metaRow1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.9, GridUnitType.Star) });

            var r1Right = new StackPanel { Orientation = Orientation.Horizontal };
            r1Right.Children.Add(new TextBlock
            {
                Text = $"رقم الفاتورة : {ReportExporter.Ltr(string.IsNullOrWhiteSpace(number) ? "-" : number)}",
                FontFamily = arial, FontSize = 10.2, FontWeight = FontWeights.Bold, Foreground = Brushes.Black,
                Margin = new Thickness(0, 0, 28, 0)
            });
            r1Right.Children.Add(new TextBlock
            {
                Text = $"نوع الفاتورة : {paymentMethod}",
                FontFamily = arial, FontSize = 10.2, FontWeight = FontWeights.Bold, Foreground = Brushes.Black
            });
            Grid.SetColumn(r1Right, 0);
            metaRow1.Children.Add(r1Right);

            var r1Center = new TextBlock
            {
                Text = $"التاريخ : {ReportExporter.Ltr(date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture))}",
                FontFamily = arial, FontSize = 10.2, FontWeight = FontWeights.Bold, Foreground = Brushes.Black,
                TextAlignment = TextAlignment.Center
            };
            Grid.SetColumn(r1Center, 1);
            metaRow1.Children.Add(r1Center);

            var r1Left = new TextBlock
            {
                Text = $"العملة : {ReportExporter.Ltr(currCode)}",
                FontFamily = arial, FontSize = 10.2, FontWeight = FontWeights.Bold, Foreground = Brushes.Black,
                TextAlignment = TextAlignment.Left,
                Margin = new Thickness(0, 0, 14, 0)
            };
            Grid.SetColumn(r1Left, 2);
            metaRow1.Children.Add(r1Left);

            Grid.SetRow(metaRow1, 0);
            metaContainer.Children.Add(metaRow1);

            // الصف الثاني: اسم العميل (يمين) + علامة مائلة خفيفة "نـســــــخـة" / "مـســــــودة" في الفراغ بين التاريخ والعملة
            var metaRow2 = new Grid { FlowDirection = FlowDirection.RightToLeft, Margin = new Thickness(0, 4, 0, 2) };
            metaRow2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.0, GridUnitType.Star) });
            metaRow2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
            metaRow2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.8, GridUnitType.Star) });

            var custTb = new TextBlock
            {
                Text = $"اسم العميل : {customerName}",
                FontFamily = arial, FontSize = 10.2, FontWeight = FontWeights.Bold, Foreground = Brushes.Black,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(custTb, 0);
            metaRow2.Children.Add(custTb);

            bool isPosted = status.Contains("معتمد") || (status.Contains("مرحل") && !status.Contains("غير"));
            var watermarkText = isPosted ? "نـســــــخـة" : "مـســــــودة";
            var wm = new TextBlock
            {
                Text = watermarkText,
                FontFamily = arial,
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = ClassicWatermarkFg,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, -1, 0, -1),
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new RotateTransform(14)
            };
            Grid.SetColumn(wm, 1);
            metaRow2.Children.Add(wm);

            Grid.SetRow(metaRow2, 1);
            metaContainer.Children.Add(metaRow2);

            // الصف الثالث: البيان
            var statementText = string.IsNullOrWhiteSpace(notes) ? "عليكم فاتورة مبيعات" : notes.Trim();
            var statementTb = new TextBlock
            {
                Text = $"البيان : {statementText}",
                FontFamily = arial, FontSize = 10.0, FontWeight = FontWeights.Bold, Foreground = Brushes.Black,
                Margin = new Thickness(0, 2, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetRow(statementTb, 2);
            metaContainer.Children.Add(statementTb);

            var metaOuterBox = new Border
            {
                Width = innerWidth,
                Background = Brushes.White,
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(1, 1, 1, 0),
                Child = metaContainer
            };
            doc.Blocks.Add(new BlockUIContainer(metaOuterBox) { Margin = new Thickness(0) });

            // ==================== 3) جدول الأصناف (9 أعمدة مطابقة 100% من اليمين إلى اليسار) ====================
            var table = new Table
            {
                CellSpacing = 0,
                Margin = new Thickness(0),
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(1, 0, 1, 0)
            };
            foreach (var w in SalesColWeights)
                table.Columns.Add(new TableColumn { Width = new GridLength(w, GridUnitType.Star) });

            var rg = new TableRowGroup();
            var headers = new[] { "رقم الصنف", "اسم الصنف", "المخزن", "الوحدة", "الكمية", "التاكيد", "ملاحظة", "السعر", "الإجمالي" };
            var hr = new TableRow();
            for (int c = 0; c < headers.Length; c++)
                hr.Cells.Add(ClassicGridCell(headers[c], c, headers.Length, isHeader: true));
            rg.Rows.Add(hr);

            for (int i = 0; i < lines.Count; i++)
            {
                var l = lines[i];
                var code = string.IsNullOrWhiteSpace(l.ItemCode) ? (i + 1).ToString("D3") : l.ItemCode;
                var wh = string.IsNullOrWhiteSpace(l.WarehouseName) ? warehouseName : l.WarehouseName;
                var row = new TableRow();
                row.Cells.Add(ClassicGridCell(code, 0, 9, align: TextAlignment.Center, ltrFlow: true));
                // في WPF RTL: TextAlignment.Left تعني البداية البصرية (اليمين)
                row.Cells.Add(ClassicGridCell(l.ItemName, 1, 9, align: TextAlignment.Left));
                row.Cells.Add(ClassicGridCell(wh, 2, 9, align: TextAlignment.Center));
                row.Cells.Add(ClassicGridCell(l.UnitName, 3, 9, align: TextAlignment.Center));
                row.Cells.Add(ClassicGridCell(FmtQty(l.Quantity), 4, 9, align: TextAlignment.Center, ltrFlow: true));
                row.Cells.Add(ClassicGridCell(string.Empty, 5, 9, align: TextAlignment.Center));
                row.Cells.Add(ClassicGridCell(l.Note ?? string.Empty, 6, 9, align: TextAlignment.Center, bold: false));
                row.Cells.Add(ClassicGridCell(Fmt(l.UnitPrice), 7, 9, align: TextAlignment.Center, fg: ClassicBluePrice, ltrFlow: true));
                row.Cells.Add(ClassicGridCell(Fmt(l.LineTotal), 8, 9, align: TextAlignment.Center, fg: Brushes.Black, ltrFlow: true));
                rg.Rows.Add(row);
            }
            table.RowGroups.Add(rg);
            doc.Blocks.Add(table);

            // ==================== 4) الإجماليات والتفقيط والرصيد السابق والصافي (الجزء السفلي من الإطار الرئيسي) ====================
            var footerStack = new StackPanel();

            // شبكة محاذية تماماً لنفس أعمدة الجدول الـ 9
            var totalsGrid = new Grid { FlowDirection = FlowDirection.RightToLeft, Margin = new Thickness(0, 4, 0, 6) };
            foreach (var w in SalesColWeights)
                totalsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) });

            totalsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // صف الإجمالي + اجمالي الكمية
            totalsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // صف الخصم
            if (tax > 0)
                totalsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // صف الضريبة إن وجدت
            totalsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // صف التفقيط والإجمالي النهائي

            // اجمالي الكمية + المربع المؤطر مباشرة تحت عمود الكمية (عمود 4)
            var qtyLabel = new TextBlock
            {
                Text = "اجمالي الكمية",
                FontFamily = arial, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Brushes.Black,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 0, 6, 0)
            };
            Grid.SetRow(qtyLabel, 0);
            Grid.SetColumn(qtyLabel, 2);
            Grid.SetColumnSpan(qtyLabel, 2);
            totalsGrid.Children.Add(qtyLabel);

            var qtyBox = new Border
            {
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(0.95),
                Background = Brushes.White,
                Padding = new Thickness(3, 2, 3, 2),
                Margin = new Thickness(2, 0, 2, 0),
                Child = new TextBlock
                {
                    Text = FmtQty(lines.Sum(l => l.Quantity)),
                    FontFamily = arial, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Brushes.Black,
                    TextAlignment = TextAlignment.Center
                }
            };
            Grid.SetRow(qtyBox, 0);
            Grid.SetColumn(qtyBox, 4);
            totalsGrid.Children.Add(qtyBox);

            // صفوف الإجمالي والخصم (والضريبة إن وجدت) باللون الأحمر الداكن
            void AddSummaryLine(int rowIdx, string lbl, decimal amountVal)
            {
                var lb = new TextBlock
                {
                    Text = lbl,
                    FontFamily = arial, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Brushes.Black,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(6, 2, 6, 2)
                };
                Grid.SetRow(lb, rowIdx);
                Grid.SetColumn(lb, 6);
                Grid.SetColumnSpan(lb, 2);
                totalsGrid.Children.Add(lb);

                var vl = new TextBlock
                {
                    Text = Fmt(amountVal),
                    FontFamily = arial, FontSize = 10.2, FontWeight = FontWeights.Bold, Foreground = ClassicRedAmount,
                    TextAlignment = TextAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(2, 2, 2, 2)
                };
                Grid.SetRow(vl, rowIdx);
                Grid.SetColumn(vl, 8);
                totalsGrid.Children.Add(vl);
            }

            AddSummaryLine(0, "الإجمالي :", subtotal);
            AddSummaryLine(1, "الخصم :", discount);
            int tafqeetRow = 2;
            if (tax > 0)
            {
                AddSummaryLine(2, "الضريبة :", tax);
                tafqeetRow = 3;
            }

            // صف التفقيط العربي (أحمر داكن محاذي بجانب الفاصل العمودي مباشرةً) + الخط العمودي الفاصل + الإجمالي النهائي (أحمر داكن)
            var tafqeetText = ArabicNumberToWords.ToPlainArabicCurrency(grandTotal, currencyDisplay);
            var tafqeetBorder = new Border
            {
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(0, 0, 0, 0),
                Padding = new Thickness(6, 6, 10, 4),
                Child = new TextBlock
                {
                    Text = tafqeetText,
                    FontFamily = arial, FontSize = 10.2, FontWeight = FontWeights.Bold, Foreground = ClassicRedAmount,
                    // في WPF RTL: TextAlignment.Right يحاذي النص إلى اليسار البصري ملاصقاً للفاصل العمودي بجانب الرقم
                    TextAlignment = TextAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap
                }
            };
            Grid.SetRow(tafqeetBorder, tafqeetRow);
            Grid.SetColumn(tafqeetBorder, 1);
            Grid.SetColumnSpan(tafqeetBorder, 7);
            totalsGrid.Children.Add(tafqeetBorder);

            // مربع الإجمالي النهائي (في RTL: حد علوي 0.85 + حد أيمن عمودي فاصل 0.90 = Left)
            var finalAmountBorder = new Border
            {
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(0.9, 0.85, 0, 0),
                Padding = new Thickness(3, 6, 3, 4),
                Margin = new Thickness(0, 2, 0, 0),
                Child = new TextBlock
                {
                    Text = Fmt(grandTotal),
                    FontFamily = arial, FontSize = 10.4, FontWeight = FontWeights.Bold, Foreground = ClassicRedAmount,
                    TextAlignment = TextAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            Grid.SetRow(finalAmountBorder, tafqeetRow);
            Grid.SetColumn(finalAmountBorder, 8);
            totalsGrid.Children.Add(finalAmountBorder);

            footerStack.Children.Add(totalsGrid);

            // شريط الرصيد السابق + الصافي (مفصول بخط أفقي أسود بعرض الإطار كاملاً)
            var balGrid = new Grid { FlowDirection = FlowDirection.RightToLeft, Margin = new Thickness(10, 5, 10, 5) };
            balGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
            balGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
            balGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            balGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
            balGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.2, GridUnitType.Star) });

            void AddBalCell(int col, string text, Brush fg, TextAlignment align = TextAlignment.Center)
            {
                var tb = new TextBlock
                {
                    Text = text,
                    FontFamily = arial, FontSize = 10.2, FontWeight = FontWeights.Bold, Foreground = fg,
                    TextAlignment = align, VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(tb, col);
                balGrid.Children.Add(tb);
            }

            AddBalCell(0, "الرصيد السابق", Brushes.Black, TextAlignment.Left);
            AddBalCell(1, Fmt(previousBalance), ClassicRedAmount, TextAlignment.Center);
            AddBalCell(2, "الصافي", Brushes.Black, TextAlignment.Center);
            AddBalCell(3, Fmt(netBalance), ClassicRedAmount, TextAlignment.Center);

            var balBand = new Border
            {
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(0, 0.9, 0, 0),
                Child = balGrid
            };
            footerStack.Children.Add(balBand);

            var bottomOuterBox = new Border
            {
                Width = innerWidth,
                Background = Brushes.White,
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(1, 0, 1, 1),
                Child = footerStack
            };
            doc.Blocks.Add(new BlockUIContainer(bottomOuterBox) { Margin = new Thickness(0) });

            // ==================== 5) شريط التوقيعات الـ 6 أسفل الإطار الرئيسي مباشرة ====================
            var sigGrid = new Grid { Width = innerWidth, FlowDirection = FlowDirection.RightToLeft, Margin = new Thickness(0, 7, 0, 0) };
            var sigLabels = new[] { "العميل", "المحاسب", "مندوب المبيعات", "المخازن", "مدير الحسابات", "مدير المبيعات" };
            for (int i = 0; i < sigLabels.Length; i++)
            {
                sigGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var tb = new TextBlock
                {
                    Text = sigLabels[i],
                    FontFamily = arial,
                    FontSize = 10.2,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.Black,
                    TextAlignment = TextAlignment.Center
                };
                Grid.SetColumn(tb, i);
                sigGrid.Children.Add(tb);
            }
            doc.Blocks.Add(new BlockUIContainer(sigGrid) { Margin = new Thickness(0) });

            return doc;
        }

        /// <summary>تذييل مطابق للفاتورة التجارية (خط أسود فاصل | تاريخ التقرير يميناً | رقم الصفحة وسطاً | طبع بواسطة يساراً)</summary>
        private sealed class ClassicInvoiceFooterPaginator : DocumentPaginator
        {
            private const double MarginX = 22;
            private const double ClassicFooterHeight = 38;
            private readonly DocumentPaginator _inner;
            private readonly Size _fullPageSize;
            private readonly string _printedBy;
            private readonly string _reportDateStamp;

            public ClassicInvoiceFooterPaginator(DocumentPaginator inner, Size fullPageSize, string printedBy, DateTime now)
            {
                _inner = inner;
                _fullPageSize = fullPageSize;
                _printedBy = printedBy;
                _reportDateStamp = now.ToString("dd/MM/yyyy hh:mm:ss tt", CultureInfo.InvariantCulture);
                _inner.PageSize = new Size(fullPageSize.Width, Math.Max(200, fullPageSize.Height - ClassicFooterHeight));
            }

            public override bool IsPageCountValid => _inner.IsPageCountValid;
            public override int PageCount => _inner.PageCount;
            public override Size PageSize
            {
                get => _fullPageSize;
                set => _inner.PageSize = new Size(value.Width, Math.Max(200, value.Height - ClassicFooterHeight));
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
                    double yLine = _fullPageSize.Height - ClassicFooterHeight + 4;
                    double yText = yLine + 6;
                    dc.DrawLine(new Pen(Brushes.Black, 0.95), new Point(MarginX, yLine), new Point(_fullPageSize.Width - MarginX, yLine));

                    var tf = new Typeface(new FontFamily("Arial"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
                    var numSub = new NumberSubstitution(NumberCultureSource.Override, EnUs, NumberSubstitutionMethod.European);
                    const double ppd = 1.0;

                    // يمين: تاريخ التقرير (أرقام غربية متطابقة مع المرجع)
                    var rightFt = new FormattedText(
                        $"تاريخ التقرير : {ReportExporter.Ltr(_reportDateStamp)}",
                        EnUs, FlowDirection.RightToLeft, tf, 9.6, Brushes.Black, numSub, ppd);
                    dc.DrawText(rightFt, new Point(_fullPageSize.Width - MarginX, yText));

                    // وسط: 1 / 1
                    int total = Math.Max(1, _inner.PageCount);
                    var centerFt = new FormattedText(
                        $"{pageNumber + 1} / {total}",
                        EnUs, FlowDirection.LeftToRight, tf, 9.6, Brushes.Black, numSub, ppd);
                    dc.DrawText(centerFt, new Point((_fullPageSize.Width - centerFt.Width) / 2.0, yText));

                    // يسار: طبع بواسطة
                    var leftFt = new FormattedText(
                        $"طبع بواسطة : {_printedBy}",
                        EnUs, FlowDirection.RightToLeft, tf, 9.6, Brushes.Black, numSub, ppd);
                    dc.DrawText(leftFt, new Point(MarginX + leftFt.Width + 60, yText));
                }
                container.Children.Add(footer);

                return new DocumentPage(container, _fullPageSize, new Rect(_fullPageSize), new Rect(_fullPageSize));
            }
        }

        public static bool PrintSalesInvoiceA4(
            CompanySetting? company, string title, string number, DateTime date,
            string customerName, string warehouseName, string paymentMethod, string status, string? notes,
            IReadOnlyList<PrintableInvoiceLine> lines,
            decimal subtotal, decimal discount, decimal tax, decimal grandTotal,
            decimal previousBalance, decimal netBalance,
            string? currencyDisplay = null, string? printedBy = null)
        {
            var dlg = new PrintDialog();
            if (dlg.ShowDialog() != true) return false;

            const double footerH = 38;
            var doc = BuildSalesInvoiceDocument(
                dlg.PrintableAreaWidth, Math.Max(200, dlg.PrintableAreaHeight - footerH),
                company, title, number, date, customerName, warehouseName, paymentMethod, status, notes,
                lines, subtotal, discount, tax, grandTotal, previousBalance, netBalance, currencyDisplay);

            var inner = ((IDocumentPaginatorSource)doc).DocumentPaginator;
            inner.PageSize = new Size(dlg.PrintableAreaWidth, Math.Max(200, dlg.PrintableAreaHeight - footerH));
            inner.ComputePageCount();

            var user = ReportExporter.ResolveUserName(printedBy);
            var wrapped = new ClassicInvoiceFooterPaginator(inner, new Size(dlg.PrintableAreaWidth, dlg.PrintableAreaHeight), user, DateTime.Now);
            dlg.PrintDocument(wrapped, $"{title} - {number}");
            return true;
        }

        public static string? ExportSalesInvoicePdf(
            CompanySetting? company, string title, string number, DateTime date,
            string customerName, string warehouseName, string paymentMethod, string status, string? notes,
            IReadOnlyList<PrintableInvoiceLine> lines,
            decimal subtotal, decimal discount, decimal tax, decimal grandTotal,
            decimal previousBalance, decimal netBalance,
            string? currencyDisplay = null, string? printedBy = null)
        {
            var safeNum = string.IsNullOrWhiteSpace(number) ? "Draft" : number.Replace("/", "-").Replace("\\", "-");
            var dlg = new SaveFileDialog
            {
                Filter = "ملف PDF (*.pdf)|*.pdf",
                FileName = $"فاتورة_مبيعات_{safeNum}_{DateTime.Now:yyyyMMdd_HHmm}.pdf",
                Title = "تصدير فاتورة المبيعات إلى PDF"
            };
            if (dlg.ShowDialog() != true) return null;

            ExportSalesInvoicePdfToPath(
                dlg.FileName, company, title, number, date, customerName, warehouseName, paymentMethod, status, notes,
                lines, subtotal, discount, tax, grandTotal, previousBalance, netBalance, currencyDisplay, printedBy);
            return dlg.FileName;
        }

        public static void ExportSalesInvoicePdfToPath(
            string filePath,
            CompanySetting? company, string title, string number, DateTime date,
            string customerName, string warehouseName, string paymentMethod, string status, string? notes,
            IReadOnlyList<PrintableInvoiceLine> lines,
            decimal subtotal, decimal discount, decimal tax, decimal grandTotal,
            decimal previousBalance, decimal netBalance,
            string? currencyDisplay = null, string? printedBy = null, DateTime? printTime = null)
        {
            const double footerH = 38;
            double pageW = ReportExporter.A4PortraitWidthDip;
            double pageH = ReportExporter.A4PortraitHeightDip;
            const double dpi = 192.0;
            int pxW = (int)Math.Round(pageW * dpi / 96.0);
            int pxH = (int)Math.Round(pageH * dpi / 96.0);

            var doc = BuildSalesInvoiceDocument(
                pageW, pageH - footerH,
                company, title, number, date, customerName, warehouseName, paymentMethod, status, notes,
                lines, subtotal, discount, tax, grandTotal, previousBalance, netBalance, currencyDisplay);

            var inner = ((IDocumentPaginatorSource)doc).DocumentPaginator;
            inner.PageSize = new Size(pageW, pageH - footerH);
            inner.ComputePageCount();

            var user = ReportExporter.ResolveUserName(printedBy);
            var wrapped = new ClassicInvoiceFooterPaginator(inner, new Size(pageW, pageH), user, printTime ?? DateTime.Now);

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

            ReportExporter.WritePdfFromJpegs(filePath, jpegPages, pxW, pxH, landscape: false);
        }

        // ==================== سندات القبض والصرف (مع التفقيط العربي) ====================

        private static FlowDocument BuildVoucherDocument(
            double pageWidth, double contentHeight, CompanySetting? company,
            string title, string number, DateTime date, string status,
            string partyName, string cashBoxName, string paymentMethod, decimal amount, string currencyName,
            string? receiverName, string? description, string? remarks)
        {
            var innerWidth = Math.Max(300, pageWidth - 64);
            var doc = CreateBaseDocument(pageWidth, contentHeight, company, title, number, date, status, currencyName);

            var tafqeet = ArabicNumberToWords.ToArabicCurrency(amount, currencyName);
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
                        new TextBlock { Text = "مبلغ السند", FontSize = 10, Foreground = BorderMed, TextAlignment = TextAlignment.Center },
                        new TextBlock { Text = $"{Fmt(amount)}   {currencyName}", FontSize = 21, FontWeight = FontWeights.Bold, Foreground = GoldAccent, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 2, 0, 4) },
                        new TextBlock { Text = tafqeet, FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap }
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
                r.Cells.Add(CleanCell(lbl, bold: true, align: TextAlignment.Right, bg: SoftSlateBg, fg: NavyDark));
                r.Cells.Add(CleanCell(val, bold: false, align: TextAlignment.Right, bg: Brushes.White));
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

            AddSignatures(doc, innerWidth, "أمين الصندوق", "المحاسب", "توقيع المستلم");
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
            var doc = BuildVoucherDocument(ReportExporter.A4PortraitWidthDip, ReportExporter.A4PortraitHeightDip - ReportExporter.FooterHeightDip,
                company, title, number, date, status, partyName, cashBoxName, paymentMethod, amount, currencyName, receiverName, description, remarks);
            var safeNum = string.IsNullOrWhiteSpace(number) ? "Draft" : number.Replace("/", "-").Replace("\\", "-");
            return ReportExporter.RenderFlowDocumentToPdfFile(doc, $"Voucher_{safeNum}", company, landscape: false);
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
                new[] { "المبلغ كتابةً", ArabicNumberToWords.ToArabicCurrency(amount, currencyName) },
                new[] { "الصندوق / البنك", cashBoxName },
                new[] { "طريقة الدفع", paymentMethod },
                new[] { "المستلم / المسلّم", receiverName ?? "-" },
                new[] { "البيان", description ?? "-" },
                new[] { "ملاحظات", remarks ?? "-" }
            };
            var safeNum = string.IsNullOrWhiteSpace(number) ? "Draft" : number.Replace("/", "-").Replace("\\", "-");
            return ReportExporter.ExportToExcel($"{title} - {number}", $"Voucher_{safeNum}", cols, rows, null, $"التاريخ: {date:yyyy/MM/dd}", company);
        }

        // ==================== قيد اليومية (بتسطير محاسبي مزدوج) ====================

        private static FlowDocument BuildJournalDocument(
            double pageWidth, double contentHeight, CompanySetting? company,
            string number, DateTime date, string? reference, string? description, string status,
            IReadOnlyList<PrintableJournalLine> lines, decimal totalDebit, decimal totalCredit)
        {
            var innerWidth = Math.Max(300, pageWidth - 64);
            var doc = CreateBaseDocument(pageWidth, contentHeight, company, "قيد يومية محاسبي", number, date, status);

            if (!string.IsNullOrWhiteSpace(reference) || !string.IsNullOrWhiteSpace(description))
            {
                var st = new StackPanel();
                if (!string.IsNullOrWhiteSpace(reference))
                    st.Children.Add(new TextBlock { Text = "المرجع: " + reference.Trim(), FontSize = 9.8, FontWeight = FontWeights.SemiBold, Foreground = NavyMid });
                if (!string.IsNullOrWhiteSpace(description))
                    st.Children.Add(new TextBlock { Text = "البيان: " + description.Trim(), FontSize = 9.8, Foreground = TextPrimary, Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap });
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
            foreach (var h in new[] { "م", "رقم الحساب", "اسم الحساب", "مدين", "دائن", "البيان" })
                hr.Cells.Add(CleanCell(h, bold: true, bg: NavyDark, fg: Brushes.White, border: new Thickness(0, 0, 0, 2), borderBrush: GoldAccent));
            rg.Rows.Add(hr);

            for (int i = 0; i < lines.Count; i++)
            {
                var l = lines[i];
                var bg = i % 2 == 1 ? SoftSlateBg : Brushes.White;
                var r = new TableRow();
                r.Cells.Add(CleanCell((i + 1).ToString(), bg: bg));
                r.Cells.Add(CleanCell(l.AccountNumber, bg: bg));
                r.Cells.Add(CleanCell(l.AccountName, bold: true, align: TextAlignment.Right, bg: bg));
                r.Cells.Add(CleanCell(l.Debit > 0 ? Fmt(l.Debit) : "-", bold: l.Debit > 0, bg: bg));
                r.Cells.Add(CleanCell(l.Credit > 0 ? Fmt(l.Credit) : "-", bold: l.Credit > 0, bg: bg));
                r.Cells.Add(CleanCell(l.Description, align: TextAlignment.Right, bg: bg));
                rg.Rows.Add(r);
            }

            var sumBorder = new Thickness(0, 1.8, 0, 2.5);
            var tr = new TableRow();
            tr.Cells.Add(CleanCell("", bg: SummaryBg, fg: NavyDark, border: sumBorder, borderBrush: NavyDark));
            tr.Cells.Add(CleanCell("", bg: SummaryBg, fg: NavyDark, border: sumBorder, borderBrush: NavyDark));
            tr.Cells.Add(CleanCell("الإجمالي", bold: true, bg: SummaryBg, fg: NavyDark, border: sumBorder, borderBrush: NavyDark));
            tr.Cells.Add(CleanCell(Fmt(totalDebit), bold: true, bg: SummaryBg, fg: NavyDark, border: sumBorder, borderBrush: NavyDark));
            tr.Cells.Add(CleanCell(Fmt(totalCredit), bold: true, bg: SummaryBg, fg: NavyDark, border: sumBorder, borderBrush: NavyDark));
            tr.Cells.Add(CleanCell(totalDebit == totalCredit ? "متوازن ✓" : "غير متوازن", bold: true, bg: SummaryBg, fg: totalDebit == totalCredit ? SuccessFg : DangerFg, border: sumBorder, borderBrush: NavyDark));
            rg.Rows.Add(tr);

            var dbl = new TableRow();
            for (int c = 0; c < 6; c++)
                dbl.Cells.Add(new TableCell { BorderBrush = NavyDark, BorderThickness = new Thickness(0, 0, 0, 1.0), Padding = new Thickness(0, 1.5, 0, 0) });
            rg.Rows.Add(dbl);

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
            var doc = BuildJournalDocument(ReportExporter.A4PortraitWidthDip, ReportExporter.A4PortraitHeightDip - ReportExporter.FooterHeightDip,
                company, number, date, reference, description, status, lines, totalDebit, totalCredit);
            var safeNum = string.IsNullOrWhiteSpace(number) ? "Draft" : number.Replace("/", "-").Replace("\\", "-");
            return ReportExporter.RenderFlowDocumentToPdfFile(doc, $"Journal_{safeNum}", company, landscape: false);
        }

        public static string? ExportJournalExcel(
            CompanySetting? company, string number, DateTime date, string? reference, string? description, string status,
            IReadOnlyList<PrintableJournalLine> lines, decimal totalDebit, decimal totalCredit)
        {
            var cols = new List<ExportColumn>
            {
                new() { Header = "م", Weight = 0.5 },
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
