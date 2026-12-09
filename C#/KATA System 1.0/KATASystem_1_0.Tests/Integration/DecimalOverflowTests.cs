using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.ViewModel;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.Tests.Integration
{
    [TestClass]
    public class DecimalOverflowTests
    {
        private sealed class CaptureMessageService : IMessageService
        {
            public List<(MessageType Type, string Title, string Message, string? Details)> Messages { get; } = new();

            public DialogResult Show(MessageModel model)
            {
                Messages.Add((model.Type, model.Title, model.Message, model.Details));
                return DialogResult.Yes;
            }

            public DialogResult Show(string message, string title, MessageType type = MessageType.Information,
                MessageBoxButtons buttons = MessageBoxButtons.OK, string? details = null)
            {
                Messages.Add((type, title, message, details));
                return DialogResult.Yes;
            }
        }

        [TestMethod]
        public async Task PurchaseAndSalesServices_HugeValues_ThrowValidationExceptionInsteadOfSqlOverflow()
        {
            await using var env = await TestEnvironment.CreateAsync();

            int packUnitId = await env.Units.AddAsync("صندوق كبير");
            int itemId = await env.Items.SaveAsync(new Item
            {
                Code = "ITM-OVF-01",
                Name = "صنف اختبار التجاوز",
                CategoryId = 1,
                DefaultWarehouseId = 1,
                IsActive = true,
                Units = new List<ItemUnit>
                {
                    new() { UnitId = 1, ConversionFactor = 1m, IsDefault = true, IsSaleUnit = true, IsPurchaseUnit = true, PurchasePrice = 50m, RetailPrice = 80m },
                    new() { UnitId = packUnitId, ConversionFactor = 10_000m, IsDefault = false, IsSaleUnit = true, IsPurchaseUnit = true, PurchasePrice = 500m, RetailPrice = 800m }
                }
            });
            var item = (await env.Items.GetAsync(itemId))!;
            var pieceUnit = item.Units.Single(u => u.ConversionFactor == 1m);
            var packUnit = item.Units.Single(u => u.ConversionFactor == 10_000m);

            var supplier = await env.Suppliers.SaveAsync(new Supplier { Name = "مورد اختبار التجاوز", IsActive = true });
            var customer = await env.Customers.SaveAsync(new Customer { Name = "عميل اختبار التجاوز", IsActive = true });
            int usdId = await env.Currencies.SaveAsync(new CurrencyInput { Code = "USD", Name = "دولار أمريكي", Symbol = "$", Rate = 535m, IsActive = true });

            var today = DateTime.Today;
            var lookups = await env.Purchases.GetLookupsAsync();
            int cashId = lookups.CashBoxes.First().Id;

            // 1) السيناريو المبلّغ عنه: فاتورة شراء بكمية 999999999999999999 × سعر 50 (مسودة واعتماد)
            PurchaseInvoiceDto MakePurchase(decimal qty, decimal price, int curId = 1, decimal rate = 1m, int? unitId = null) => new()
            {
                Date = today,
                SupplierId = supplier.Id,
                WarehouseId = 1,
                CurrencyId = curId,
                ExchangeRate = rate,
                PaymentMethod = PaymentMethod.Cash,
                CashAccountId = cashId,
                Lines = new List<PurchaseLineDto>
                {
                    new() { ItemId = itemId, ItemUnitId = unitId ?? pieceUnit.Id, Quantity = qty, UnitPrice = price }
                }
            };

            var exDraft = await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Purchases.SaveDraftAsync(MakePurchase(999999999999999999m, 50m)));
            StringAssert.Contains(exDraft.Message, "الحد الأقصى");

            var exPost = await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Purchases.PostAsync(MakePurchase(999999999999999999m, 50m)));
            StringAssert.Contains(exPost.Message, "الحد الأقصى");

            // 2) تجاوز C# decimal نفسه
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Purchases.SaveDraftAsync(MakePurchase(decimal.MaxValue, 50m)));

            // 3) كمية وسعر كلٌ منهما ضمن الحد لكن حاصل ضربهما يتجاوز MaxAmount (5 تريليون)
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Purchases.PostAsync(MakePurchase(100_000_000m, 50_000m)));

            // 4) مجموع سطرين يتجاوز MaxAmount
            var twoLinesOverflow = MakePurchase(1_000_000m, 600_000m);
            twoLinesOverflow.Lines.Add(new PurchaseLineDto { ItemId = itemId, ItemUnitId = pieceUnit.Id, Quantity = 1_000_000m, UnitPrice = 600_000m });
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Purchases.SaveDraftAsync(twoLinesOverflow));

            // 5) تحويل عملة أجنبية يتجاوز MaxAmount (5 مليار USD × 500 = 2.5 تريليون)
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Purchases.PostAsync(MakePurchase(10_000_000m, 500m, usdId, 500m)));

            // 6) UnitPrice × ExchangeRate يتجاوز decimal(18,6) عند LastPurchasePrice / UnitCost
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Purchases.PostAsync(MakePurchase(0.001m, 10_000_000_000m, usdId, 500m)));

            // 7) Quantity × ConversionFactor يتجاوز decimal(18,6) عند BaseQuantity
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Purchases.SaveDraftAsync(MakePurchase(200_000_000m, 1m, unitId: packUnit.Id)));

            // 8) فاتورة شراء كبيرة صالحة تُحفظ وتُعتمد بنجاح دون مشاكل
            var validPurchase = await env.Purchases.PostAsync(MakePurchase(100m, 50m));
            Assert.AreEqual(DocumentStatus.Posted, validPurchase.Status);
            Assert.AreEqual(5000m, validPurchase.NetTotal);

            // 9) فاتورة مبيعات (مسودة واعتماد وتحذيرات) بقيم ضخمة
            SalesInvoiceDto MakeSale(decimal qty, decimal price, int curId = 1, decimal rate = 1m) => new()
            {
                InvoiceType = SalesInvoiceType.Normal,
                Date = today,
                CustomerId = customer.Id,
                WarehouseId = 1,
                CurrencyId = curId,
                ExchangeRate = rate,
                PaymentMethod = PaymentMethod.Cash,
                CashAccountId = cashId,
                Lines = new List<SalesLineDto>
                {
                    new() { ItemId = itemId, ItemUnitId = pieceUnit.Id, Quantity = qty, UnitPrice = price }
                }
            };

            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Sales.CheckWarningsAsync(MakeSale(999999999999999999m, 50m)));
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Sales.SaveDraftAsync(MakeSale(999999999999999999m, 50m)));
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Sales.PostAsync(MakeSale(100_000_000m, 50_000m)));
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Sales.PostAsync(MakeSale(10_000_000m, 500m, usdId, 500m)));

            var validSale = await env.Sales.PostAsync(MakeSale(10m, 80m));
            Assert.AreEqual(DocumentStatus.Posted, validSale.Status);

            // 10) مرتجع المشتريات ومرتجع المبيعات بكمية أو مبلغ ضخم
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.PurchaseReturns.SaveDraftAsync(new PurchaseReturnDto
            {
                Date = today,
                OriginalInvoiceId = validPurchase.Id,
                WarehouseId = 1,
                PaymentMethod = PaymentMethod.Credit,
                Lines = new List<PurchaseReturnLineDto> { new() { ItemUnitId = pieceUnit.Id, Quantity = 999999999999999999m } }
            }));
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.PurchaseReturns.SaveDraftAsync(new PurchaseReturnDto
            {
                Date = today,
                OriginalInvoiceId = validPurchase.Id,
                WarehouseId = 1,
                PaymentMethod = PaymentMethod.Credit,
                RefundedAmount = 999999999999999999m,
                Lines = new List<PurchaseReturnLineDto> { new() { ItemUnitId = pieceUnit.Id, Quantity = 1m } }
            }));
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.SalesReturns.SaveDraftAsync(new SalesReturnDto
            {
                Date = today,
                OriginalInvoiceId = validSale.Id,
                WarehouseId = 1,
                PaymentMethod = PaymentMethod.Credit,
                Lines = new List<SalesReturnLineDto> { new() { ItemUnitId = pieceUnit.Id, Quantity = 999999999999999999m } }
            }));
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.SalesReturns.SaveDraftAsync(new SalesReturnDto
            {
                Date = today,
                OriginalInvoiceId = validSale.Id,
                WarehouseId = 1,
                PaymentMethod = PaymentMethod.Credit,
                RefundedAmount = 999999999999999999m,
                Lines = new List<SalesReturnLineDto> { new() { ItemUnitId = pieceUnit.Id, Quantity = 1m } }
            }));
        }

        [TestMethod]
        public async Task VoucherJournalStockAndMasterServices_HugeValues_ThrowValidationExceptionNotOverflow()
        {
            await using var env = await TestEnvironment.CreateAsync();

            int wh2Id = await env.Warehouses.SaveAsync(new Warehouse { Code = "WH-OVF", Name = "مستودع فرعي", IsActive = true });
            int packUnitId = await env.Units.AddAsync("كرتون ضخم");
            int itemId = await env.Items.SaveAsync(new Item
            {
                Code = "ITM-OVF-02",
                Name = "صنف مخزني",
                CategoryId = 1,
                DefaultWarehouseId = 1,
                IsActive = true,
                Units = new List<ItemUnit>
                {
                    new() { UnitId = 1, ConversionFactor = 1m, IsDefault = true, IsSaleUnit = true, IsPurchaseUnit = true, PurchasePrice = 10m, RetailPrice = 20m },
                    new() { UnitId = packUnitId, ConversionFactor = 10_000m, IsDefault = false, IsSaleUnit = true, IsPurchaseUnit = true, PurchasePrice = 100m, RetailPrice = 200m }
                }
            });
            var item = (await env.Items.GetAsync(itemId))!;
            var packUnit = item.Units.Single(u => u.ConversionFactor == 10_000m);

            var customer = await env.Customers.SaveAsync(new Customer { Name = "عميل سندات", IsActive = true });
            int usdId = await env.Currencies.SaveAsync(new CurrencyInput { Code = "USD", Name = "دولار أمريكي", Symbol = "$", Rate = 535m, IsActive = true });

            var today = DateTime.Today;
            var jLookups = await env.Journals.GetLookupsAsync();
            var acc1 = jLookups.Accounts[0].Id;
            var acc2 = jLookups.Accounts[1].Id;
            var vLookups = await env.Vouchers.GetLookupsAsync(VoucherType.Receipt);
            int cashId = vLookups.CashBoxes.First().Id;

            // 1) سند قبض بمبلغ ضخم أو تحويل عملة يتجاوز الحد
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Vouchers.SaveDraftAsync(new VoucherDto
            {
                Type = VoucherType.Receipt, Date = today, PartyId = customer.Id, CashAccountId = cashId,
                CurrencyId = 1, ExchangeRate = 1m, Amount = 999999999999999999m, PaymentMethod = VoucherPaymentMethod.Cash
            }));
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Vouchers.PostAsync(new VoucherDto
            {
                Type = VoucherType.Receipt, Date = today, PartyId = customer.Id, CashAccountId = cashId,
                CurrencyId = usdId, ExchangeRate = 500m, Amount = 5_000_000_000m, PaymentMethod = VoucherPaymentMethod.Cash
            }));

            // 2) قيد يومية بمبالغ ضخمة أو تحويل عملة أو جمع سطور يتجاوز الحد
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Journals.SaveAsync(new JournalDto
            {
                Date = today, Description = "قيد اختبار تجاوز",
                Lines = new List<JournalLineDto>
                {
                    new() { AccountId = acc1, CurrencyId = 1, ExchangeRate = 1m, Debit = 999999999999999999m },
                    new() { AccountId = acc2, CurrencyId = 1, ExchangeRate = 1m, Credit = 999999999999999999m }
                }
            }, post: false));
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Journals.SaveAsync(new JournalDto
            {
                Date = today, Description = "قيد تحويل عملة يتجاوز الحد",
                Lines = new List<JournalLineDto>
                {
                    new() { AccountId = acc1, CurrencyId = usdId, ExchangeRate = 500m, Debit = 5_000_000_000m },
                    new() { AccountId = acc2, CurrencyId = usdId, ExchangeRate = 500m, Credit = 5_000_000_000m }
                }
            }, post: true));
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Journals.SaveAsync(new JournalDto
            {
                Date = today, Description = "قيد جمع أسطر يتجاوز الحد",
                Lines = new List<JournalLineDto>
                {
                    new() { AccountId = acc1, CurrencyId = 1, ExchangeRate = 1m, Debit = 600_000_000_000m },
                    new() { AccountId = acc1, CurrencyId = 1, ExchangeRate = 1m, Debit = 600_000_000_000m },
                    new() { AccountId = acc2, CurrencyId = 1, ExchangeRate = 1m, Credit = 600_000_000_000m },
                    new() { AccountId = acc2, CurrencyId = 1, ExchangeRate = 1m, Credit = 600_000_000_000m }
                }
            }, post: false));

            // 3) التحويل والجرد المخزني بكمية ضخمة أو كمية أساسية تتجاوز decimal(18,6)
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Stock.SaveTransferAsync(new StockDocDto
            {
                Date = today, WarehouseId = 1, ToWarehouseId = wh2Id,
                Lines = new List<StockLineDto> { new() { ItemId = itemId, ItemUnitId = packUnit.Id, Quantity = 200_000_000m } }
            }, post: false));
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Stock.SaveCountAsync(new StockDocDto
            {
                Date = today, WarehouseId = 1,
                Lines = new List<StockLineDto> { new() { ItemId = itemId, ItemUnitId = packUnit.Id, Quantity = 999999999999999999m } }
            }, post: false));

            // 4) بطاقة الصنف والدليل والعملات والأطراف بقيم ضخمة
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Items.SaveAsync(new Item
            {
                Code = "ITM-OVF-BAD", Name = "صنف بسعر ضخم", CategoryId = 1, DefaultWarehouseId = 1, IsActive = true,
                Units = new List<ItemUnit> { new() { UnitId = 1, ConversionFactor = 1m, IsDefault = true, PurchasePrice = 999999999999999999m } }
            }));
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Currencies.SaveAsync(new CurrencyInput
            {
                Code = "BIG", Name = "عملة بسعر ضخم", Symbol = "B", Rate = 999999999999999999m, IsActive = true
            }));
            var allAccounts = await env.Accounts.GetAllAsync();
            var parentAssets = allAccounts.First(a => a.AccountType == AccountType.Main && a.Category == AccountCategory.Assets && a.Level == 2);
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Accounts.SaveAsync(new Account
            {
                AccountNumber = "119999", Name = "حساب برصيد ضخم", ParentId = parentAssets.Id, Level = parentAssets.Level + 1,
                AccountType = AccountType.Sub, Category = parentAssets.Category, FinalReport = parentAssets.FinalReport,
                Nature = AccountNature.Debit, CurrencyId = 1, OpeningBalance = 999999999999999999m, IsActive = true
            }));
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Suppliers.SaveAsync(new Supplier
            {
                Name = "مورد بحد ضخم", CreditLimit = 999999999999999999m, IsActive = true
            }));
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Customers.SaveAsync(new Customer
            {
                Name = "عميل بحد ضخم", CreditLimit = 999999999999999999m, IsActive = true
            }));
        }

        [TestMethod]
        public async Task PurchaseInvoiceViewModel_HugeQuantity_ShowsArabicWarningAndNeverCrashes()
        {
            await using var env = await TestEnvironment.CreateAsync();

            int itemId = await env.Items.SaveAsync(new Item
            {
                Code = "ITM-VM-01",
                Name = "صنف شاشة المشتريات",
                CategoryId = 1,
                DefaultWarehouseId = 1,
                IsActive = true,
                Units = new List<ItemUnit>
                {
                    new() { UnitId = 1, ConversionFactor = 1m, IsDefault = true, IsPurchaseUnit = true, PurchasePrice = 50m }
                }
            });
            var item = (await env.Items.GetAsync(itemId))!;
            var unit = item.Units.Single();
            await env.Suppliers.SaveAsync(new Supplier { Name = "مورد شاشة المشتريات", IsActive = true });

            var msg = new CaptureMessageService();
            var vm = new UC_Purchase_Invoice_VM(env.Purchases, msg);
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (DateTime.UtcNow < deadline && (vm.Suppliers.Count == 0 || vm.SelectedWarehouse == null || vm.SelectedCurrency == null || string.IsNullOrEmpty(vm.InvoiceNumber)))
                await Task.Delay(50);
            await Task.Delay(50);

            Assert.IsTrue(vm.Suppliers.Count > 0, "ViewModel lookups did not finish loading.");
            vm.SelectedSupplier = vm.Suppliers.First();
            var row = new PurchaseLineRow
            {
                ItemId = itemId,
                ItemUnitId = unit.Id,
                ItemName = item.Name,
                UnitName = unit.Unit?.Name ?? "قطعة",
                TaxRate = 15m
            };
            row.SetInitial(1m, 50m, 0m, 0m);
            vm.InvoiceItems.Add(row);

            // إدخال الكمية الضخمة من بلاغ المستخدم (999999999999999999 × 50)
            row.OrderedQuantity = 999999999999999999m;
            Assert.AreEqual(0m, row.LineTotal);
            Assert.AreEqual(0m, vm.GrandTotal);
            Assert.IsTrue(msg.Messages.Any(m => m.Type == MessageType.Warning && m.Message.Contains("الحد الأقصى")),
                "Expected Arabic warning dialog on huge quantity entry.");

            // محاولة الحفظ يجب أن تعرض تحذير تحقق من البيانات وليس خطأ غير متوقع (Conversion overflows)
            msg.Messages.Clear();
            await vm.SaveCommand.ExecuteAsync(null);
            Assert.IsTrue(msg.Messages.Any(m => m.Type == MessageType.Warning && m.Message.Contains("الحد الأقصى")),
                "Expected clean ValidationException warning on Save.");
            Assert.IsFalse(msg.Messages.Any(m => m.Type == MessageType.Error),
                "Must NOT show unexpected Error dialog on huge quantity save.");
        }
    }
}
