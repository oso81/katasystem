using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace KATASystem_1_0.Tests.Integration
{
    [TestClass]
    public class AccountingCycleIntegrationTests
    {
        [TestMethod]
        public async Task FullAccountingCycle_Purchase_Stock_Sale_Return_Receipt_TrialBalance_AllMatch()
        {
            await using var env = await TestEnvironment.CreateAsync();

            // 1) تجهيز البيانات الأساسية: وحدة كرتون + صنف بوحدتين (قطعة ×1، كرتون ×10) + مورد + عميل
            int cartonUnitId = await env.Units.AddAsync("كرتون");
            int itemId = await env.Items.SaveAsync(new Item
            {
                Code = "ITM-CYCLE-01",
                Name = "لابتوب اختبار كاتا",
                CategoryId = 1,
                DefaultWarehouseId = 1,
                DefaultTaxRate = 10m,
                MinQuantity = 5m,
                MaxQuantity = 100m,
                IsActive = true,
                Units = new List<ItemUnit>
                {
                    new()
                    {
                        UnitId = 1, ConversionFactor = 1m, IsDefault = true,
                        IsSaleUnit = true, IsPurchaseUnit = true, IsStorageUnit = true,
                        PurchasePrice = 50m, RetailPrice = 80m, WholesalePrice = 70m,
                        Barcodes = new List<ItemBarcode> { new() { Barcode = "BC-PC-001", IsPrimary = true } }
                    },
                    new()
                    {
                        UnitId = cartonUnitId, ConversionFactor = 10m, IsDefault = false,
                        IsSaleUnit = true, IsPurchaseUnit = true, IsStorageUnit = false,
                        PurchasePrice = 500m, RetailPrice = 780m, WholesalePrice = 700m,
                        Barcodes = new List<ItemBarcode> { new() { Barcode = "BC-CTN-001", IsPrimary = true } }
                    }
                }
            });

            var item = await env.Items.GetAsync(itemId);
            Assert.IsNotNull(item);
            var pieceUnit = item.Units.Single(u => u.ConversionFactor == 1m);
            var cartonUnit = item.Units.Single(u => u.ConversionFactor == 10m);

            var supplierRes = await env.Suppliers.SaveAsync(new Supplier
            {
                Name = "مورد الاختبار الرئيسي",
                Phone = "777111222",
                IsActive = true
            });
            Assert.IsNotNull(supplierRes.AccountId, "Supplier should automatically get a linked liability account.");

            var customerRes = await env.Customers.SaveAsync(new Customer
            {
                Name = "عميل الاختبار الرئيسي",
                Phone = "777333444",
                CreditLimit = 50000m,
                IsActive = true
            });
            Assert.IsNotNull(customerRes.AccountId, "Customer should automatically get a linked asset account.");

            var today = DateTime.Today;
            var purchaseLookups = await env.Purchases.GetLookupsAsync();
            int cashAccountId = purchaseLookups.CashBoxes.First().Id;

            // 2) فاتورة مشتريات آجلة: 3 كرتون (= 30 قطعة) × 500 = 1500، خصم 150، ضريبة 135 => الصافي 1485
            // تكلفة القطعة الواحدة = (1500 - 150) / 30 = 45.000
            var purchase = await env.Purchases.PostAsync(new PurchaseInvoiceDto
            {
                Date = today,
                SupplierId = supplierRes.Id,
                WarehouseId = 1,
                CurrencyId = 1,
                ExchangeRate = 1m,
                PaymentMethod = PaymentMethod.Credit,
                PaidAmount = 0m,
                Notes = "شراء دورة اختبار كاملة",
                Lines = new List<PurchaseLineDto>
                {
                    new() { ItemId = itemId, ItemUnitId = cartonUnit.Id, Quantity = 3m, UnitPrice = 500m, Discount = 150m, Tax = 135m }
                }
            });

            Assert.AreEqual(DocumentStatus.Posted, purchase.Status);
            Assert.AreEqual(1485.000m, purchase.NetTotal);
            Assert.AreEqual(1485.000m, purchase.RemainingAmount);

            var pJournal = await env.Purchases.GetJournalAsync(purchase.Id);
            Assert.IsNotNull(pJournal);
            Assert.AreEqual(pJournal.TotalDebit, pJournal.TotalCredit);
            Assert.AreEqual(1485.000m, pJournal.TotalDebit);

            // فحص المخزون بعد الشراء (تحويل 3 كرتون × 10 = 30 قطعة بمتوسط تكلفة 45)
            var stockAfterPurchase = (await env.Stock.GetBalancesAsync(1, null, itemId)).Single();
            Assert.AreEqual(30m, stockAfterPurchase.Quantity);
            Assert.AreEqual(45m, stockAfterPurchase.AverageCost);
            Assert.AreEqual(1485m, await env.PartyLedger.GetBalanceAsync(PartyKind.Supplier, supplierRes.Id));

            // 3) فاتورة مبيعات آجلة: 10 قطع × 80 = 800، خصم 50، ضريبة 75 => الصافي 825 (الإيراد 750 + ضريبة 75)، التكلفة COGS = 10 × 45 = 450
            var sale = await env.Sales.PostAsync(new SalesInvoiceDto
            {
                InvoiceType = SalesInvoiceType.Normal,
                Date = today,
                CustomerId = customerRes.Id,
                WarehouseId = 1,
                CurrencyId = 1,
                ExchangeRate = 1m,
                PaymentMethod = PaymentMethod.Credit,
                PaidAmount = 0m,
                Notes = "بيع دورة اختبار كاملة",
                Lines = new List<SalesLineDto>
                {
                    new() { ItemId = itemId, ItemUnitId = pieceUnit.Id, Quantity = 10m, UnitPrice = 80m, Discount = 50m, Tax = 75m }
                }
            });

            Assert.AreEqual(DocumentStatus.Posted, sale.Status);
            Assert.AreEqual(825.000m, sale.NetTotal);
            Assert.AreEqual(825.000m, sale.RemainingAmount);

            var sJournal = await env.Sales.GetJournalAsync(sale.Id);
            Assert.IsNotNull(sJournal);
            Assert.AreEqual(sJournal.TotalDebit, sJournal.TotalCredit);
            Assert.AreEqual(825m + 450m, sJournal.TotalDebit);

            // المخزون ينقص 30 - 10 = 20 قطعة
            var stockAfterSale = (await env.Stock.GetBalancesAsync(1, null, itemId)).Single();
            Assert.AreEqual(20m, stockAfterSale.Quantity);
            Assert.AreEqual(825m, await env.PartyLedger.GetBalanceAsync(PartyKind.Customer, customerRes.Id));

            // 4) مرتجع مبيعات آجل: إرجاع 2 قطعة من الفاتورة
            // نسبياً: قيمة 160 - خصم 10 + ضريبة 15 = 165، واسترجاع تكلفة 2 × 45 = 90
            var sReturn = await env.SalesReturns.PostAsync(new SalesReturnDto
            {
                Date = today,
                OriginalInvoiceId = sale.Id,
                WarehouseId = 1,
                PaymentMethod = PaymentMethod.Credit,
                RefundedAmount = 0m,
                Notes = "مرتجع جزئي من فاتورة الاختبار",
                Lines = new List<SalesReturnLineDto>
                {
                    new() { ItemUnitId = pieceUnit.Id, Quantity = 2m }
                }
            });

            Assert.AreEqual(DocumentStatus.Posted, sReturn.Status);
            Assert.AreEqual(165.000m, sReturn.NetTotal);

            var srJournal = await env.SalesReturns.GetJournalAsync(sReturn.Id);
            Assert.IsNotNull(srJournal);
            Assert.AreEqual(srJournal.TotalDebit, srJournal.TotalCredit);

            // المخزون يرتفع 20 + 2 = 22 قطعة، ورصيد العميل ينخفض 825 - 165 = 660
            var stockAfterReturn = (await env.Stock.GetBalancesAsync(1, null, itemId)).Single();
            Assert.AreEqual(22m, stockAfterReturn.Quantity);
            Assert.AreEqual(660m, await env.PartyLedger.GetBalanceAsync(PartyKind.Customer, customerRes.Id));

            // 5) سند قبض نقدي من العميل بمبلغ 400 مخصص على فاتورة البيع
            var openInvoices = await env.Vouchers.GetOpenInvoicesAsync(VoucherType.Receipt, customerRes.Id);
            Assert.AreEqual(1, openInvoices.Count);
            Assert.AreEqual(sale.Id, openInvoices[0].Id);

            var receipt = await env.Vouchers.PostAsync(new VoucherDto
            {
                Type = VoucherType.Receipt,
                Date = today,
                PartyId = customerRes.Id,
                CashAccountId = cashAccountId,
                CurrencyId = 1,
                ExchangeRate = 1m,
                Amount = 400m,
                PaymentMethod = VoucherPaymentMethod.Cash,
                Notes = "سند قبض جزئي من عميل الاختبار",
                Allocations = new List<VoucherAllocationDto>
                {
                    new() { InvoiceId = sale.Id, Amount = 400m }
                }
            });

            Assert.AreEqual(DocumentStatus.Posted, receipt.Status);
            var vJournal = await env.Vouchers.GetJournalAsync(receipt.Id);
            Assert.IsNotNull(vJournal);
            Assert.AreEqual(400m, vJournal.TotalDebit);
            Assert.AreEqual(400m, vJournal.TotalCredit);

            // رصيد العميل بعد القبض = 660 - 400 = 260، ورصيد الصندوق = 400
            Assert.AreEqual(260m, await env.PartyLedger.GetBalanceAsync(PartyKind.Customer, customerRes.Id));
            Assert.AreEqual(400m, await env.Accounts.GetBalanceAsync(cashAccountId));

            // 6) ميزان المراجعة + قائمة الدخل + الميزانية العمومية
            var tb = await env.FinancialReports.GetTrialBalanceAsync(today.AddDays(-1), today, null);
            Assert.AreEqual(tb.SumOpeningDebit, tb.SumOpeningCredit, "Opening balances must balance.");
            Assert.AreEqual(tb.SumPeriodDebit, tb.SumPeriodCredit, "Period movements must balance.");
            Assert.AreEqual(tb.SumClosingDebit, tb.SumClosingCredit, "Closing balances must balance.");
            Assert.IsTrue(tb.SumPeriodDebit > 0m);

            // قائمة الدخل: صافي الإيراد (750 - 150 = 600) - صافي التكلفة (450 - 90 = 360) = صافي ربح 240
            var income = await env.FinancialReports.GetIncomeStatementAsync(today.AddDays(-1), today);
            Assert.AreEqual(600m, income.TotalRevenues);
            Assert.AreEqual(360m, income.TotalExpenses);
            Assert.AreEqual(240m, income.NetIncome);

            // الميزانية العمومية: الأصول = الخصوم + حقوق الملكية (بما فيها صافي الربح غير المقفل)
            var bs = await env.FinancialReports.GetBalanceSheetAsync(today);
            Assert.AreEqual(0m, bs.Difference, "Balance Sheet must be strictly balanced (Assets == Liabilities + Equity).");
            Assert.AreEqual(240m, bs.UnclosedNetIncome);

            // 7) التحقق من دقة التقارير التشغيلية (المبيعات + المشتريات + المخزون)
            var salesRep = await env.OperationalReports.GetSalesInvoicesReportAsync(customerRes.Id, today.AddDays(-1), today);
            Assert.AreEqual(1, salesRep.TotalInvoicesCount);
            Assert.AreEqual(825m, salesRep.TotalSalesAmount);

            var purchRep = await env.OperationalReports.GetPurchaseInvoicesReportAsync(supplierRes.Id, today.AddDays(-1), today);
            Assert.AreEqual(1, purchRep.TotalInvoicesCount);
            Assert.AreEqual(1485m, purchRep.TotalPurchasesAmount);

            var whRep = await env.OperationalReports.GetStockValuationReportAsync(1, null, itemId);
            Assert.AreEqual(22m, whRep.TotalStockQuantity);
            Assert.AreEqual(22m * 45m, whRep.TotalInventoryValue);
        }

        [TestMethod]
        public async Task JournalService_RejectsUnbalancedEntry_AndEnforcesClosedPeriodGuard()
        {
            await using var env = await TestEnvironment.CreateAsync();
            var lookups = await env.Journals.GetLookupsAsync();
            var acc1 = lookups.Accounts[0].Id;
            var acc2 = lookups.Accounts[1].Id;
            var today = DateTime.Today;

            // 1) قيد غير متوازن (مدين 500 != دائن 300) يجب رفضه
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Journals.SaveAsync(new JournalDto
            {
                Date = today,
                Description = "قيد غير متوازن للاختبار",
                Lines = new List<JournalLineDto>
                {
                    new() { AccountId = acc1, CurrencyId = 1, ExchangeRate = 1m, Debit = 500m },
                    new() { AccountId = acc2, CurrencyId = 1, ExchangeRate = 1m, Credit = 300m }
                }
            }, post: true));

            // 2) قيد متوازن يُقبل ويُرحّل بنجاح
            var posted = await env.Journals.SaveAsync(new JournalDto
            {
                Date = today,
                Description = "قيد يومية متوازن",
                Lines = new List<JournalLineDto>
                {
                    new() { AccountId = acc1, CurrencyId = 1, ExchangeRate = 1m, Debit = 500m },
                    new() { AccountId = acc2, CurrencyId = 1, ExchangeRate = 1m, Credit = 500m }
                }
            }, post: true);

            Assert.IsTrue(posted.IsPosted);

            // 3) إقفال الفترة المالية الحالية يمنع ترحيل أي قيد جديد فيها
            var periods = await env.Journals.GetPeriodsAsync();
            var currentPeriod = periods.Single(p => p.StartDate <= today && p.EndDate >= today);
            await env.Journals.SetPeriodClosedAsync(currentPeriod.Id, true);

            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Journals.SaveAsync(new JournalDto
            {
                Date = today,
                Description = "محاولة ترحيل في فترة مقفلة",
                Lines = new List<JournalLineDto>
                {
                    new() { AccountId = acc1, CurrencyId = 1, ExchangeRate = 1m, Debit = 100m },
                    new() { AccountId = acc2, CurrencyId = 1, ExchangeRate = 1m, Credit = 100m }
                }
            }, post: true));
        }

        [TestMethod]
        public async Task StockTransfer_InventoryCount_And_BatchPostingService_WorkAtomically()
        {
            await using var env = await TestEnvironment.CreateAsync();

            // إنشاء مستودع ثانٍ وصنف ومورد
            int wh2Id = await env.Warehouses.SaveAsync(new Warehouse { Code = "WH02", Name = "مستودع الفرع", IsActive = true });
            int itemId = await env.Items.SaveAsync(new Item
            {
                Code = "ITM-STK-01",
                Name = "صنف مخزني للاختبار",
                CategoryId = 1,
                DefaultWarehouseId = 1,
                IsActive = true,
                Units = new List<ItemUnit>
                {
                    new() { UnitId = 1, ConversionFactor = 1m, IsDefault = true, IsSaleUnit = true, IsPurchaseUnit = true, PurchasePrice = 20m, RetailPrice = 30m }
                }
            });
            var item = (await env.Items.GetAsync(itemId))!;
            int unitId = item.Units.Single().Id;

            var sup = await env.Suppliers.SaveAsync(new Supplier { Name = "مورد المخزون", IsActive = true });

            // حفظ فاتورة مشتريات كمسودة ثم ترحيلها عبر PostingService (ترحيل جماعي)
            var draftPurchase = await env.Purchases.SaveDraftAsync(new PurchaseInvoiceDto
            {
                Date = DateTime.Today,
                SupplierId = sup.Id,
                WarehouseId = 1,
                CurrencyId = 1,
                ExchangeRate = 1m,
                PaymentMethod = PaymentMethod.Credit,
                Lines = new List<PurchaseLineDto>
                {
                    new() { ItemId = itemId, ItemUnitId = unitId, Quantity = 10m, UnitPrice = 20m }
                }
            });
            Assert.AreEqual(DocumentStatus.Draft, draftPurchase.Status);

            var unpostedDocs = await env.Posting.GetDocumentsAsync(new DocumentPostingFilter { PostedOnly = false });
            Assert.IsTrue(unpostedDocs.Any(d => d.DocumentType == DocumentType.PurchaseInvoice && d.Id == draftPurchase.Id));

            var batchDocResult = await env.Posting.PostDocumentsAsync(new[] { new DocumentPostingKey(DocumentType.PurchaseInvoice, draftPurchase.Id) });
            Assert.AreEqual(1, batchDocResult.Done);
            Assert.AreEqual(0, batchDocResult.Failed.Count);

            // إنشاء تحويل مخزني كمسودة (4 قطع من WH01 إلى WH02) وترحيله عبر PostingService
            var draftTransfer = await env.Stock.SaveTransferAsync(new StockDocDto
            {
                Date = DateTime.Today,
                WarehouseId = 1,
                ToWarehouseId = wh2Id,
                Notes = "تحويل للفرع",
                Lines = new List<StockLineDto> { new() { ItemId = itemId, ItemUnitId = unitId, Quantity = 4m } }
            }, post: false);
            Assert.AreEqual(DocumentStatus.Draft, draftTransfer.Status);

            var batchStockResult = await env.Posting.PostStockDocumentsAsync(new[] { new DocumentPostingKey(DocumentType.StockTransfer, draftTransfer.Id) });
            Assert.AreEqual(1, batchStockResult.Done);
            Assert.AreEqual(0, batchStockResult.Failed.Count);

            Assert.AreEqual(6m, (await env.Stock.GetBalancesAsync(1, null, itemId)).Single().Quantity);
            Assert.AreEqual(4m, (await env.Stock.GetBalancesAsync(wh2Id, null, itemId)).Single().Quantity);

            // جرد مخزني في WH01 بعجز 1 قطعة (الفعلي 5 بدل 6) => يولّد قيد تسوية متوازن بقيمة 20
            var countRes = await env.Stock.SaveCountAsync(new StockDocDto
            {
                Date = DateTime.Today,
                WarehouseId = 1,
                Notes = "جرد دوري",
                Lines = new List<StockLineDto> { new() { ItemId = itemId, ItemUnitId = unitId, Quantity = 5m } }
            }, post: true);
            Assert.AreEqual(DocumentStatus.Posted, countRes.Status);
            Assert.AreEqual(5m, (await env.Stock.GetBalancesAsync(1, null, itemId)).Single().Quantity);

            var countJournal = await env.Stock.GetCountJournalAsync(countRes.Id);
            Assert.IsNotNull(countJournal);
            Assert.AreEqual(20m, countJournal.TotalDebit);
            Assert.AreEqual(20m, countJournal.TotalCredit);

            // التحقق من بقاء ميزان المراجعة متوازناً تماماً بعد كل الحركات
            var tb = await env.FinancialReports.GetTrialBalanceAsync(DateTime.Today.AddDays(-1), DateTime.Today, null);
            Assert.AreEqual(tb.SumClosingDebit, tb.SumClosingCredit);
        }
    }
}
