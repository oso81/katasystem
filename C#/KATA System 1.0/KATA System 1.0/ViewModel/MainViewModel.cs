﻿using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.ViewModel.Backup_VM;
using KATASystem_1_0.Views.Services;
using Microsoft.EntityFrameworkCore;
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

        // أوامر مسار التنقل (Breadcrumb) والشريط الفرعي وفتح نافذة جديدة يدوياً
        public ICommand ReturnToModuleRootCommand { get; }
        public ICommand CloseSubScreenCommand { get; }
        public ICommand CloseModuleCommand { get; }
        public ICommand ExecuteSubNavActionCommand { get; }
        public ICommand OpenNewWindowCommand { get; }
        public ICommand OpenSubNavInNewWindowCommand { get; }
        public ICommand OpenNotificationsCommand { get; }
        public ICommand TopbarSearchCommand { get; }
        public IAsyncRelayCommand LogoutOrExitCommand { get; }

        private string _topbarSearchText = string.Empty;
        public string TopbarSearchText
        {
            get => _topbarSearchText;
            set => SetProperty(ref _topbarSearchText, value);
        }

        private bool _hasNotifications;
        public bool HasNotifications
        {
            get => _hasNotifications;
            set => SetProperty(ref _hasNotifications, value);
        }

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

            // أمر فتح الشاشات الفرعية من الشريط العلوي (في نفس النافذة)
            ExecuteSubNavActionCommand = new RelayCommand<AdministrationAction>(ExecuteSubNavAction);
            // أوامر فتح نافذة / تبويب جديد فقط عند رغبة المستخدم الصريحة
            OpenNewWindowCommand = new RelayCommand(OpenFreshWindow);
            OpenSubNavInNewWindowCommand = new RelayCommand<AdministrationAction>(OpenSubNavInNewWindow);
            OpenNotificationsCommand = new AsyncRelayCommand(ShowNotificationsAsync);
            TopbarSearchCommand = new RelayCommand(ExecuteTopbarSearch);
            LogoutOrExitCommand = new AsyncRelayCommand(ExecuteLogoutOrExitAsync);
            _ = RefreshNotificationsIndicatorAsync();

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
                if (!AcceptsNavigation(m.Source)) return;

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
                if (!AcceptsNavigation(msg.Source)) return;

                if (msg.TargetViewModel != null && !CanOpenScreenVm(msg.TargetViewModel))
                {
                    DenyAccess(Title);
                    return;
                }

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
        // التنقل داخل نفس النافذة افتراضياً، مع فتح نافذة جديدة فقط بالزر المخصص
        // ==========================================================
        public void MarkAsActiveTarget() => _activeNavigationTarget = this;

        public static void ResetOpenWindows()
        {
            _openInstances.Clear();
            _activeNavigationTarget = null;
        }

        private static async Task ExecuteLogoutOrExitAsync()
        {
            var msg = App.Services?.GetService(typeof(IMessageService)) as IMessageService;
            var res = msg?.Show(new MessageModel
            {
                Title = "تسجيل الخروج / إغلاق النظام",
                Message = "اختر الإجراء المطلوب:\n• تسجيل الخروج: العودة إلى شاشة الدخول لتبديل المستخدم.\n• إغلاق النظام: إنهاء البرنامج بالكامل.",
                Type = MessageType.Question,
                Buttons = MessageBoxButtons.YesNoCancel,
                YesButtonText = "تسجيل الخروج",
                NoButtonText = "إغلاق النظام",
                CancelButtonText = "إلغاء"
            }) ?? DialogResult.Cancel;

            if (Application.Current is not App app) return;
            if (res == DialogResult.Yes)
                await app.LogoutAndReloginAsync();
            else if (res == DialogResult.No)
                await app.ExitApplicationAsync();
        }

        // رسالة من شاشة معروفة تُعالَج في النافذة التي تعرضها فعلاً. بدون مصدر نبقى على سلوك "النافذة النشطة".
        private bool AcceptsNavigation(object? source)
        {
            if (source != null)
            {
                if (!ReferenceEquals(CurrentViewModel, source)) return false;
                _activeNavigationTarget = this;
                return true;
            }
            return ReferenceEquals(_activeNavigationTarget, this);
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
            if (!CanOpenModule(moduleKey)) { DenyAccess(ModuleTitleOf(moduleKey)); return; }

            // التنقل دائماً في نفس النافذة بدون إنشاء نوافذ جديدة تلقائياً
            _activeNavigationTarget = this;
            _currentScreenKey = moduleKey;
            moduleInitializer(this);
        }

        private void ExecuteSubNavAction(AdministrationAction? action)
        {
            if (action == null) return;

            string screenKey = !string.IsNullOrWhiteSpace(action.Key) ? action.Key : action.Title;

            if (!CanOpenAction(action.Key)) { DenyAccess(action.Title); return; }

            // فتح الشاشة الفرعية في نفس النافذة دائماً
            _activeNavigationTarget = this;
            _currentScreenKey = screenKey;
            action.ICommand?.Execute(null);

            if (!string.IsNullOrWhiteSpace(action.Title))
            {
                Title = action.Title;
                CurrentSubScreenTitle = action.Title;
            }
        }

        /// <summary>فتح نافذة جديدة نظيفة (لوحة التحكم) فقط عندما يضغط المستخدم على زر «نافذة جديدة»</summary>
        private void OpenFreshWindow()
        {
            var key = $"NewWindow:{Guid.NewGuid():N}";
            OpenInNewMainWindow(key, vm => vm.EnterHomeInternal());
        }

        /// <summary>فتح شاشة فرعية محددة في نافذة جديدة من القائمة المنبثقة للتبويب</summary>
        private void OpenSubNavInNewWindow(AdministrationAction? action)
        {
            if (action == null) return;
            string screenKey = !string.IsNullOrWhiteSpace(action.Key) ? action.Key : action.Title;
            if (!CanOpenAction(action.Key)) { DenyAccess(action.Title); return; }

            var initializer = _currentModuleInitializer;
            if (initializer == null)
            {
                OpenFreshWindow();
                return;
            }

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

        /// <summary>
        /// يفتح بطاقة (إضافة/تعديل) داخل النافذة النشطة نفسها مع العودة تلقائياً للشاشة السابقة عند الإغلاق.
        /// </summary>
        public static void OpenCardWindow(string cardKey, string moduleKey, string title, Func<object> factory)
        {
            if (!CanOpenModule(moduleKey)) { DenyAccess(ModuleTitleOf(moduleKey)); return; }
            CleanupClosedInstances();

            object card = factory();
            if (!CanOpenScreenVm(card)) { DenyAccess(title); return; }

            var target = _activeNavigationTarget
                ?? (Application.Current?.MainWindow?.DataContext as MainViewModel);

            if (target != null)
            {
                var prevVm = target.CurrentViewModel;
                var prevToolbarVisible = target.IsActionToolbarVisible;
                var prevToolbarVm = target.ActiveToolbarVM;
                var prevTitle = target.Title;
                var prevSub = target.CurrentSubScreenTitle;
                var prevKey = target._currentScreenKey;

                target._activeNavigationTarget_Set();
                target._currentScreenKey = cardKey;
                target.CurrentViewModel = card;
                target.IsActionToolbarVisible = false;
                target.ActiveToolbarVM = null;
                target.Title = title;
                target.CurrentSubScreenTitle = title;

                if (card is ICardHost ch)
                {
                    ch.CloseRequested = () =>
                    {
                        target._activeNavigationTarget_Set();
                        target._currentScreenKey = prevKey;
                        target.CurrentViewModel = prevVm;
                        target.IsActionToolbarVisible = prevToolbarVisible;
                        target.ActiveToolbarVM = prevToolbarVm;
                        target.Title = prevTitle;
                        target.CurrentSubScreenTitle = prevSub;
                    };
                }
                return;
            }

            var host = new MainViewModel(isSecondary: true);
            host.OpenInNewMainWindow(cardKey, vm =>
            {
                switch (moduleKey)
                {
                    case "Suppliers": vm.EnterSuppInternal(); break;
                    case "Sales": vm.EnterSaleInternal(); break;
                    case "Warehouse": vm.EnterWHInternal(); break;
                    case "Accounting": vm.EnterAccountingInternal(); break;
                    default: break;
                }
                vm._activeNavigationTarget_Set();
                vm._currentScreenKey = cardKey;
                vm.CurrentViewModel = card;
                vm.IsActionToolbarVisible = false;
                vm.ActiveToolbarVM = null;
                vm.Title = title;
                vm.CurrentSubScreenTitle = title;
                if (card is ICardHost ch) ch.CloseRequested = () => vm.RequestClose?.Invoke();
            });
        }

        private void _activeNavigationTarget_Set() => _activeNavigationTarget = this;


        private void OpenInNewMainWindow(string screenKey, Action<MainViewModel> configureNewVM)
        {
            var nextVM = new MainViewModel(isSecondary: true)
            {
                _currentScreenKey = screenKey
            };

            _activeNavigationTarget = nextVM;
            configureNewVM(nextVM);

            var nextWindow = new MainWindow(nextVM);
            _activeNavigationTarget = nextVM;

            nextVM.RequestClose = () => nextWindow.Close();

            _openInstances.Add((nextVM, nextWindow));
            nextWindow.Closed += (_, _) => _openInstances.RemoveAll(x => ReferenceEquals(x.Window, nextWindow));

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

        private void EnterSuppInternal() => EnterSuppCore(autoOpenDefault: true);
        private void EnterSuppCore(bool autoOpenDefault)
        {
            _supplierView = new SupplierViewModel();
            EnterModule("Suppliers", "إدارة المشتريات", _supplierView, LoadPurchaseActions, EnterSuppInternal, vm => vm.EnterSuppCore(false));
            if (autoOpenDefault) OpenDefaultAction("PurchaseInvoices");
        }

        private void EnterSaleInternal() => EnterSaleCore(autoOpenDefault: true);
        private void EnterSaleCore(bool autoOpenDefault)
        {
            _salesView = new UC_Main_Sales_VM();
            EnterModule("Sales", "إدارة المبيعات", _salesView, LoadSalesActions, EnterSaleInternal, vm => vm.EnterSaleCore(false));
            if (autoOpenDefault) OpenDefaultAction("SalesInvoice");
        }

        private void EnterWHInternal() => EnterWHCore(autoOpenDefault: true);
        private void EnterWHCore(bool autoOpenDefault)
        {
            main_Warehouse_VM = new UC_Main_Warehouse_VM();
            EnterModule("Warehouse", "المستودعات", main_Warehouse_VM, LoadWarehouseActions, EnterWHInternal, vm => vm.EnterWHCore(false));
            if (autoOpenDefault) OpenDefaultAction("StockBalance");
        }

        private void EnterAccountingInternal() => EnterAccountingCore(autoOpenDefault: true);
        private void EnterAccountingCore(bool autoOpenDefault)
        {
            _accountingView = new UC_Main_Accounting_VM();
            EnterModule("Accounting", "إدارة الحسابات", _accountingView, LoadAccountingActions, EnterAccountingInternal, vm => vm.EnterAccountingCore(false));
            if (autoOpenDefault) OpenDefaultAction("ChartOfAccounts");
        }

        private void OpenDefaultAction(string preferredKey)
        {
            var act = AdministrationActions.FirstOrDefault(a => string.Equals(a.Key, preferredKey, StringComparison.OrdinalIgnoreCase))
                      ?? AdministrationActions.FirstOrDefault();
            if (act != null) ExecuteSubNavAction(act);
        }

        /// <summary>الانتقال المباشر من لوحة التحكم أو البحث السريع إلى قسم وشاشة فرعية محددة داخل نفس النافذة</summary>
        public void NavigateToScreen(string moduleKey, string actionKey)
        {
            if (!CanOpenModule(moduleKey)) { DenyAccess(ModuleTitleOf(moduleKey)); return; }
            switch (moduleKey)
            {
                case "Suppliers": EnterSuppCore(false); break;
                case "Sales": EnterSaleCore(false); break;
                case "Warehouse": EnterWHCore(false); break;
                case "Accounting": EnterAccountingCore(false); break;
                case "Settings": EnterSettingsInternal(); break;
                case "Database": EnterDatabaseInternal(); break;
                case "Backup": EnterBackupInternal(); break;
                default: EnterHomeInternal(); return;
            }
            var target = AdministrationActions.FirstOrDefault(a => string.Equals(a.Key, actionKey, StringComparison.OrdinalIgnoreCase))
                         ?? AdministrationActions.FirstOrDefault();
            if (target != null) ExecuteSubNavAction(target);
        }

        private static readonly (string Module, string Action, string Label, string Keywords)[] QuickSearchCatalog =
        {
            ("Sales", "SalesInvoice", "فاتورة مبيعات", "مبيعات فاتورة بيع عميل"),
            ("Sales", "QuickSale", "البيع السريع (POS)", "بيع سريع كاشير باركود pos"),
            ("Sales", "SalesReturn", "مرتجع مبيعات", "مرتجع بيع مبيعات"),
            ("Sales", "SalesMan", "إدارة المبيعات", "ادارة المبيعات فواتير"),
            ("Sales", "CustomersMan", "إدارة العملاء", "عملاء الزبائن"),
            ("Sales", "AddCustomer", "إضافة عميل", "اضافة عميل جديد"),
            ("Sales", "SalesReports", "تقارير المبيعات", "تقرير مبيعات"),
            ("Suppliers", "PurchaseInvoices", "فاتورة شراء", "مشتريات شراء فاتورة مورد"),
            ("Suppliers", "PurchaseReturn", "مرتجع شراء", "مرتجع مشتريات شراء"),
            ("Suppliers", "PurchasesIcon", "إدارة المشتريات", "ادارة المشتريات"),
            ("Suppliers", "SuppliersIcon", "إدارة الموردين", "موردين مورد"),
            ("Suppliers", "AddSupplier", "إضافة مورد", "اضافة مورد جديد"),
            ("Suppliers", "Reports", "تقارير المشتريات", "تقرير مشتريات"),
            ("Warehouse", "StockBalance", "أرصدة المخزون", "رصيد ارصدة مخزون مخازن"),
            ("Warehouse", "ItemCard", "بطاقة الصنف", "صنف اصناف باركود منتج"),
            ("Warehouse", "ItemsManagement", "إدارة الأصناف", "ادارة الاصناف قائمة"),
            ("Warehouse", "Warehouses", "إدارة المستودعات", "مستودع مستودعات مخزن"),
            ("Warehouse", "StockTransfer", "التحويل المخزني", "تحويل مخزني نقل"),
            ("Warehouse", "InventoryCount", "الجرد المخزني", "جرد تسوية"),
            ("Warehouse", "WarehousReports", "تقارير المخزن", "تقرير مخزون صلاحية تقييم"),
            ("Accounting", "ChartOfAccounts", "دليل الحسابات", "دليل شجرة حسابات"),
            ("Accounting", "JournalEntry", "قيد اليومية", "قيد يومية قيود"),
            ("Accounting", "PaymentVoucher", "سند قبض / صرف", "سند قبض صرف نقدية"),
            ("Accounting", "JournalPosting", "ترحيل القيود", "ترحيل قيود"),
            ("Accounting", "DocsPosting", "ترحيل الفواتير", "ترحيل فواتير مستندات"),
            ("Accounting", "StockPosting", "ترحيل المخزون", "ترحيل مخزون حركات"),
            ("Accounting", "FinReports", "التقارير المالية", "ميزان المراجعة قائمة الدخل الميزانية مالية"),
            ("Settings", "GeneralSettings", "الإعدادات العامة", "اعدادات شركة شعار"),
            ("Settings", "Init", "إدارة التهيئة", "تهيئة وحدات تصنيفات عملات"),
            ("Settings", "AccSettings", "إعدادات الحسابات", "فترات مالية اقفال"),
            ("Settings", "WhSettings", "إعدادات المستودعات", "اعدادات مستودع باركود"),
            ("Settings", "TradeSettings", "إعدادات المبيعات والمشتريات", "ضريبة خصم اعدادات"),
            ("Settings", "UsersPerm", "المستخدمون والصلاحيات", "مستخدمين صلاحيات ادوار كلمة مرور"),
            ("Settings", "AuditLog", "سجل العمليات", "سجل رقابة تدقيق"),
            ("Database", "DbConn", "الاتصال بقاعدة البيانات", "قاعدة بيانات اتصال سيرفر"),
            ("Database", "DbMaint", "صيانة قاعدة البيانات", "صيانة فهارس فحص سلامة"),
            ("Backup", "BackupRestore", "النسخ الاحتياطي والاستعادة", "نسخ احتياطي استعادة bak"),
            ("Backup", "BackupSettings", "إعدادات النسخ الاحتياطي", "اعدادات نسخ مسار")
        };

        private void ExecuteTopbarSearch()
        {
            var q = (TopbarSearchText ?? string.Empty).Trim();
            if (q.Length == 0) return;

            var hit = QuickSearchCatalog.FirstOrDefault(x =>
                x.Label.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                x.Keywords.Contains(q, StringComparison.OrdinalIgnoreCase));

            if (string.IsNullOrEmpty(hit.Module))
            {
                if (App.Services?.GetService(typeof(IMessageService)) is IMessageService msg)
                    msg.Show($"لم يتم العثور على شاشة تطابق «{q}».\nجرّب كلمات مثل: مبيعات، شراء، ميزان، سند، قيد، مخزون، مورد، نسخ.", "البحث السريع", MessageType.Information);
                return;
            }

            TopbarSearchText = string.Empty;
            NavigateToScreen(hit.Module, hit.Action);
        }

        private async Task RefreshNotificationsIndicatorAsync()
        {
            try
            {
                if (App.Services?.GetService(typeof(IDbContextFactory<DBContext>)) is not IDbContextFactory<DBContext> factory) return;
                await using var db = await factory.CreateDbContextAsync();
                int drafts = await db.SalesInvoices.AsNoTracking().CountAsync(x => x.Status == DocumentStatus.Draft)
                           + await db.PurchaseInvoices.AsNoTracking().CountAsync(x => x.Status == DocumentStatus.Draft)
                           + await db.JournalEntries.AsNoTracking().CountAsync(x => !x.IsPosted);
                var items = await db.Items.AsNoTracking().Where(i => i.IsActive && i.MinQuantity > 0).Select(i => new { i.Id, i.MinQuantity }).ToListAsync();
                var bals = await db.StockBalances.AsNoTracking().GroupBy(b => b.ItemId).Select(g => new { g.Key, Qty = g.Sum(x => x.Quantity) }).ToDictionaryAsync(x => x.Key, x => x.Qty);
                int low = items.Count(i => (bals.TryGetValue(i.Id, out var q) ? q : 0m) < i.MinQuantity);
                HasNotifications = drafts > 0 || low > 0;
            }
            catch { }
        }

        private async Task ShowNotificationsAsync()
        {
            var msg = App.Services?.GetService(typeof(IMessageService)) as IMessageService;
            if (msg == null) return;
            try
            {
                if (App.Services?.GetService(typeof(IDbContextFactory<DBContext>)) is not IDbContextFactory<DBContext> factory) return;
                await using var db = await factory.CreateDbContextAsync();

                var alerts = new List<string>();
                var activeItems = await db.Items.AsNoTracking().Where(i => i.IsActive).Select(i => new { i.Id, i.Name, i.MinQuantity, i.TracksExpiry, i.ExpiryDate }).ToListAsync();
                var bals = await db.StockBalances.AsNoTracking().GroupBy(b => b.ItemId).Select(g => new { g.Key, Qty = g.Sum(x => x.Quantity) }).ToDictionaryAsync(x => x.Key, x => x.Qty);

                var lowItems = activeItems.Where(i => i.MinQuantity > 0 && (bals.TryGetValue(i.Id, out var q) ? q : 0m) < i.MinQuantity).ToList();
                if (lowItems.Count > 0)
                {
                    var sample = string.Join("، ", lowItems.Take(4).Select(i => i.Name));
                    alerts.Add($"• تنبيه المخزون: {lowItems.Count} صنف تحت الحد الأدنى ({sample}{(lowItems.Count > 4 ? "..." : "")}).");
                }

                var expiring = activeItems.Where(i => i.TracksExpiry && i.ExpiryDate.HasValue && i.ExpiryDate.Value <= DateTime.Today.AddDays(30)).ToList();
                if (expiring.Count > 0)
                    alerts.Add($"• تنبيه الصلاحية: {expiring.Count} صنف منتهٍ أو قريب الانتهاء خلال 30 يوماً.");

                int draftSales = await db.SalesInvoices.AsNoTracking().CountAsync(x => x.Status == DocumentStatus.Draft);
                int draftPurch = await db.PurchaseInvoices.AsNoTracking().CountAsync(x => x.Status == DocumentStatus.Draft);
                int draftJournals = await db.JournalEntries.AsNoTracking().CountAsync(x => !x.IsPosted);
                if (draftSales + draftPurch > 0)
                    alerts.Add($"• فواتير مسودة غير مرحلة: {draftSales} مبيعات و{draftPurch} مشتريات.");
                if (draftJournals > 0)
                    alerts.Add($"• قيود يومية غير مرحلة: {draftJournals} قيد.");

                HasNotifications = alerts.Count > 0;
                var body = alerts.Count == 0
                    ? "لا توجد تنبيهات حالياً — جميع الأرصدة والمستندات في حالة سليمة."
                    : string.Join("\n\n", alerts);
                msg.Show(body, "إشعارات وتنبيهات النظام", alerts.Count == 0 ? MessageType.Success : MessageType.Warning);
            }
            catch (Exception ex)
            {
                msg.Show("تعذر تحميل الإشعارات.", "الإشعارات", MessageType.Error, details: ex.GetBaseException().Message);
            }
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
        // =====================================================================
        // التحقق من الصلاحيات: القائمة الجانبية + فتح الوحدة + فتح الشاشة + رسالة فتح الشاشة (نقطة مركزية)
        // =====================================================================
        private static Core.Services.IPermissionService? Perm =>
            App.Services?.GetService(typeof(Core.Services.IPermissionService)) as Core.Services.IPermissionService;

        private static readonly Dictionary<string, string> _moduleMap = new()
        {
            ["Suppliers"] = "Purchases", ["Warehouse"] = "Warehouse", ["Sales"] = "Sales", ["Accounting"] = "Accounting",
            ["Settings"] = "Settings", ["Database"] = "Database", ["Backup"] = "Backup"
        };

        private static readonly Dictionary<string, string[]> _actionMap = new()
        {
            ["AddSupplier"] = new[] { "Purchases.AddSupplier" }, ["SuppliersIcon"] = new[] { "Purchases.SuppliersManagement" },
            ["PurchaseInvoices"] = new[] { "Purchases.PurchaseInvoice" }, ["PurchaseReturn"] = new[] { "Purchases.PurchaseReturn" },
            ["PurchasesIcon"] = new[] { "Purchases.Management" }, ["Reports"] = new[] { "Purchases.Reports" },
            ["Warehouses"] = new[] { "Warehouse.Warehouses" }, ["ItemCard"] = new[] { "Warehouse.ItemCard" },
            ["StockBalance"] = new[] { "Warehouse.StockBalance" }, ["InventoryCount"] = new[] { "Warehouse.InventoryCount" },
            ["StockTransfer"] = new[] { "Warehouse.StockTransfer" }, ["ItemsManagement"] = new[] { "Warehouse.ItemsManagement" },
            ["WarehousReports"] = new[] { "Warehouse.Reports" },
            ["AddCustomer"] = new[] { "Sales.AddCustomer" }, ["CustomersMan"] = new[] { "Sales.CustomersManagement" },
            ["SalesInvoice"] = new[] { "Sales.SalesInvoice" }, ["QuickSale"] = new[] { "Sales.QuickSale" },
            ["SalesReturn"] = new[] { "Sales.SalesReturn" }, ["SalesMan"] = new[] { "Sales.Management" }, ["SalesReports"] = new[] { "Sales.Reports" },
            ["ChartOfAccounts"] = new[] { "Accounting.ChartOfAccounts" }, ["JournalEntry"] = new[] { "Accounting.JournalEntry" },
            ["PaymentVoucher"] = new[] { "Accounting.PaymentVoucher" }, ["JournalPosting"] = new[] { "Accounting.JournalPosting" },
            ["DocsPosting"] = new[] { "Accounting.DocumentsPosting" }, ["StockPosting"] = new[] { "Accounting.StockPosting" },
            ["FinReports"] = new[] { "Accounting.FinancialReports" },
            ["GeneralSettings"] = new[] { "Settings.General" }, ["Init"] = new[] { "Settings.Initialization" },
            ["AccSettings"] = new[] { "Settings.Accounting" }, ["WhSettings"] = new[] { "Settings.Warehouse" },
            ["TradeSettings"] = new[] { "Settings.SalesPurchases" }, ["UsersPerm"] = new[] { "Settings.UsersPermissions" },
            ["AuditLog"] = new[] { "Settings.AuditLog" },
            ["DbConn"] = new[] { "Database.Connection" }, ["DbMaint"] = new[] { "Database.Maintenance" },
            ["BackupRestore"] = new[] { "Backup.BackupRestore" }, ["BackupSettings"] = new[] { "Backup.Settings" }
        };

        // نوع الشاشة المفتوحة -> مفاتيح الصلاحية المقبولة (أي واحد منها يكفي)
        private static readonly Dictionary<string, string[]> _vmMap = new()
        {
            ["UC_ADD_Supplier_VM"] = new[] { "Purchases.AddSupplier", "Purchases.SuppliersManagement" },
            ["UC_supp_man_VM"] = new[] { "Purchases.SuppliersManagement" },
            ["UC_Purchase_Invoice_VM"] = new[] { "Purchases.PurchaseInvoice", "Purchases.Management" },
            ["UC_Rerurns_VM"] = new[] { "Purchases.PurchaseReturn", "Purchases.Management" },
            ["UC_Procurement_Management_VM"] = new[] { "Purchases.Management" },
            ["UC_Procurement_Reports_VM"] = new[] { "Purchases.Reports" },
            ["UC_Warehous_VM"] = new[] { "Warehouse.Warehouses" }, ["UC_Item_Card_VM"] = new[] { "Warehouse.ItemCard", "Warehouse.ItemsManagement" },
            ["UC_Items_Management_VM"] = new[] { "Warehouse.ItemsManagement" }, ["UC_Stock_Balance_VM"] = new[] { "Warehouse.StockBalance" },
            ["UC_Inventory_Count_VM"] = new[] { "Warehouse.InventoryCount" }, ["UC_Stock_Transfer_VM"] = new[] { "Warehouse.StockTransfer" },
            ["UC_Warehous_Reports_VM"] = new[] { "Warehouse.Reports" },
            ["UC_Add_Customer_VM"] = new[] { "Sales.AddCustomer", "Sales.CustomersManagement" },
            ["UC_Customers_Management_VM"] = new[] { "Sales.CustomersManagement" },
            ["UC_Sales_Invoice_VM"] = new[] { "Sales.SalesInvoice", "Sales.Management" }, ["UC_Quick_Sale_VM"] = new[] { "Sales.QuickSale" },
            ["UC_Sales_Return_VM"] = new[] { "Sales.SalesReturn", "Sales.Management" }, ["UC_Sales_Management_VM"] = new[] { "Sales.Management" },
            ["UC_Sales_Reports_VM"] = new[] { "Sales.Reports" },
            ["UC_Chart_Of_Accounts_VM"] = new[] { "Accounting.ChartOfAccounts" }, ["UC_Journal_Entry_VM"] = new[] { "Accounting.JournalEntry" },
            ["UC_Payment_Voucher_VM"] = new[] { "Accounting.PaymentVoucher" }, ["UC_Journal_Posting_VM"] = new[] { "Accounting.JournalPosting" },
            ["UC_Documents_Posting_VM"] = new[] { "Accounting.DocumentsPosting" }, ["UC_Stock_Movements_Posting_VM"] = new[] { "Accounting.StockPosting" },
            ["UC_Financial_Reports_VM"] = new[] { "Accounting.FinancialReports" },
            ["UC_General_Settings_VM"] = new[] { "Settings.General" }, ["UC_Initialization_Management_VM"] = new[] { "Settings.Initialization" },
            ["UC_Accounting_Settings_VM"] = new[] { "Settings.Accounting" }, ["UC_Warehouse_Settings_VM"] = new[] { "Settings.Warehouse" },
            ["UC_Sales_Purchases_Settings_VM"] = new[] { "Settings.SalesPurchases" }, ["UC_Users_Permissions_VM"] = new[] { "Settings.UsersPermissions" },
            ["UC_Audit_Log_VM"] = new[] { "Settings.AuditLog" },
            ["UC_Database_Settings_VM"] = new[] { "Database.Connection" }, ["UC_Database_Maintenance_VM"] = new[] { "Database.Maintenance" },
            ["UC_Backup_Restore_VM"] = new[] { "Backup.BackupRestore" }, ["UC_Backup_Settings_VM"] = new[] { "Backup.Settings" }
        };

        private static bool CanView(params string[] keys)
        {
            var p = Perm;
            if (p == null) return false;
            return keys.Any(k => p.Can(k, Core.Services.PermissionAction.View));
        }

        private static bool CanViewModulePrefix(string prefix)
        {
            var p = Perm;
            if (p == null) return false;
            return Core.Models.ScreenKeys.All.Any(k => k.StartsWith(prefix + ".", StringComparison.Ordinal) && p.Can(k, Core.Services.PermissionAction.View));
        }

        public static bool CanOpenModule(string moduleKey)
        {
            if (moduleKey == "Home") return true;
            return _moduleMap.TryGetValue(moduleKey, out var prefix) && CanViewModulePrefix(prefix);
        }

        public static bool CanOpenAction(string? actionKey)
        {
            if (string.IsNullOrWhiteSpace(actionKey)) return true;
            return _actionMap.TryGetValue(actionKey, out var keys) && CanView(keys);
        }

        public static bool CanOpenScreenVm(object vm)
        {
            // شاشة غير معرّفة في الجدول تُمنع (الأصل المنع)، عدا الرئيسية
            if (vm is HomeViewModel) return true;
            return _vmMap.TryGetValue(vm.GetType().Name, out var keys) && CanView(keys);
        }

        public bool CanSeePurchases => CanOpenModule("Suppliers");
        public bool CanSeeWarehouse => CanOpenModule("Warehouse");
        public bool CanSeeSales => CanOpenModule("Sales");
        public bool CanSeeAccounting => CanOpenModule("Accounting");
        public bool CanSeeSettings => CanOpenModule("Settings");
        public bool CanSeeDatabase => CanOpenModule("Database");
        public bool CanSeeBackup => CanOpenModule("Backup");

        private static Core.Services.ICurrentUser? CurUser =>
            App.Services?.GetService(typeof(Core.Services.ICurrentUser)) as Core.Services.ICurrentUser;

        public string CurrentUserName => string.IsNullOrWhiteSpace(CurUser?.UserName) ? "المستخدم" : CurUser!.UserName!;
        public string CurrentUserInitial => CurrentUserName.Trim().Length > 0 ? CurrentUserName.Trim()[0].ToString().ToUpperInvariant() : "U";
        public string CurrentUserRoleLabel => CurUser?.Id != null ? "مستخدم متصل" : "جلسة محلية";

        /// <summary>يُستدعى بعد تغيير صلاحيات المستخدم الحالي لتحديث ظهور القوائم</summary>
        public void RefreshPermissionVisibility()
        {
            foreach (var n in new[] { nameof(CanSeePurchases), nameof(CanSeeWarehouse), nameof(CanSeeSales), nameof(CanSeeAccounting),
                                      nameof(CanSeeSettings), nameof(CanSeeDatabase), nameof(CanSeeBackup) })
                OnPropertyChanged(n);
        }

        private static string ModuleTitleOf(string moduleKey) => moduleKey switch
        {
            "Suppliers" => "المشتريات", "Warehouse" => "المستودعات", "Sales" => "المبيعات", "Accounting" => "الحسابات",
            "Settings" => "الإعدادات", "Database" => "قاعدة البيانات", "Backup" => "النسخ الاحتياطي", _ => moduleKey
        };

        private static void DenyAccess(string? area)
        {
            var msg = App.Services?.GetService(typeof(IMessageService)) as IMessageService;
            msg?.Show($"ليست لديك صلاحية للدخول إلى: {area}.", "صلاحيات", MessageType.Warning);
        }

        // يضيف الإجراء للقائمة الفرعية فقط إن كان المستخدم يملك صلاحية عرض شاشته
        private void AddAction(AdministrationAction a)
        {
            if (CanOpenAction(a.Key)) AdministrationActions.Add(a);
        }

        private void LoadPurchaseActions()
        {
            AdministrationActions.Clear();
            if (_supplierView is null) return;

            AddAction(new AdministrationAction { Key = "AddSupplier", Title = "إضافة مورد", ToolTip = "إضافة مورد", ICommand = _supplierView.Open_ADDSuppliersCommand });
            AddAction(new AdministrationAction { Key = "SuppliersIcon", Title = "إدارة الموردين", ToolTip = "إدارة الموردين", ICommand = _supplierView.Open_Supplier_Management_liersCommand });
            AddAction(new AdministrationAction { Key = "PurchaseInvoices", Title = "فاتورة شراء", ToolTip = "إضافة فاتورة شراء", ICommand = _supplierView.Open_Purchase_InvoiceCommand });
            AddAction(new AdministrationAction { Key = "PurchaseReturn", Title = "مرتجع شراء", ToolTip = "إضافة مرتجع شراء", ICommand = _supplierView.Open_RerchasCommansd });
            AddAction(new AdministrationAction { Key = "PurchasesIcon", Title = "إدارة المشتريات", ToolTip = "إدارة المشتريات", ICommand = _supplierView.Open_Procurement_ManagementCommand });
            AddAction(new AdministrationAction { Key = "Reports", Title = "التقارير", ToolTip = "تقارير المشتريات", ICommand = _supplierView.Open_Procurement_ReportsCommand });
        }

        private void LoadWarehouseActions()
        {
            AdministrationActions.Clear();
            if (main_Warehouse_VM is null) return;

            AddAction(new AdministrationAction { Key = "Warehouses", Title = "إدارة المستودعات", ToolTip = "إدارة المستودعات", ICommand = main_Warehouse_VM.Open_WarehousesCommand });
            AddAction(new AdministrationAction { Key = "ItemCard", Title = "بطاقة الصنف", ToolTip = "بطاقة الصنف", ICommand = main_Warehouse_VM.Open_ItemCardCommand });
            AddAction(new AdministrationAction { Key = "StockBalance", Title = "أرصدة المخزون", ToolTip = "أرصدة المخزون", ICommand = main_Warehouse_VM.Open_StockBalanceCommand });
            AddAction(new AdministrationAction { Key = "InventoryCount", Title = "الجرد المخزني", ToolTip = "الجرد المخزني", ICommand = main_Warehouse_VM.Open_InventoryCountCommand });
            AddAction(new AdministrationAction { Key = "StockTransfer", Title = "التحويل المخزني", ToolTip = "التحويل المخزني", ICommand = main_Warehouse_VM.Open_StockTransferCommand });
            AddAction(new AdministrationAction { Key = "ItemsManagement", Title = "إدارة الأصناف", ToolTip = "إدارة الأصناف", ICommand = main_Warehouse_VM.Open_ItemsManagementCommand });
            AddAction(new AdministrationAction { Key = "WarehousReports", Title = "التقارير", ToolTip = "تقارير المخزن", ICommand = main_Warehouse_VM.Open_WarehousReports });
        }

        private void LoadSalesActions()
        {
            AdministrationActions.Clear();
            if (_salesView is null) return;

            AddAction(new AdministrationAction { Key = "AddCustomer", Title = "إضافة عميل", ToolTip = "إضافة عميل", ICommand = _salesView.Open_AddCustomerCommand });
            AddAction(new AdministrationAction { Key = "CustomersMan", Title = "إدارة العملاء", ToolTip = "إدارة العملاء", ICommand = _salesView.Open_CustomersManagementCommand });
            AddAction(new AdministrationAction { Key = "SalesInvoice", Title = "فاتورة بيع", ToolTip = "فاتورة مبيعات", ICommand = _salesView.Open_SalesInvoiceCommand });
            AddAction(new AdministrationAction { Key = "QuickSale", Title = "بيع سريع", ToolTip = "فاتورة بيع سريع", ICommand = _salesView.Open_QuickSaleCommand });
            AddAction(new AdministrationAction { Key = "SalesReturn", Title = "مرتجع بيع", ToolTip = "مرتجع مبيعات", ICommand = _salesView.Open_SalesReturnCommand });
            AddAction(new AdministrationAction { Key = "SalesMan", Title = "إدارة المبيعات", ToolTip = "إدارة المبيعات", ICommand = _salesView.Open_SalesManagementCommand });
            AddAction(new AdministrationAction { Key = "SalesReports", Title = "التقارير", ToolTip = "تقارير المبيعات", ICommand = _salesView.Open_SalesReportsCommand });
        }

        private void LoadAccountingActions()
        {
            AdministrationActions.Clear();
            if (_accountingView is null) return;

            AddAction(new AdministrationAction { Key = "ChartOfAccounts", Title = "دليل الحسابات", ToolTip = "دليل الحسابات", ICommand = _accountingView.Open_ChartOfAccountsCommand });
            AddAction(new AdministrationAction { Key = "JournalEntry", Title = "قيد اليومية", ToolTip = "قيد اليومية", ICommand = _accountingView.Open_JournalEntryCommand });
            AddAction(new AdministrationAction { Key = "PaymentVoucher", Title = "سند صرف / قبض", ToolTip = "سندات الصرف والقبض", ICommand = _accountingView.Open_PaymentVoucherCommand });
            AddAction(new AdministrationAction { Key = "JournalPosting", Title = "ترحيل القيود", ToolTip = "ترحيل القيود المالية", ICommand = _accountingView.Open_JournalPostingCommand });
            AddAction(new AdministrationAction { Key = "DocsPosting", Title = "ترحيل الفواتير", ToolTip = "ترحيل الفواتير والمستندات", ICommand = _accountingView.Open_DocumentsPostingCommand });
            AddAction(new AdministrationAction { Key = "StockPosting", Title = "ترحيل المخزون", ToolTip = "ترحيل الحركات المخزنية", ICommand = _accountingView.Open_StockMovementsPostingCommand });
            AddAction(new AdministrationAction { Key = "FinReports", Title = "التقارير المالية", ToolTip = "التقارير المالية والحسابات الختامية", ICommand = _accountingView.Open_FinancialReportsCommand });
        }

        private void LoadSettingsActions()
        {
            AdministrationActions.Clear();
            if (_settingsView is null) return;

            AddAction(new AdministrationAction { Key = "GeneralSettings", Title = "الإعدادات العامة", ICommand = _settingsView.Open_GeneralSettingsCommand });
            AddAction(new AdministrationAction { Key = "Init", Title = "إدارة التهيئة", ICommand = _settingsView.Open_InitializationCommand });
            AddAction(new AdministrationAction { Key = "AccSettings", Title = "إعدادات الحسابات", ICommand = _settingsView.Open_AccountingSettingsCommand });
            AddAction(new AdministrationAction { Key = "WhSettings", Title = "إعدادات المستودعات", ICommand = _settingsView.Open_WarehouseSettingsCommand });
            AddAction(new AdministrationAction { Key = "TradeSettings", Title = "المبيعات والمشتريات", ICommand = _settingsView.Open_SalesPurchasesSettingsCommand });
            AddAction(new AdministrationAction { Key = "UsersPerm", Title = "المستخدمون والصلاحيات", ICommand = _settingsView.Open_UsersPermissionsCommand });
            AddAction(new AdministrationAction { Key = "AuditLog", Title = "سجل العمليات", ICommand = _settingsView.Open_AuditLogCommand });
        }

        private void LoadDatabaseActions()
        {
            AdministrationActions.Clear();
            if (_databaseView is null) return;

            AddAction(new AdministrationAction { Key = "DbConn", Title = "الاتصال بالقاعدة", ToolTip = "إعدادات الاتصال بقاعدة البيانات", ICommand = _databaseView.Open_DatabaseConnectionCommand });
            AddAction(new AdministrationAction { Key = "DbMaint", Title = "إعدادات وصيانة القاعدة", ToolTip = "إدارة ملفات وصيانة قاعدة البيانات", ICommand = _databaseView.Open_DatabaseMaintenanceCommand });
        }

        private void LoadBackupActions()
        {
            AdministrationActions.Clear();
            if (_backupView is null) return;

            AddAction(new AdministrationAction { Key = "BackupRestore", Title = "النسخ والاستعادة", ToolTip = "إنشاء واستعادة النسخ الاحتياطي", ICommand = _backupView.Open_BackupRestoreCommand });
            AddAction(new AdministrationAction { Key = "BackupSettings", Title = "إعدادات النسخ الاحتياطي", ToolTip = "ضبط إعدادات وجدولة النسخ الاحتياطي", ICommand = _backupView.Open_BackupSettingsCommand });
        }
    }
}