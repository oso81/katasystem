using CommunityToolkit.Mvvm.Input;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using KATASystem_1_0.ViewModel.Settings_VM;
using Microsoft.Extensions.DependencyInjection;

namespace KATASystem_1_0.ViewModel
{
    public class UC_Main_Settings_VM : ObservableObject
    {
        // =====================================================================
        // أوامر شاشات الإعدادات والتهيئة والأمان
        // =====================================================================
        public ICommand Open_GeneralSettingsCommand { get; }
        public ICommand Open_InitializationCommand { get; }
        public ICommand Open_AccountingSettingsCommand { get; }
        public ICommand Open_WarehouseSettingsCommand { get; }
        public ICommand Open_SalesPurchasesSettingsCommand { get; }
        public ICommand Open_UsersPermissionsCommand { get; }
        public ICommand Open_AuditLogCommand { get; }

        // =====================================================================
        // الشاشة الفرعية الحالية داخل قسم الإعدادات
        // =====================================================================
        private object? _currentViewModelSettings;
        public object? CurrentViewModel_settings
        {
            get => _currentViewModelSettings;
            set => SetProperty(ref _currentViewModelSettings, value);
        }

        public UC_Main_Settings_VM()
        {
            Open_GeneralSettingsCommand = new RelayCommand(Open_GeneralSettings);
            Open_InitializationCommand = new RelayCommand(Open_Initialization);
            Open_AccountingSettingsCommand = new RelayCommand(Open_AccountingSettings);
            Open_WarehouseSettingsCommand = new RelayCommand(Open_WarehouseSettings);
            Open_SalesPurchasesSettingsCommand = new RelayCommand(Open_SalesPurchasesSettings);
            Open_UsersPermissionsCommand = new RelayCommand(Open_UsersPermissions);
            Open_AuditLogCommand = new RelayCommand(Open_AuditLog);

            // تهيئة الإعدادات العامة افتراضياً داخل التبويب الرئيسي دون إرسال رسائل تبويب أثناء الإنشاء
            CurrentViewModel_settings = App.Services.GetRequiredService<UC_General_Settings_VM>();
        }

        private void NavigateTo(object viewModel, string title)
        {
            WeakReferenceMessenger.Default.Send(new ChangeTitleMessag(title));
            // تمرير viewModel لفتح التبويب مع إخفاء شريط السجلات (false)
            WeakReferenceMessenger.Default.Send(new ToolbarMessage(false, viewModel));
        }

        public void Open_GeneralSettings() => NavigateTo(App.Services.GetRequiredService<UC_General_Settings_VM>(), "الإعدادات العامة");
        public void Open_Initialization() => NavigateTo(App.Services.GetRequiredService<UC_Initialization_Management_VM>(), "إدارة التهيئة");
        public void Open_AccountingSettings() => NavigateTo(App.Services.GetRequiredService<UC_Accounting_Settings_VM>(), "إعدادات الحسابات");
        public void Open_WarehouseSettings() => NavigateTo(App.Services.GetRequiredService<UC_Warehouse_Settings_VM>(), "إعدادات المستودعات");
        public void Open_SalesPurchasesSettings() => NavigateTo(App.Services.GetRequiredService<UC_Sales_Purchases_Settings_VM>(), "إعدادات المبيعات والمشتريات");
        public void Open_UsersPermissions() => NavigateTo(App.Services.GetRequiredService<UC_Users_Permissions_VM>(), "المستخدمون والصلاحيات");
        public void Open_AuditLog() => NavigateTo(App.Services.GetRequiredService<UC_Audit_Log_VM>(), "سجل العمليات والرقابة");
    }
}