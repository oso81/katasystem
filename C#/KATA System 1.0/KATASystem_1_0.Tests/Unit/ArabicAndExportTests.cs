using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Helpers;

namespace KATASystem_1_0.Tests.Unit
{
    [TestClass]
    public class ArabicAndExportTests
    {
        [TestMethod]
        public void ArabicNumberToWords_ConvertsTypicalInvoiceAmountsAccurately()
        {
            Assert.AreEqual("فقط صفر ريالاً لا غير", ArabicNumberToWords.ToArabicCurrency(0m, "SAR"));
            Assert.AreEqual("فقط مائة ريالاً لا غير", ArabicNumberToWords.ToArabicCurrency(100m, "SAR"));
            Assert.AreEqual("فقط ألف ومئتان وخمسون ريالاً وخمسون هللة لا غير"
                .Replace("ومئتان", "ومائتان"), ArabicNumberToWords.ToArabicCurrency(1250.50m, "SAR"));

            var yer = ArabicNumberToWords.ToArabicCurrency(2500.25m, "YER");
            StringAssert.Contains(yer, "ألفان");
            StringAssert.Contains(yer, "خمسمائة");
            StringAssert.Contains(yer, "ريالاً يمنياً");
            StringAssert.Contains(yer, "خمسة وعشرون فلساً");

            var usd = ArabicNumberToWords.ToArabicCurrency(1_000_000m, "USD");
            Assert.AreEqual("فقط مليون دولاراً لا غير", usd);
        }

        [TestMethod]
        public void QrCodeGenerator_BuildZatcaTlvBase64_EncodesAll5TagsInValidUtf8Tlv()
        {
            const string seller = "شركة كاتا للتجارة";
            const string vat = "310122393500003";
            var ts = new DateTime(2026, 5, 10, 14, 30, 0, DateTimeKind.Utc);
            const decimal total = 1150.00m;
            const decimal tax = 150.00m;

            var b64 = QrCodeGenerator.BuildZatcaTlvBase64(seller, vat, ts, total, tax);
            var raw = Convert.FromBase64String(b64);

            // فك ترميز TLV والتحقق من كل وسم 1..5 وطول البايتات UTF-8 بدقة
            var tags = new Dictionary<byte, string>();
            int pos = 0;
            while (pos < raw.Length)
            {
                byte tag = raw[pos++];
                byte len = raw[pos++];
                Assert.IsTrue(pos + len <= raw.Length, $"Invalid TLV length for tag {tag}");
                tags[tag] = Encoding.UTF8.GetString(raw, pos, len);
                pos += len;
            }

            Assert.AreEqual(5, tags.Count);
            Assert.AreEqual(seller, tags[1]);
            Assert.AreEqual(vat, tags[2]);
            Assert.AreEqual("2026-05-10T14:30:00Z", tags[3]);
            Assert.AreEqual("1150.00", tags[4]);
            Assert.AreEqual("150.00", tags[5]);
        }

        [TestMethod]
        public void QrCodeGenerator_Encode_ProducesValidSquareMatrixWithFinderPatterns()
        {
            var payload = QrCodeGenerator.BuildZatcaTlvBase64(
                "مؤسسة كاتا لتقنية المعلومات", "300000000000003", DateTime.UtcNow, 5750.25m, 750.03m);

            var matrix = QrCodeGenerator.Encode(payload);
            Assert.IsNotNull(matrix);

            int size = matrix.GetLength(0);
            Assert.AreEqual(size, matrix.GetLength(1), "QR matrix must be square.");
            Assert.IsTrue(size >= 21 && (size - 21) % 4 == 0, $"Unexpected QR size {size}");

            // التحقق من وجود أنماط البحث الثلاثة (Finder Patterns 7×7: الإطار الخارجي الأسود والمركز 3×3 الأسود)
            void AssertFinder(int r0, int c0)
            {
                for (int r = 0; r < 7; r++)
                    for (int c = 0; c < 7; c++)
                    {
                        bool expectedDark = r == 0 || r == 6 || c == 0 || c == 6 || (r >= 2 && r <= 4 && c >= 2 && c <= 4);
                        Assert.AreEqual(expectedDark, matrix[r0 + r, c0 + c], $"Finder mismatch at ({r0 + r},{c0 + c})");
                    }
            }

            AssertFinder(0, 0);
            AssertFinder(0, size - 7);
            AssertFinder(size - 7, 0);
        }

