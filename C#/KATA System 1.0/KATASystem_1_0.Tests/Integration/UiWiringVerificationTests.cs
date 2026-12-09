using System.Windows.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.ViewModel;
using KATASystem_1_0.ViewModel.Accounting_VM;
using KATASystem_1_0.ViewModel.Backup_VM;
using KATASystem_1_0.ViewModel.Database_VM;
using KATASystem_1_0.ViewModel.Sales_VM;
using KATASystem_1_0.ViewModel.Settings_VM;
using KATASystem_1_0.ViewModel.Warehouse_VM;
using KATASystem_1_0.Views.Services;
using Microsoft.Extensions.DependencyInjection;

namespace KATASystem_1_0.Tests.Integration
{
    [TestClass]
    public class UiWiringVerificationTests
    {
        private sealed class SilentMessageService : IMessageService
        {
            public List<string> Shown { get; } = new();
            public DialogResult Show(MessageModel model)
            {
                Shown.Add($"{model.Title}: {model.Message}");
                return DialogResult.OK;
            }
            public DialogResult Show(string message, string title = "تنبيه", MessageType type = MessageType.Information,
                MessageBoxButtons buttons = MessageBoxButtons.OK, string? details = null)
            {
                Shown.Add($"{title}: {message}");
                return DialogResult.OK;
            }
        }

        [TestMethod]
        public async Task AllViewModels_ResolveFromProductionDI_AndHaveWorkingExportAndPrintCommands()
        {
            await using var env = await TestEnvironment.CreateAsync();

            var services = new ServiceCollection();
            App.ConfigureServices(services, env.ConnectionString);
            // استبدال خدمة الرسائل بنسخة صامتة أثناء الاختبار الآلي
            var silent = new SilentMessageService();
            services.AddSingleton<IMessageService>(silent);
            using var provider = services.BuildServiceProvider();

            var auth = provider.GetRequiredService<IAuthService>();
            var login = await auth.LoginAsync("admin", "Admin@123");
            Assert.IsTrue(login.Success, login.Error);

            // التحقق من إنشاء كل ViewModel مسجّل في النظام بدون أي خطأ في الحقن أو التهيئة (35 شاشة)
            var allViewModels = new[]
            {
                typeof(LoginViewModel),
                typeof(UC_General_Settings_VM),
                typeof(UC_Users_Permissions_VM),
                typeof(UC_Chart_Of_Accounts_VM),
                typeof(UC_Warehous_VM),
                typeof(UC_Item_Card_VM),
                typeof(UC_Items_Management_VM),
                typeof(UC_Sales_Reports_VM),
                typeof(UC_Procurement_Reports_VM),
                typeof(UC_Warehous_Reports_VM),
                typeof(UC_Audit_Log_VM),
                typeof(UC_Accounting_Settings_VM),
                typeof(UC_Warehouse_Settings_VM),
                typeof(UC_Sales_Purchases_Settings_VM),
                typeof(UC_Documents_Posting_VM),
                typeof(UC_Stock_Movements_Posting_VM),
                typeof(UC_Initialization_Management_VM),
                typeof(UC_Database_Settings_VM),
                typeof(UC_Database_Maintenance_VM),
                typeof(UC_Backup_Settings_VM),
                typeof(UC_Backup_Restore_VM),
                typeof(UC_Sales_Invoice_VM),
                typeof(UC_Quick_Sale_VM),
                typeof(UC_Payment_Voucher_VM),
                typeof(UC_Financial_Reports_VM),
                typeof(UC_Journal_Entry_VM),
                typeof(UC_Journal_Posting_VM),
                typeof(UC_Stock_Balance_VM),
                typeof(UC_Stock_Transfer_VM),
                typeof(UC_Inventory_Count_VM),
                typeof(UC_Sales_Return_VM),
                typeof(UC_Sales_Management_VM),
                typeof(UC_Rerurns_VM),
                typeof(UC_Purchase_Invoice_VM),
                typeof(UC_Procurement_Management_VM),
                typeof(UC_ADD_Supplier_VM),
                typeof(UC_supp_man_VM),
                typeof(UC_Add_Customer_VM),
                typeof(UC_Customers_Management_VM)
            };

            // شاشات شريط الإجراءات الموحد (يجب أن تكون الطباعة وتصدير PDF وExcel مفعّلة في جميعها 100%)
            var toolbarViewModels = new HashSet<Type>
            {
                typeof(UC_supp_man_VM),
                typeof(UC_Purchase_Invoice_VM),
                typeof(UC_Rerurns_VM),
                typeof(UC_Procurement_Management_VM),
                typeof(UC_Chart_Of_Accounts_VM),
                typeof(UC_Journal_Entry_VM),
                typeof(UC_Payment_Voucher_VM),
                typeof(UC_Customers_Management_VM),
                typeof(UC_Sales_Invoice_VM),
                typeof(UC_Quick_Sale_VM),
                typeof(UC_Sales_Return_VM),
                typeof(UC_Sales_Management_VM),
                typeof(UC_Warehous_VM),
                typeof(UC_Item_Card_VM),
                typeof(UC_Items_Management_VM),
                typeof(UC_Stock_Balance_VM),
                typeof(UC_Inventory_Count_VM),
                typeof(UC_Stock_Transfer_VM)
            };

            foreach (var vmType in allViewModels)
            {
                var instance = provider.GetRequiredService(vmType);
                Assert.IsNotNull(instance, $"Failed to resolve {vmType.Name}");

                if (toolbarViewModels.Contains(vmType))
                {
                    foreach (var cmdProp in new[] { "PrintCommand", "ExportCommand", "ListCommand" })
                    {
                        var prop = vmType.GetProperty(cmdProp);
                        Assert.IsNotNull(prop, $"{vmType.Name} is missing {cmdProp}");
                        var cmd = prop.GetValue(instance) as ICommand;
                        Assert.IsNotNull(cmd, $"{vmType.Name}.{cmdProp} returned null!");
                    }
                }
            }

            // التحقق من أوامر التقارير المنفصلة (PDF + Excel + طباعة) في شاشات التقارير الأربعة
            var reportTypes = new[]
            {
                typeof(UC_Financial_Reports_VM),
                typeof(UC_Sales_Reports_VM),
                typeof(UC_Procurement_Reports_VM),
                typeof(UC_Warehous_Reports_VM)
            };
            foreach (var rt in reportTypes)
            {
                var inst = provider.GetRequiredService(rt);
                foreach (var p in new[] { "ExportPdfCommand", "ExportExcelCommand", "PrintCommand" })
                {
                    var prop = rt.GetProperty(p);
                    Assert.IsNotNull(prop, $"{rt.Name} is missing {p}");
                    Assert.IsNotNull(prop.GetValue(inst) as ICommand, $"{rt.Name}.{p} is null");
                }
            }

            await Task.Delay(150);
        }

