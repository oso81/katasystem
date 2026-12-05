using System.Runtime.InteropServices;
using System.Windows;
using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Views.Services;
using KATASystem_1_0_Data.SQlOperations;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0_Data.Services;
using KATASystem_1_0.ViewModel.Settings_VM;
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

        protected override void OnStartup(StartupEventArgs e)
        {
            SetCurrentProcessExplicitAppUserModelID("KATA.ERP.System.1.0");

            var services = new ServiceCollection();
            ConfigureServices(services);
            Services = services.BuildServiceProvider();

            base.OnStartup(e);
            try
            {
                // تطبيق المظهر المحفوظ (فاتح/داكن). إن لم تتوفر القاعدة بعد يبقى الافتراضي
                var company = Services.GetRequiredService<ISettingsService>().GetCompanyAsync().GetAwaiter().GetResult();
                ThemeManager.ApplyTheme(company.IsDarkMode);
            }
            catch { }
        }

        // كل الخدمات الجديدة تتسجل هنا (المراحل القادمة: خدمات الأقسام، المستخدم الحالي، ...)
        private static void ConfigureServices(IServiceCollection services)
        {
            services.AddSingleton<IMessageService, MessageService>();
            // كل شاشة/خدمة تنشئ DBContext قصير العمر لكل عملية (حفظ أو استعلام) بدل سياق واحد طويل العمر:
            // using var db = factory.CreateDbContext();  (يمنع تضخم ChangeTracker وبقاء بيانات قديمة)
            services.AddDbContextFactory<DBContext>(o => o.UseSqlServer(DBContext.DefaultConnectionString));
            services.AddTransient<IDataHelper<Supplier>, Supplier_Entity>();

            // خدمات المرحلة 2
            services.AddSingleton<ICurrentUser, CurrentUser>();
            services.AddSingleton<ISequenceService, SequenceService>();
            services.AddSingleton<IAuditService, AuditService>();
            services.AddSingleton<ISettingsService, SettingsService>();
            services.AddTransient<UC_General_Settings_VM>();
        }
    }
}