        [TestMethod]
        public void ReportExporter_LtrAndFormatPeriod_IsolatesBidiDatesCleanly()
        {
            var period = ReportExporter.FormatPeriod(new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
            StringAssert.Contains(period, "\u20662026/01/01\u2069");
            StringAssert.Contains(period, "\u20662026/12/31\u2069");
        }

        [TestMethod]
        public void ReportExporter_WriteXlsx_ProducesValidOpenXmlRtlWorkbook()
        {
            var path = Path.Combine(Path.GetTempPath(), $"kata_test_report_{Guid.NewGuid():N}.xlsx");
            try
            {
                var cols = new List<ExportColumn>
                {
                    new() { Header = "رقم الحساب", IsNumeric = false, Weight = 1.0 },
                    new() { Header = "اسم الحساب", IsNumeric = false, Weight = 2.0 },
                    new() { Header = "مدين", IsNumeric = true, Weight = 1.2 },
                    new() { Header = "دائن", IsNumeric = true, Weight = 1.2 }
                };
                var rows = new List<IReadOnlyList<string>>
                {
                    new[] { "1101", "الصندوق & الخزينة <الرئيسي>", "1,500.250", "0.000" },
                    new[] { "4101", "إيرادات المبيعات", "0.000", "1,500.250" }
                };
                var summary = new[] { "", "الإجمالي", "1,500.250", "1,500.250" };
                var comp = new CompanySetting { CompanyName = "شركة كاتا التجارية", Use24HourClock = true };

                ReportExporter.WriteXlsx(path, "ميزان المراجعة", "فترة 2026", cols, rows, summary, comp, "admin");

                Assert.IsTrue(File.Exists(path));
                using var zip = ZipFile.OpenRead(path);

                Assert.IsNotNull(zip.GetEntry("[Content_Types].xml"));
                Assert.IsNotNull(zip.GetEntry("_rels/.rels"));
                Assert.IsNotNull(zip.GetEntry("xl/workbook.xml"));
                Assert.IsNotNull(zip.GetEntry("xl/styles.xml"));
                var sheetEntry = zip.GetEntry("xl/worksheets/sheet1.xml");
                Assert.IsNotNull(sheetEntry);

                // تحليل XML للتأكد من صحة الصياغة (لا أخطاء هروب للحروف الخاصة مثل & و < >)
                using var reader = new StreamReader(sheetEntry.Open(), Encoding.UTF8);
                var xmlText = reader.ReadToEnd();
                var xdoc = XDocument.Parse(xmlText);
                Assert.IsNotNull(xdoc.Root);

                StringAssert.Contains(xmlText, "rightToLeft=\"1\"");
                StringAssert.Contains(xmlText, "شركة كاتا التجارية");
                StringAssert.Contains(xmlText, "الصندوق &amp; الخزينة &lt;الرئيسي&gt;");
                StringAssert.Contains(xmlText, "<v>1500.250</v>");
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [TestMethod]
        public void DocumentPrinter_ExportSalesInvoicePdfToPath_RendersValidClassicInvoicePdf()
        {
            var path = Path.Combine(Path.GetTempPath(), $"kata_sales_invoice_{Guid.NewGuid():N}.pdf");
            Exception? staError = null;
            var t = new Thread(() =>
            {
                try
                {
                    var comp = new CompanySetting
                    {
                        CompanyName = "بلال الصباحي - للمواد الغذائية",
                        TradeName = "والبهارات والخضروات والفواكه\nجملة - تجزئة",
                        Address = "- دمت - السوق المركزي\nسوق المريسي - جوار حراج القات",
                        Phone = "774650747 - 713502650",
                        Mobile = "02458616 - 734852134",
                        ShowCompanyInHeader = true,
                        ShowLogo = false
                    };
                    var lines = new List<PrintableInvoiceLine>
                    {
                        new() { ItemCode = "006-011", ItemName = "طابونه شجره 25 كيلو", WarehouseName = "المحل", UnitName = "قطمه", Quantity = 1m, UnitPrice = 7800m, LineTotal = 7800m },
                        new() { ItemCode = "001-001", ItemName = "فاصوليا راقي", WarehouseName = "المحل", UnitName = "كرتون", Quantity = 0.5m, UnitPrice = 7400m, LineTotal = 3700m },
                        new() { ItemCode = "001-002", ItemName = "بزاليا كنده", WarehouseName = "المحل", UnitName = "كرتون", Quantity = 0.5m, UnitPrice = 6200m, LineTotal = 3100m },
                        new() { ItemCode = "001-071", ItemName = "صلصه الخريف *70", WarehouseName = "المحل", UnitName = "باكت", Quantity = 1m, UnitPrice = 2400m, LineTotal = 2400m },
                        new() { ItemCode = "007-003", ItemName = "حليب بيبي ثمن *44", WarehouseName = "المحل", UnitName = "كرتون", Quantity = 1m, UnitPrice = 7000m, LineTotal = 7000m },
                        new() { ItemCode = "011-009", ItemName = "مكرونه الفخامه طويل 1*20 ح", WarehouseName = "المحل", UnitName = "كرتون", Quantity = 1m, UnitPrice = 5800m, LineTotal = 5800m },
                        new() { ItemCode = "010-002", ItemName = "شاهي الكبوس نص 1*20*500 ج", WarehouseName = "المحل", UnitName = "قرطاس", Quantity = 1m, UnitPrice = 1700m, LineTotal = 1700m },
                        new() { ItemCode = "001-072", ItemName = "جبن سالم 1*24", WarehouseName = "المحل", UnitName = "باكت", Quantity = 2m, UnitPrice = 1100m, LineTotal = 2200m },
                        new() { ItemCode = "011-029", ItemName = "بيض كبير", WarehouseName = "المحل", UnitName = "طبق", Quantity = 2m, UnitPrice = 1250m, LineTotal = 2500m },
                        new() { ItemCode = "005-015", ItemName = "زبده 12*900ج", WarehouseName = "المحل", UnitName = "حبه", Quantity = 1m, UnitPrice = 1600m, LineTotal = 1600m },
                        new() { ItemCode = "005-012", ItemName = "سمن قمريه 4*3 كيلو", WarehouseName = "المحل", UnitName = "ثمنه", Quantity = 1m, UnitPrice = 5200m, LineTotal = 5200m },
                        new() { ItemCode = "001-060", ItemName = "طحينيه الفنار 6* 1 كيلو", WarehouseName = "المحل", UnitName = "حبه", Quantity = 1m, UnitPrice = 2300m, LineTotal = 2300m },
                        new() { ItemCode = "010-063", ItemName = "حليب يومي 1*24*250ج", WarehouseName = "المحل", UnitName = "قرطاس", Quantity = 2m, UnitPrice = 1000m, LineTotal = 2000m },
                        new() { ItemCode = "001-010", ItemName = "تونه اشاهين صغير 48*90 ج", WarehouseName = "المحل", UnitName = "كرتون", Quantity = 0.5m, UnitPrice = 20000m, LineTotal = 10000m }
                    };

                    DocumentPrinter.ExportSalesInvoicePdfToPath(
                        path, comp, "فاتورة المبيعات", "4655", new DateTime(2026, 11, 10),
                        "عبد الرحمان الجرادي", "المحل", "آجل", "معتمد", "عليكم فاتورة مبيعات",
                        lines, 57300m, 0m, 0m, 57300m, 16250m, 73550m,
                        "YER - الريال اليمني", "مدير النظام", new DateTime(2026, 11, 10, 19, 58, 9));
                }
                catch (Exception ex) { staError = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();

            try
            {
                Assert.IsNull(staError, staError?.ToString());
                Assert.IsTrue(File.Exists(path));
                var bytes = File.ReadAllBytes(path);
                Assert.IsTrue(bytes.Length > 10_000, "Generated PDF should contain high-res rendered page.");
                Assert.AreEqual("%PDF-1.4", Encoding.ASCII.GetString(bytes, 0, 8));
                StringAssert.Contains(Encoding.ASCII.GetString(bytes, Math.Max(0, bytes.Length - 64), Math.Min(64, bytes.Length)), "%%EOF");

                var previewPath = Environment.GetEnvironmentVariable("KATA_PREVIEW_PDF");
                if (!string.IsNullOrWhiteSpace(previewPath))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(previewPath)!);
                    File.Copy(path, previewPath, overwrite: true);
                }
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [TestMethod]
        public void AmountFormat_And_AmountConverter_RespectShowDecimalPlaces_WithoutLosingPrecision()
        {
            var prev = KATASystem_1_0.Core.Services.AmountFormat.ShowDecimals;
            try
            {
                var conv = new AmountConverter();
                var ci = System.Globalization.CultureInfo.InvariantCulture;

                // الافتراضي false: إخفاء الأرقام العشرية في العرض فقط
                KATASystem_1_0.Core.Services.AmountFormat.ShowDecimals = false;
                Assert.AreEqual("0", KATASystem_1_0.Core.Services.AmountFormat.Format(0m));
                Assert.AreEqual("1,500", KATASystem_1_0.Core.Services.AmountFormat.Format(1500m));
                Assert.AreEqual("1,500", conv.Convert(1500m, typeof(string), null, ci));

                // التحويل العكسي يحافظ على كامل الدقة العشرية حتى عند إخفاء الكسور في العرض
                Assert.AreEqual(1500.75m, conv.ConvertBack("1,500.75", typeof(decimal), null, ci));
                Assert.AreEqual(1500.25m, conv.ConvertBack("١٥٠٠.٢٥", typeof(decimal), null, ci));

                // التفعيل true: إظهار خانتين عشريتين
                KATASystem_1_0.Core.Services.AmountFormat.ShowDecimals = true;
                Assert.AreEqual("0.00", KATASystem_1_0.Core.Services.AmountFormat.Format(0m));
                Assert.AreEqual("1,500.50", KATASystem_1_0.Core.Services.AmountFormat.Format(1500.50m));
                Assert.AreEqual("1,500.50", conv.Convert(1500.50m, typeof(string), null, ci));
            }
            finally
            {
                KATASystem_1_0.Core.Services.AmountFormat.ShowDecimals = prev;
            }
        }
    }
}