        [TestMethod]
        public async Task Settings_Accounting_Init_Backup_DatabaseMaintenance_PersistAndReload()
        {
            await using var env = await TestEnvironment.CreateAsync();

            var services = new ServiceCollection();
            App.ConfigureServices(services, env.ConnectionString);
            var silent = new SilentMessageService();
            services.AddSingleton<IMessageService>(silent);
            using var provider = services.BuildServiceProvider();

            var auth = provider.GetRequiredService<IAuthService>();
            var login = await auth.LoginAsync("admin", "Admin@123");
            Assert.IsTrue(login.Success, login.Error);

            // 1) إعدادات الحسابات: سياسات القيود + ربط الحسابات الافتراضية
            var accVm = provider.GetRequiredService<UC_Accounting_Settings_VM>();
            await Task.Delay(250);
            Assert.IsTrue(accVm.Accounts.Count > 0, "Accounts list should be loaded");
            Assert.IsNotNull(accVm.CashAccount, "Default CashAccount should be loaded");
            accVm.AutoPostOnSave = true;
            accVm.RequireAuditBeforeClosing = true;
            await accVm.SaveAccountingSettingsCommand.ExecuteAsync(null);

            var accVmReload = provider.GetRequiredService<UC_Accounting_Settings_VM>();
            await Task.Delay(250);
            Assert.IsTrue(accVmReload.AutoPostOnSave, "AutoPostOnSave did not persist");
            Assert.IsTrue(accVmReload.RequireAuditBeforeClosing, "RequireAuditBeforeClosing did not persist");

            // 2) إدارة التهيئة: تصنيف بوصف + وحدة برمز + صندوق + بنك + طريقة دفع
            var initVm = provider.GetRequiredService<UC_Initialization_Management_VM>();
            await Task.Delay(250);
            Assert.IsTrue(initVm.ParentCategories.Count > 0);
            Assert.IsTrue(initVm.Currencies.Count > 0);
            Assert.IsTrue(initVm.CashBoxes.Count > 0, "Seeded cash box should appear");
            Assert.IsTrue(initVm.Banks.Count > 0, "Seeded bank should appear");

            initVm.CategoryName = "أجهزة شبكات";
            initVm.CategoryDescription = "تصنيف اختبارات التهيئة";
            await initVm.SaveCategoryCommand.ExecuteAsync(null);
            Assert.IsTrue(initVm.Categories.Any(c => c.Name == "أجهزة شبكات" && c.Description == "تصنيف اختبارات التهيئة"));

            initVm.UnitName = "علبة";
            initVm.UnitSymbol = "BOX";
            initVm.UnitDescription = "علبة كرتونية";
            await initVm.SaveUnitCommand.ExecuteAsync(null);
            Assert.IsTrue(initVm.Units.Any(u => u.Name == "علبة" && u.Symbol == "BOX" && u.Description == "علبة كرتونية"));

            initVm.CashBoxName = "صندوق الفرع الثاني";
            initVm.CashBoxDescription = "صندوق مبيعات الفرع";
            await initVm.SaveCashBoxCommand.ExecuteAsync(null);
            Assert.IsTrue(initVm.CashBoxes.Any(c => c.Name == "صندوق الفرع الثاني" && c.Description == "صندوق مبيعات الفرع"));

            initVm.BankName = "بنك التجربة التجاري";
            initVm.BankAccountNumber = "YE00123456789";
            initVm.BankPhone = "777000111";
            await initVm.SaveBankCommand.ExecuteAsync(null);
            Assert.IsTrue(initVm.Banks.Any(b => b.BankName == "بنك التجربة التجاري" && b.BankAccountNumber == "YE00123456789"));

            initVm.PaymentMethodName = "بطاقة مصرفية";
            initVm.PaymentMethodDescription = "دفع إلكتروني";
            await initVm.SavePaymentMethodCommand.ExecuteAsync(null);
            Assert.IsTrue(initVm.PaymentMethods.Any(p => p.Name == "بطاقة مصرفية" && p.Description == "دفع إلكتروني"));

            // 3) إعدادات النسخ الاحتياطي: الجدولة + عند الإغلاق + التنبيه + التكرار
            var buVm = provider.GetRequiredService<UC_Backup_Settings_VM>();
            await Task.Delay(200);
            Assert.IsTrue(buVm.BackupFrequencies.Count >= 4);
            buVm.EnableAutoBackup = true;
            buVm.BackupOnExit = true;
            buVm.AlertOnBackupFailure = false;
            buVm.SelectedBackupFrequency = "أسبوعياً";
            buVm.MaxBackupCopies = 7;
            await buVm.SaveBackupSettingsCommand.ExecuteAsync(null);

            var buSvc = provider.GetRequiredService<IBackupService>();
            var savedBu = await buSvc.GetSettingsAsync();
            Assert.IsTrue(savedBu.EnableAutoBackup);
            Assert.IsTrue(savedBu.BackupOnExit);
            Assert.IsFalse(savedBu.AlertOnBackupFailure);
            Assert.AreEqual("أسبوعياً", savedBu.Frequency);
            Assert.AreEqual(7, savedBu.MaxCopies);

            // 4) صيانة قاعدة البيانات: التحقق من تحميل خيارات الاتصال وتفعيل أمر الحفظ
            var dbMaintVm = provider.GetRequiredService<UC_Database_Maintenance_VM>();
            await Task.Delay(200);
            Assert.IsNotNull(dbMaintVm.SaveDbSettingsCommand);
            Assert.IsTrue(dbMaintVm.ConnectionTimeoutSeconds is >= 5 and <= 300);
        }

