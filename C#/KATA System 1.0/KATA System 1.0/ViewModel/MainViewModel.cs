using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.ViewModel.Backup_VM;
using KATASystem_1_0.Views.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace KATASystem_1_0.ViewModel
{
    public class MainViewModel : ObservableObject
    {
        private static MainViewModel? _activeNavigationTarget;
        private static readonly List<(MainViewModel ViewModel, Window Window)> _openInstances = new();

        private readonly bool _isSecondary;
        private string _currentScreenKey = "Home";
        public Action? RequestClose { get; set; }

        // 1. أوامر التنقل في القائمة الجانبية ومسار التنقل وتبديل الثيم
        public ICommand OpenHomeCommand { get; }
        public ICommand ResetToHomeCommand { get; }
        public ICommand OpenSuppliersCommand { get; }
        public ICommand OpenWarhouseCommand { get; }
        public ICommand OpenSaleCommand { get; }
        public ICommand OpenAccountingCommand { get; }
        public ICommand OpenSettingsCommand { get; }
        public ICommand OpenDatabaseCommand { get; }
        public ICommand OpenBackupCommand { get; }
        public ICommand ToggleThemeCommand { get; }

        // أوامر مسار التنقل (Breadcrumb) والشريط الفرعي
        public ICommand ReturnToModuleRootCommand { get; }
        public ICommand CloseSubScreenCommand { get; }
        public ICommand CloseModuleCommand { get; }
        public ICommand ExecuteSubNavActionCommand { get; }

        // 2. متغيرات ViewModels للأقسام
        private SupplierViewModel? _supplierView;
        private UC_Main_Warehouse_VM? main_Warehouse_VM;
        private UC_Main_Sales_VM? _salesView;
        private UC_Main_Accounting_VM? _accountingView;
        private UC_Main_Settings_VM? _settingsView;
        private UC_Main_Database_VM? _databaseView;
        private UC_Main_Backup_VM? _backupView;

        private Action? _reopenCurrentModuleAction;
        private Action<MainViewModel>? _currentModuleInitializer;

        // 3. خصائص النافذة الرئيسية ومسار التنقل
        private string? _title;
        public string? Title
        {
            get => _title;
            set => SetProperty(ref _title, value);
        }

        private string _currentModuleTitle = "لوحة التحكم";
        public string CurrentModuleTitle
        {
            get => _currentModuleTitle;
            set
            {
                if (SetProperty(ref _currentModuleTitle, value))
                    OnPropertyChanged(nameof(IsNotHome));
            }
        }

        public bool IsNotHome => !string.Equals(CurrentModuleTitle, "لوحة التحكم", StringComparison.Ordinal);

        private string _currentSubScreenTitle = string.Empty;
        public string CurrentSubScreenTitle
        {
            get => _currentSubScreenTitle;
            set
            {
                if (SetProperty(ref _currentSubScreenTitle, value))
                    OnPropertyChanged(nameof(HasSubScreen));
            }
        }

        public bool HasSubScreen => !string.IsNullOrWhiteSpace(CurrentSubScreenTitle);

        private object? _currentViewModel;
        public object? CurrentViewModel
        {
            get => _currentViewModel;
            set => SetProperty(ref _currentViewModel, value);
        }

        private bool _isDarkMode;
        public bool IsDarkMode
        {
            get => _isDarkMode;
            set => SetProperty(ref _isDarkMode, value);
        }

        // 4. التحكم في شريط الإجراءات الموحد
        private object? _activeToolbarVM;
        public object? ActiveToolbarVM
        {
            get => _activeToolbarVM;
            set => SetProperty(ref _activeToolbarVM, value);
        }

        private bool _isActionToolbarVisible;
        public bool IsActionToolbarVisible
        {
            get => _isActionToolbarVisible;
            set => SetProperty(ref _isActionToolbarVisible, value);
        }

        // 5. أزرار الشريط العلوي للأقسام
        public ObservableCollection<AdministrationAction> AdministrationActions { get; }
            = new ObservableCollection<AdministrationAction>();

        // 6. Constructors
        public MainViewModel() : this(isSecondary: false)
        {
        }

        public MainViewModel(bool isSecondary)
        {
            _isSecondary = isSecondary;

            if (!_isSecondary && Application.Current != null)
            {
                Application.Current.ShutdownMode = ShutdownMode.OnMainWindowClose;
            }

            // أوامر القائمة الجانبية
            OpenHomeCommand = new RelayCommand(() => NavigateModule("Home", vm => vm.EnterHomeInternal()));
            ResetToHomeCommand = new RelayCommand(EnterHomeInternal);

            OpenSuppliersCommand = new RelayCommand(() => NavigateModule("Suppliers", vm => vm.EnterSuppInternal()));
            OpenWarhouseCommand = new RelayCommand(() => NavigateModule("Warehouse", vm => vm.EnterWHInternal()));
            OpenSaleCommand = new RelayCommand(() => NavigateModule("Sales", vm => vm.EnterSaleInternal()));
            OpenAccountingCommand = new RelayCommand(() => NavigateModule("Accounting", vm => vm.EnterAccountingInternal()));
            OpenSettingsCommand = new RelayCommand(() => NavigateModule("Settings", vm => vm.EnterSettingsInternal()));
            OpenDatabaseCommand = new RelayCommand(() => NavigateModule("Database", vm => vm.EnterDatabaseInternal()));
            OpenBackupCommand = new RelayCommand(() => NavigateModule("Backup", vm => vm.EnterBackupInternal()));

            // أوامر مسار التنقل (Breadcrumb)
            ReturnToModuleRootCommand = new RelayCommand(() => _reopenCurrentModuleAction?.Invoke());
            CloseSubScreenCommand = new RelayCommand(() => _reopenCurrentModuleAction?.Invoke());
            CloseModuleCommand = new RelayCommand(() =>
            {
                if (_isSecondary)
                    RequestClose?.Invoke();
                else
                    EnterHomeInternal();
            });

            // أمر فتح الشاشات الفرعية من الشريط العلوي
            ExecuteSubNavActionCommand = new RelayCommand<AdministrationAction>(ExecuteSubNavAction);

            // الوضع الليلي
            IsDarkMode = ThemeManager.IsDarkMode;
            ToggleThemeCommand = new RelayCommand(() =>
            {
                ThemeManager.ToggleTheme();
                IsDarkMode = ThemeManager.IsDarkMode;
            });

            // تحديث عنوان الشاشة للنافذة النشطة فقط
            WeakReferenceMessenger.Default.Register<ChangeTitleMessag>(this, (r, m) =>
            {
                if (!ReferenceEquals(_activeNavigationTarget, this)) return;

                if (!string.IsNullOrWhiteSpace(m.Title))
                {
                    Title = m.Title;
                    if (!string.Equals(m.Title, CurrentModuleTitle, StringComparison.Ordinal))
                        CurrentSubScreenTitle = m.Title;
                }
            });

            // فتح الشاشة الفرعية وضبط شريط الإجراءات للنافذة النشطة فقط
            WeakReferenceMessenger.Default.Register<ToolbarMessage>(this, (r, msg) =>
            {
                if (!ReferenceEquals(_activeNavigationTarget, this)) return;

                if (msg.TargetViewModel != null)
                {
                    CurrentViewModel = null;
                    CurrentViewModel = msg.TargetViewModel;

                    IsActionToolbarVisible = msg.IsVisible;
                    ActiveToolbarVM = msg.IsVisible ? msg.TargetViewModel : null;

                    if (!string.IsNullOrWhiteSpace(Title) &&
                        !string.Equals(Title, CurrentModuleTitle, StringComparison.Ordinal))
                    {
                        CurrentSubScreenTitle = Title;
                    }
                }
                else
                {
                    IsActionToolbarVisible = msg.IsVisible;
                    ActiveToolbarVM = msg.IsVisible ? CurrentViewModel : null;
                }
            });

            if (!isSecondary)
            {
                EnterHomeInternal();
            }
        }

        // ==========================================================
        // منطق فتح الشاشات في نافذة جديدة بدون تكرار
        // ==========================================================
        private bool TryActivateExistingWindow(string key)
        {
            CleanupClosedInstances();

            var existing = _openInstances.FirstOrDefault(x =>
                string.Equals(x.ViewModel._currentScreenKey, key, StringComparison.OrdinalIgnoreCase));

            if (existing.Window != null)
            {
                if (existing.Window.WindowState == WindowState.Minimized)
                    existing.Window.WindowState = WindowState.Normal;
                existing.Window.Activate();
                return true;
            }

            return false;
        }

        private static void CleanupClosedInstances()
        {
            _openInstances.RemoveAll(x => !x.Window.IsLoaded);

            if (Application.Current?.MainWindow != null &&
                !_openInstances.Any(x => ReferenceEquals(x.Window, Application.Current.MainWindow)) &&
                Application.Current.MainWindow.DataContext is MainViewModel primaryVM)
            {
                _openInstances.Insert(0, (primaryVM, Application.Current.MainWindow));
            }
        }

        private void NavigateModule(string moduleKey, Action<MainViewModel> moduleInitializer)
        {
            if (CurrentViewModel is HomeViewModel || CurrentViewModel == null)
            {
                _activeNavigationTarget = this;
                _currentScreenKey = moduleKey;
                moduleInitializer(this);
                return;
            }

            if (TryActivateExistingWindow(moduleKey))
                return;

            OpenInNewMainWindow(moduleKey, moduleInitializer);
        }

        private void ExecuteSubNavAction(AdministrationAction? action)
        {
            if (action == null) return;

            string screenKey = !string.IsNullOrWhiteSpace(action.Key) ? action.Key : action.Title;

            // إذا كانت الشاشة مفتوحة مسبقاً، فعّل نافذتها مباشرة دون فتح نسخة مكررة
            if (TryActivateExistingWindow(screenKey))
                return;

            if (!HasSubScreen)
            {
                _activeNavigationTarget = this;
                _currentScreenKey = screenKey;
                action.ICommand?.Execute(null);

                if (!string.IsNullOrWhiteSpace(action.Title))
                {
                    Title = action.Title;
                    CurrentSubScreenTitle = action.Title;
                }
                return;
            }

            var initializer = _currentModuleInitializer;
            if (initializer == null) return;

            OpenInNewMainWindow(screenKey, nextVM =>
            {
                initializer(nextVM);

                var matchingAction = nextVM.AdministrationActions.FirstOrDefault(a =>
                    (!string.IsNullOrEmpty(action.Key) && a.Key == action.Key) ||
                    a.Title == action.Title);

                _activeNavigationTarget = nextVM;
                nextVM._currentScreenKey = screenKey;
                matchingAction?.ICommand?.Execute(null);

                if (!string.IsNullOrWhiteSpace(action.Title))
                {
                    nextVM.Title = action.Title;
                    nextVM.CurrentSubScreenTitle = action.Title;
                }
            });
        }

        private void OpenInNewMainWindow(string screenKey, Action<MainViewModel> configureNewVM)
        {
            var nextVM = new MainViewModel(isSecondary: true)
            {
                _currentScreenKey = screenKey
            };

            _activeNavigationTarget = nextVM;
            configureNewVM(nextVM);

            var nextWindow = new MainWindow();
            _activeNavigationTarget = nextVM;
            nextWindow.DataContext = nextVM;

            nextVM.RequestClose = () => nextWindow.Close();

            _openInstances.Add((nextVM, nextWindow));
            nextWindow.Closed += (_, _) => _openInstances.RemoveAll(x => ReferenceEquals(x.Window, nextWindow));

            // إظهار معاينة كل الشاشات المفتوحة تحت أيقونة التطبيق في شريط مهام Windows
            nextWindow.ShowInTaskbar = true;
            nextWindow.Show();
            nextWindow.Activate();
        }

        // ==========================================================
        // تهيئة الدخول لأي إدارة بحالة نظيفة
        // ==========================================================
        private void EnterModule(
            string moduleKey,
            string moduleTitle,
            object freshModuleViewModel,
            Action loadActions,
            Action reopenAction,
            Action<MainViewModel> moduleInitializer)
        {
            _activeNavigationTarget = this;
            _currentScreenKey = moduleKey;
            HideActionToolbar();
            CurrentSubScreenTitle = string.Empty;
            CurrentModuleTitle = moduleTitle;
            Title = moduleTitle;
            _reopenCurrentModuleAction = reopenAction;
            _currentModuleInitializer = moduleInitializer;

            loadActions();

            CurrentViewModel = null;
            CurrentViewModel = freshModuleViewModel;
        }

        private void HideActionToolbar()
        {
            IsActionToolbarVisible = false;
            ActiveToolbarVM = null;
        }

        public void OpenHome() => NavigateModule("Home", vm => vm.EnterHomeInternal());
        public void OpenSupp() => NavigateModule("Suppliers", vm => vm.EnterSuppInternal());
        public void OpenSale() => NavigateModule("Sales", vm => vm.EnterSaleInternal());
        public void OpenWH() => NavigateModule("Warehouse", vm => vm.EnterWHInternal());
        public void OpenAccounting() => NavigateModule("Accounting", vm => vm.EnterAccountingInternal());
        public void OpenSettings() => NavigateModule("Settings", vm => vm.EnterSettingsInternal());
        public void OpenDatabase() => NavigateModule("Database", vm => vm.EnterDatabaseInternal());
        public void OpenBackup() => NavigateModule("Backup", vm => vm.EnterBackupInternal());

        private void EnterHomeInternal()
        {
            EnterModule("Home", "لوحة التحكم", new HomeViewModel(this), () => AdministrationActions.Clear(), EnterHomeInternal, vm => vm.EnterHomeInternal());
        }

        private void EnterSuppInternal()
        {
            _supplierView = new SupplierViewModel();
            EnterModule("Suppliers", "إدارة المشتريات", _supplierView, LoadPurchaseActions, EnterSuppInternal, vm => vm.EnterSuppInternal());
        }

        private void EnterSaleInternal()
        {
            _salesView = new UC_Main_Sales_VM();
            EnterModule("Sales", "إدارة المبيعات", _salesView, LoadSalesActions, EnterSaleInternal, vm => vm.EnterSaleInternal());
        }

        private void EnterWHInternal()
        {
            main_Warehouse_VM = new UC_Main_Warehouse_VM();
            EnterModule("Warehouse", "المستودعات", main_Warehouse_VM, LoadWarehouseActions, EnterWHInternal, vm => vm.EnterWHInternal());
        }

        private void EnterAccountingInternal()
        {
            _accountingView = new UC_Main_Accounting_VM();
            EnterModule("Accounting", "إدارة الحسابات", _accountingView, LoadAccountingActions, EnterAccountingInternal, vm => vm.EnterAccountingInternal());
        }

        private void EnterSettingsInternal()
        {
            _settingsView = new UC_Main_Settings_VM();
            EnterModule("Settings", "الإعدادات والتهيئة", _settingsView, LoadSettingsActions, EnterSettingsInternal, vm => vm.EnterSettingsInternal());
        }

        private void EnterDatabaseInternal()
        {
            _databaseView = new UC_Main_Database_VM();
            EnterModule("Database", "إدارة قاعدة البيانات", _databaseView, LoadDatabaseActions, EnterDatabaseInternal, vm => vm.EnterDatabaseInternal());
        }

        private void EnterBackupInternal()
        {
            _backupView = new UC_Main_Backup_VM();
            EnterModule("Backup", "النسخ الاحتياطي", _backupView, LoadBackupActions, EnterBackupInternal, vm => vm.EnterBackupInternal());
        }

        public void SetTitle(string title)
        {
            Title = title;
        }

        // ==========================================================
        // دوال تحميل أزرار الشريط العلوي لكل قسم
        // ==========================================================
        private void LoadPurchaseActions()
        {
            AdministrationActions.Clear();
            if (_supplierView is null) return;

            AdministrationActions.Add(new AdministrationAction { Key = "AddSupplier", Title = "إضافة مورد", ToolTip = "إضافة مورد", ICommand = _supplierView.Open_ADDSuppliersCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "SuppliersIcon", Title = "إدارة الموردين", ToolTip = "إدارة الموردين", ICommand = _supplierView.Open_Supplier_Management_liersCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "PurchaseInvoices", Title = "فاتورة شراء", ToolTip = "إضافة فاتورة شراء", ICommand = _supplierView.Open_Purchase_InvoiceCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "PurchaseReturn", Title = "مرتجع شراء", ToolTip = "إضافة مرتجع شراء", ICommand = _supplierView.Open_RerchasCommansd });
            AdministrationActions.Add(new AdministrationAction { Key = "PurchasesIcon", Title = "إدارة المشتريات", ToolTip = "إدارة المشتريات", ICommand = _supplierView.Open_Procurement_ManagementCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "Reports", Title = "التقارير", ToolTip = "تقارير المشتريات", ICommand = _supplierView.Open_Procurement_ReportsCommand });
        }

        private void LoadWarehouseActions()
        {
            AdministrationActions.Clear();
            if (main_Warehouse_VM is null) return;

            AdministrationActions.Add(new AdministrationAction { Key = "Warehouses", Title = "إدارة المستودعات", ToolTip = "إدارة المستودعات", ICommand = main_Warehouse_VM.Open_WarehousesCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "ItemCard", Title = "بطاقة الصنف", ToolTip = "بطاقة الصنف", ICommand = main_Warehouse_VM.Open_ItemCardCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "StockBalance", Title = "أرصدة المخزون", ToolTip = "أرصدة المخزون", ICommand = main_Warehouse_VM.Open_StockBalanceCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "InventoryCount", Title = "الجرد المخزني", ToolTip = "الجرد المخزني", ICommand = main_Warehouse_VM.Open_InventoryCountCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "StockTransfer", Title = "التحويل المخزني", ToolTip = "التحويل المخزني", ICommand = main_Warehouse_VM.Open_StockTransferCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "ItemsManagement", Title = "إدارة الأصناف", ToolTip = "إدارة الأصناف", ICommand = main_Warehouse_VM.Open_ItemsManagementCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "WarehousReports", Title = "التقارير", ToolTip = "تقارير المخزن", ICommand = main_Warehouse_VM.Open_WarehousReports });
        }

        private void LoadSalesActions()
        {
            AdministrationActions.Clear();
            if (_salesView is null) return;

            AdministrationActions.Add(new AdministrationAction { Key = "AddCustomer", Title = "إضافة عميل", ToolTip = "إضافة عميل", ICommand = _salesView.Open_AddCustomerCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "CustomersMan", Title = "إدارة العملاء", ToolTip = "إدارة العملاء", ICommand = _salesView.Open_CustomersManagementCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "SalesInvoice", Title = "فاتورة بيع", ToolTip = "فاتورة مبيعات", ICommand = _salesView.Open_SalesInvoiceCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "QuickSale", Title = "بيع سريع", ToolTip = "فاتورة بيع سريع", ICommand = _salesView.Open_QuickSaleCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "SalesReturn", Title = "مرتجع بيع", ToolTip = "مرتجع مبيعات", ICommand = _salesView.Open_SalesReturnCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "SalesMan", Title = "إدارة المبيعات", ToolTip = "إدارة المبيعات", ICommand = _salesView.Open_SalesManagementCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "SalesReports", Title = "التقارير", ToolTip = "تقارير المبيعات", ICommand = _salesView.Open_SalesReportsCommand });
        }

        private void LoadAccountingActions()
        {
            AdministrationActions.Clear();
            if (_accountingView is null) return;

            AdministrationActions.Add(new AdministrationAction { Key = "ChartOfAccounts", Title = "دليل الحسابات", ToolTip = "دليل الحسابات", ICommand = _accountingView.Open_ChartOfAccountsCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "JournalEntry", Title = "قيد اليومية", ToolTip = "قيد اليومية", ICommand = _accountingView.Open_JournalEntryCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "PaymentVoucher", Title = "سند صرف / قبض", ToolTip = "سندات الصرف والقبض", ICommand = _accountingView.Open_PaymentVoucherCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "JournalPosting", Title = "ترحيل القيود", ToolTip = "ترحيل القيود المالية", ICommand = _accountingView.Open_JournalPostingCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "DocsPosting", Title = "ترحيل الفواتير", ToolTip = "ترحيل الفواتير والمستندات", ICommand = _accountingView.Open_DocumentsPostingCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "StockPosting", Title = "ترحيل المخزون", ToolTip = "ترحيل الحركات المخزنية", ICommand = _accountingView.Open_StockMovementsPostingCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "FinReports", Title = "التقارير المالية", ToolTip = "التقارير المالية والحسابات الختامية", ICommand = _accountingView.Open_FinancialReportsCommand });
        }

        private void LoadSettingsActions()
        {
            AdministrationActions.Clear();
            if (_settingsView is null) return;

            AdministrationActions.Add(new AdministrationAction { Key = "GeneralSettings", Title = "الإعدادات العامة", ICommand = _settingsView.Open_GeneralSettingsCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "Init", Title = "إدارة التهيئة", ICommand = _settingsView.Open_InitializationCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "AccSettings", Title = "إعدادات الحسابات", ICommand = _settingsView.Open_AccountingSettingsCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "WhSettings", Title = "إعدادات المستودعات", ICommand = _settingsView.Open_WarehouseSettingsCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "TradeSettings", Title = "المبيعات والمشتريات", ICommand = _settingsView.Open_SalesPurchasesSettingsCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "UsersPerm", Title = "المستخدمون والصلاحيات", ICommand = _settingsView.Open_UsersPermissionsCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "AuditLog", Title = "سجل العمليات", ICommand = _settingsView.Open_AuditLogCommand });
        }

        private void LoadDatabaseActions()
        {
            AdministrationActions.Clear();
            if (_databaseView is null) return;

            AdministrationActions.Add(new AdministrationAction { Key = "DbConn", Title = "الاتصال بالقاعدة", ToolTip = "إعدادات الاتصال بقاعدة البيانات", ICommand = _databaseView.Open_DatabaseConnectionCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "DbMaint", Title = "إعدادات وصيانة القاعدة", ToolTip = "إدارة ملفات وصيانة قاعدة البيانات", ICommand = _databaseView.Open_DatabaseMaintenanceCommand });
        }

        private void LoadBackupActions()
        {
            AdministrationActions.Clear();
            if (_backupView is null) return;

            AdministrationActions.Add(new AdministrationAction { Key = "BackupRestore", Title = "النسخ والاستعادة", ToolTip = "إنشاء واستعادة النسخ الاحتياطي", ICommand = _backupView.Open_BackupRestoreCommand });
            AdministrationActions.Add(new AdministrationAction { Key = "BackupSettings", Title = "إعدادات النسخ الاحتياطي", ToolTip = "ضبط إعدادات وجدولة النسخ الاحتياطي", ICommand = _backupView.Open_BackupSettingsCommand });
        }
    }
}