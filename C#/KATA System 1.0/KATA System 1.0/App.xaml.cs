using System.Runtime.InteropServices;
using System.Windows;
using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Views.Services;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0_Data.Services;
using KATASystem_1_0.ViewModel;
using KATASystem_1_0.ViewModel.Settings_VM;
using KATASystem_1_0.Views;
using KATASystem_1_0.Views.Dialogs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace KATASystem_1_0
{
    public partial class App : Application
    {
        [DllImport("shell32.dll", SetLastError = true)]
        private static extern void SetCurrentProcessExplicitAppUserModelID(
            [MarshalAs(UnmanagedType.LPWStr)] string AppID);

        /// <summary>حاوية الخدمات (Dependency Injection). استعملها: App.Services.GetRequiredService&lt;T&gt;()</summary>
        public static IServiceProvider Services { get; private set; } = null!;
        private bool _exitBackupDone;

        protected override void OnStartup(StartupEventArgs e)
        {
            SetCurrentProcessExplicitAppUserModelID("KATA.ERP.System.1.0");

            var services = new ServiceCollection();
            ConfigureServices(services);
            Services = services.BuildServiceProvider();
            Helpers.AmountDisplay.Hook();

            base.OnStartup(e);
            _ = MigrateThenShowLoginAsync();
        }

        /// <summary>
        /// تحديث قاعدة البيانات تلقائياً (Migrate) قبل نافذة الدخول، دون حجب خيط الواجهة.
        /// عند فشل الاتصال يعرض الخطأ ويتيح تهيئة إعدادات الاتصال أو إعادة المحاولة أو الخروج.
        /// </summary>
        private async Task MigrateThenShowLoginAsync()
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            while (true)
            {
                try
                {
                    var factory = Services.GetRequiredService<IDbContextFactory<DBContext>>();
                    await using var db = await factory.CreateDbContextAsync();
                    await db.Database.MigrateAsync();
                    break;
                }
                catch (Exception ex)
                {
                    var msg = Services.GetRequiredService<IMessageService>();
                    var r = msg.Show(
                        "تعذر الاتصال بقاعدة البيانات أو تحديثها. تأكد من تشغيل SQL Server.\nاضغط «نعم» لتهيئة إعدادات الاتصال أو إعادة المحاولة، أو «لا» للخروج.",
                        "قاعدة البيانات", MessageType.Error, MessageBoxButtons.YesNo, details: ex.GetBaseException().Message);
                    if (r != DialogResult.Yes) { Shutdown(); return; }
                    var setup = new ConnectionSetupWindow();
                    if (setup.ShowDialog() != true) { Shutdown(); return; }
                }
            }
            await ApplySavedThemeAsync();
            try
            {
                ShowLoginThenMain();
            }
            catch (Exception ex)
            {
                var msg = Services.GetRequiredService<IMessageService>();
                msg.Show("حدث خطأ غير متوقع أثناء فتح التطبيق.", "خطأ التشغيل", MessageType.Error, details: ex.GetBaseException().Message);
                Shutdown();
            }
        }

        /// <summary>
        /// تسجيل الدخول أولاً ثم النافذة الرئيسية. أثناء الدخول لا نغلق التطبيق عند إغلاق نافذة الدخول (ShutdownMode)،
        /// وكل العمليات async بدون حجب خيط الواجهة.
        /// </summary>
        private void ShowLoginThenMain()
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var vm = Services.GetRequiredService<LoginViewModel>();
            var login = new LoginWindow { DataContext = vm };
            LoginResult? success = null;
            vm.LoginSucceeded += r => { success = r; login.DialogResult = true; };
            vm.CloseRequested += () => login.DialogResult = false;
            if (login.ShowDialog() != true || success == null) { Shutdown(); return; }

            if (success.MustChangePassword)
            {
                var auth = Services.GetRequiredService<IAuthService>();
                var win = new ForceChangePasswordWindow(async (cur, pw, _) =>
                {
                    try { await auth.ChangeOwnPasswordAsync(success.UserId, cur, pw); return null; }
                    catch (ValidationException vex) { return vex.Message; }
                    catch (Exception ex) { return "تعذر تغيير كلمة المرور: " + ex.GetBaseException().Message; }
                });
                if (win.ShowDialog() != true) { Shutdown(); return; }
            }

            var main = new MainWindow();
            MainWindow = main;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            main.Show();
            _ = RunScheduledBackupIfDueAsync();
        }

        private static async Task RunScheduledBackupIfDueAsync()
        {
            try
            {
                var backup = Services.GetRequiredService<IBackupService>();
                await Task.Run(() => backup.TryRunAutomaticBackupAsync("نسخة تلقائية مجدولة", forceRun: false));
            }
            catch (Exception ex)
            {
                try
                {
                    var settings = Services.GetRequiredService<ISettingsService>();
                    var g = await settings.GetGroupAsync("Backup");
                    if (!g.TryGetValue("AlertOnBackupFailure", out var v) || v != "0")
                    {
                        var msg = Services.GetRequiredService<IMessageService>();
                        msg.Show("فشل النسخ الاحتياطي التلقائي المجدول:\n" + ex.GetBaseException().Message, "النسخ الاحتياطي التلقائي", MessageType.Warning);
                    }
                }
                catch { }
            }
        }

        /// <summary>تسجيل الخروج والعودة إلى شاشة الدخول لتبديل المستخدم بأمان.</summary>
        public async Task LogoutAndReloginAsync()
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try
            {
                var auth = Services.GetRequiredService<IAuthService>();
                await auth.LogoutAsync();
            }
            catch { }

            foreach (var win in Windows.OfType<Window>().ToList())
            {
                try { win.Close(); } catch { }
            }
            MainViewModel.ResetOpenWindows();
            ShowLoginThenMain();
        }

        /// <summary>إغلاق النظام بالكامل بعد تسجيل الخروج وتنفيذ النسخ الاحتياطي عند الإغلاق إن كان مفعّلاً.</summary>
        public async Task ExitApplicationAsync()
        {
            try
            {
                var cur = Services?.GetService<ICurrentUser>();
                if (cur?.Id != null && !_exitBackupDone)
                {
                    _exitBackupDone = true;
                    var backup = Services!.GetRequiredService<IBackupService>();
                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                    await Task.Run(() => backup.TryRunAutomaticBackupAsync("نسخة تلقائية عند إغلاق النظام", forceRun: true, cts.Token), cts.Token);
                }
            }
            catch { }

            try
            {
                var auth = Services?.GetService<IAuthService>();
                if (auth != null) await auth.LogoutAsync();
            }
            catch { }

            Shutdown();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            try
            {
                var cur = Services?.GetService<ICurrentUser>();
                if (cur?.Id != null && !_exitBackupDone)
                {
                    _exitBackupDone = true;
                    var backup = Services!.GetRequiredService<IBackupService>();
                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                    Task.Run(() => backup.TryRunAutomaticBackupAsync("نسخة تلقائية عند إغلاق النظام", forceRun: true, cts.Token), cts.Token)
                        .Wait(TimeSpan.FromSeconds(15));
                }
            }
            catch { /* لا نمنع إغلاق التطبيق عند تعذر النسخ */ }
            base.OnExit(e);
        }

        /// <summary>
        /// تطبيق المظهر وحجم الخط وحالة القائمة الجانبية المحفوظة دون حجب الواجهة.
        /// لا نستعمل .GetResult() على خيط الواجهة أبداً (يسبب Deadlock فلا تظهر النوافذ).
        /// إن لم تتوفر القاعدة تبقى القيم الافتراضية.
        /// </summary>
        private static async Task ApplySavedThemeAsync()
        {
            try
            {
                var settings = Services.GetRequiredService<ISettingsService>();
                var (company, generalSettings) = await Task.Run(async () =>
                {
                    var c = await settings.GetCompanyAsync();
                    var g = await settings.GetGroupAsync(GeneralSettingKeys.Group);
                    return (c, g);
                });

                ThemeManager.ApplyTheme(company.IsDarkMode);

                int fontSize = generalSettings.TryGetValue(GeneralSettingKeys.FontSize, out var fs)
                    && int.TryParse(fs, out var parsedFontSize)
                    ? parsedFontSize
                    : ThemeManager.DefaultFontSize;
                ThemeManager.ApplyFontSize(fontSize);

                bool compactSidebar = generalSettings.TryGetValue(GeneralSettingKeys.CompactSidebar, out var cs)
                    && bool.TryParse(cs, out var parsedCompact)
                    && parsedCompact;
                ThemeManager.ApplyCompactSidebar(compactSidebar);

                bool showDecimals = generalSettings.TryGetValue(GeneralSettingKeys.ShowDecimalPlaces, out var sd)
                    && bool.TryParse(sd, out var parsedDecimals)
                    && parsedDecimals;
                AmountFormat.ShowDecimals = showDecimals;
            }
            catch { }
        }

        // كل الخدمات الجديدة تتسجل هنا (المراحل القادمة: خدمات الأقسام، المستخدم الحالي، ...)
        public static void ConfigureServices(IServiceCollection services, string? connectionStringOverride = null)
        {
            services.AddSingleton<IMessageService, MessageService>();
            // كل شاشة/خدمة تنشئ DBContext قصير العمر لكل عملية (حفظ أو استعلام) بدل سياق واحد طويل العمر:
            // using var db = factory.CreateDbContext();  (يمنع تضخم ChangeTracker وبقاء بيانات قديمة)
            services.AddDbContextFactory<DBContext>((_, o) => o.UseSqlServer(connectionStringOverride ?? DBContext.CurrentConnectionString));

            // خدمات المرحلة 2
            services.AddSingleton<ICurrentUser, CurrentUser>();
            services.AddSingleton<ISequenceService, SequenceService>();
            services.AddSingleton<IAuditService, AuditService>();
            services.AddSingleton<ISettingsService, SettingsService>();
            services.AddTransient<UC_General_Settings_VM>();
            services.AddSingleton<IPermissionService, PermissionService>();
            services.AddSingleton<IAuthService, AuthService>();
            services.AddSingleton<IUserService, UserService>();
            services.AddTransient<LoginViewModel>();
            services.AddTransient<UC_Users_Permissions_VM>();
            services.AddSingleton<IAccountService, AccountService>();
            services.AddTransient<KATASystem_1_0.ViewModel.Accounting_VM.UC_Chart_Of_Accounts_VM>();
            services.AddSingleton<IWarehouseService, WarehouseService>();
            services.AddSingleton<IItemCategoryService, ItemCategoryService>();
            services.AddSingleton<IUnitService, UnitService>();
            services.AddSingleton<IItemService, ItemService>();
            services.AddTransient<KATASystem_1_0.ViewModel.Warehouse_VM.UC_Warehous_VM>();
            services.AddTransient<KATASystem_1_0.ViewModel.Warehouse_VM.UC_Item_Card_VM>();
            services.AddTransient<KATASystem_1_0.ViewModel.Warehouse_VM.UC_Items_Management_VM>();
            services.AddSingleton<ISupplierService, SupplierService>();
            services.AddSingleton<ICustomerService, CustomerService>();
            services.AddSingleton<IPurchaseService, PurchaseService>();
            services.AddSingleton<IPurchaseReturnService, PurchaseReturnService>();
            services.AddSingleton<ISalesService, SalesService>();
            services.AddSingleton<ISalesReturnService, SalesReturnService>();
            services.AddSingleton<IVoucherService, VoucherService>();
            services.AddSingleton<IJournalService, KATASystem_1_0_Data.Services.JournalService>();
            services.AddSingleton<IStockService, KATASystem_1_0_Data.Services.StockService>();
            services.AddSingleton<IPartyLedgerService, PartyLedgerService>();
            services.AddSingleton<IFinancialReportService, KATASystem_1_0_Data.Services.FinancialReportService>();
            services.AddSingleton<IOperationalReportService, KATASystem_1_0_Data.Services.OperationalReportService>();
            services.AddTransient<KATASystem_1_0.ViewModel.Sales_VM.UC_Sales_Reports_VM>();
            services.AddTransient<UC_Procurement_Reports_VM>();
            services.AddTransient<KATASystem_1_0.ViewModel.Warehouse_VM.UC_Warehous_Reports_VM>();
            services.AddSingleton<IAuditQueryService, KATASystem_1_0_Data.Services.AuditQueryService>();
            services.AddTransient<UC_Audit_Log_VM>();
            services.AddTransient<UC_Accounting_Settings_VM>();
            services.AddTransient<UC_Warehouse_Settings_VM>();
            services.AddTransient<UC_Sales_Purchases_Settings_VM>();
            services.AddSingleton<IPostingService, KATASystem_1_0_Data.Services.PostingService>();
            services.AddTransient<KATASystem_1_0.ViewModel.Accounting_VM.UC_Documents_Posting_VM>();
            services.AddTransient<KATASystem_1_0.ViewModel.Accounting_VM.UC_Stock_Movements_Posting_VM>();
            services.AddSingleton<ICurrencyService, KATASystem_1_0_Data.Services.CurrencyService>();
            services.AddTransient<UC_Initialization_Management_VM>();
            services.AddSingleton<IDatabaseService, KATASystem_1_0_Data.Services.DatabaseService>();
            services.AddTransient<KATASystem_1_0.ViewModel.Database_VM.UC_Database_Settings_VM>();
            services.AddTransient<KATASystem_1_0.ViewModel.Database_VM.UC_Database_Maintenance_VM>();
            services.AddTransient<KATASystem_1_0.ViewModel.Backup_VM.UC_Backup_Settings_VM>();
            services.AddSingleton<IBackupService, KATASystem_1_0_Data.Services.BackupService>();
            services.AddTransient<KATASystem_1_0.ViewModel.Backup_VM.UC_Backup_Restore_VM>();
            services.AddTransient<KATASystem_1_0.ViewModel.Sales_VM.UC_Sales_Invoice_VM>();
            services.AddTransient<KATASystem_1_0.ViewModel.Sales_VM.UC_Quick_Sale_VM>();
            services.AddTransient<KATASystem_1_0.ViewModel.Accounting_VM.UC_Payment_Voucher_VM>();
            services.AddTransient<KATASystem_1_0.ViewModel.Accounting_VM.UC_Financial_Reports_VM>();
            services.AddTransient<KATASystem_1_0.ViewModel.Accounting_VM.UC_Journal_Entry_VM>();
            services.AddTransient<KATASystem_1_0.ViewModel.Accounting_VM.UC_Journal_Posting_VM>();
            services.AddTransient<KATASystem_1_0.ViewModel.Warehouse_VM.UC_Stock_Balance_VM>();
            services.AddTransient<KATASystem_1_0.ViewModel.Warehouse_VM.UC_Stock_Transfer_VM>();
            services.AddTransient<KATASystem_1_0.ViewModel.Warehouse_VM.UC_Inventory_Count_VM>();
            services.AddTransient<KATASystem_1_0.ViewModel.Sales_VM.UC_Sales_Return_VM>();
            services.AddTransient<KATASystem_1_0.ViewModel.Sales_VM.UC_Sales_Management_VM>();
            services.AddTransient<UC_Rerurns_VM>();
            services.AddTransient<UC_Purchase_Invoice_VM>();
            services.AddTransient<UC_Procurement_Management_VM>();
            services.AddTransient<UC_ADD_Supplier_VM>();
            services.AddTransient<UC_supp_man_VM>();
            services.AddTransient<KATASystem_1_0.ViewModel.Sales_VM.UC_Add_Customer_VM>();
            services.AddTransient<KATASystem_1_0.ViewModel.Sales_VM.UC_Customers_Management_VM>();
        }
    }
}