        [TestMethod]
        public async Task SalesInvoice_CustomerBalance_And_QuickSale_UnitAndPriceEditing()
        {
            await using var env = await TestEnvironment.CreateAsync();

            var services = new ServiceCollection();
            App.ConfigureServices(services, env.ConnectionString);
            var silent = new SilentMessageService();
            services.AddSingleton<IMessageService>(silent);
            using var provider = services.BuildServiceProvider();

            var auth = provider.GetRequiredService<IAuthService>();
            var login = await auth.LoginAsync("admin", "Admin@123");
            Assert.IsTrue(login.Success, login.Error);

            var unitSvc = provider.GetRequiredService<IUnitService>();
            var itemSvc = provider.GetRequiredService<IItemService>();
            var custSvc = provider.GetRequiredService<ICustomerService>();
            var salesSvc = provider.GetRequiredService<ISalesService>();

            var unit1 = await unitSvc.AddAsync("حبة اختبار");
            var unit2 = await unitSvc.AddAsync("كرتون اختبار");

            var itemId = await itemSvc.SaveAsync(new Item
            {
                Code = "POS-UNIT-01",
                Name = "صنف متعدد الوحدات",
                IsActive = true,
                Units = new List<ItemUnit>
                {
                    new() { UnitId = unit1, ConversionFactor = 1m, RetailPrice = 50m, WholesalePrice = 45m, IsDefault = true, IsSaleUnit = true },
                    new() { UnitId = unit2, ConversionFactor = 12m, RetailPrice = 550m, WholesalePrice = 520m, IsDefault = false, IsSaleUnit = false }
                }
            });

            var custId = (await custSvc.SaveAsync(new Customer { Name = "عميل الرصيد السابق", IsActive = true })).Id;
            var lk = await salesSvc.GetLookupsAsync(SalesInvoiceType.Normal);
            var whId = lk.Warehouses.First().Id;
            var curId = lk.Currencies.First(c => c.IsBase).Id;
            var savedItem = (await salesSvc.GetItemChoicesAsync(SalesInvoiceType.Normal)).First(i => i.Id == itemId);
            var pieceUnit = savedItem.Units.First(u => u.UnitId == unit1);

            // فاتورة سابقة آجلة بقيمة 300 للعميل
            await salesSvc.PostAsync(new SalesInvoiceDto
            {
                Date = DateTime.Today,
                InvoiceType = SalesInvoiceType.Normal,
                CustomerId = custId,
                WarehouseId = whId,
                CurrencyId = curId,
                ExchangeRate = 1m,
                PaymentMethod = PaymentMethod.Credit,
                PaidAmount = 0m,
                Lines = new List<SalesLineDto> { new() { ItemId = itemId, ItemUnitId = pieceUnit.Id, Quantity = 6m, UnitPrice = 50m } }
            });

            // 1) فتح فاتورة مبيعات جديدة واختيار العميل -> الرصيد السابق = 300، وعند إضافة 150 يصبح الصافي = 450
            var salesVm = provider.GetRequiredService<UC_Sales_Invoice_VM>();
            await Task.Delay(250);
            salesVm.SelectedCustomer = salesVm.Customers.First(c => c.Id == custId);
            await salesVm.RefreshCustomerBalanceAsync();
            Assert.AreEqual(300m, salesVm.CustomerPreviousBalance);
            Assert.AreEqual(300m, salesVm.CustomerNetBalance);

            salesVm.PickedItem = salesVm.ItemChoices.First(i => i.Id == itemId);
            salesVm.PickedQuantity = 3m;
            salesVm.AddPickedItemCommand.Execute(null);
            Assert.AreEqual(150m, salesVm.GrandTotal);
            Assert.AreEqual(300m, salesVm.CustomerPreviousBalance);
            Assert.AreEqual(450m, salesVm.CustomerNetBalance);

            // 2) البيع السريع: تعديل نوع الوحدة (حبة -> كرتون) وتعديل سعر البيع
            var quickVm = provider.GetRequiredService<UC_Quick_Sale_VM>();
            await Task.Delay(300);
            var card = quickVm.QuickItems.First(c => c.Item.Id == itemId);
            quickVm.AddItemToCartCommand.Execute(card);
            Assert.AreEqual(1, quickVm.CartItems.Count);
            var row = quickVm.CartItems[0];
            Assert.AreEqual(1m, row.Quantity);
            Assert.AreEqual(50m, row.UnitPrice);
            Assert.AreEqual(2, row.AvailableUnits.Count);

            var cartonUnit = row.AvailableUnits.First(u => u.UnitId == unit2);
            row.SelectedUnit = cartonUnit;
            Assert.AreEqual(cartonUnit.Id, row.ItemUnitId);
            Assert.AreEqual("كرتون اختبار", row.UnitName);
            Assert.AreEqual(550m, row.UnitPrice);
            Assert.AreEqual(550m, quickVm.GrandTotal);

            row.UnitPrice = 520m;
            Assert.AreEqual(520m, row.LineTotal);
            Assert.AreEqual(520m, quickVm.GrandTotal);
        }
    }
}
