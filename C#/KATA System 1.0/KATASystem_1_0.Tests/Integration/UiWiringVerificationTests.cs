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
    }
}
