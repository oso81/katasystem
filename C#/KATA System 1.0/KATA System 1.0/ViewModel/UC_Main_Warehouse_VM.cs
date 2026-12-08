using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using KATASystem_1_0.ViewModel.Warehouse_VM;
using Microsoft.Extensions.DependencyInjection;
using System.Windows.Input;

namespace KATASystem_1_0.ViewModel
{
    public class UC_Main_Warehouse_VM : ObservableObject
    {
        // =====================================================================
        // أوامر شاشات قسم المستودعات
        // =====================================================================
        public ICommand Open_WarehousesCommand { get; }
        public ICommand Open_ItemCardCommand { get; }
        public ICommand Open_ItemsManagementCommand { get; }
        public ICommand Open_StockBalanceCommand { get; }
        public ICommand Open_InventoryCountCommand { get; }
        public ICommand Open_StockTransferCommand { get; }
        public ICommand Open_WarehousReports { get; }
        public ICommand BackToDashboardCommand { get; }

        // =====================================================================
        // الشاشة الفرعية الحالية داخل قسم المستودعات (null = عرض لوحة التحكم)
        // =====================================================================
        private object? _currentViewModelWh;
        public object? CurrentViewModel_wh
        {
            get => _currentViewModelWh;
            set
            {
                if (SetProperty(ref _currentViewModelWh, value))
                {
                    OnPropertyChanged(nameof(IsDashboardVisible));
                    OnPropertyChanged(nameof(IsSubViewVisible));
                }
            }
        }

        public bool IsDashboardVisible => CurrentViewModel_wh == null;
        public bool IsSubViewVisible => CurrentViewModel_wh != null;

        public UC_Main_Warehouse_VM()
        {
            Open_WarehousesCommand = new RelayCommand(Open_Warehouses);
            Open_ItemCardCommand = new RelayCommand(Open_ItemCard);
            Open_ItemsManagementCommand = new RelayCommand(Open_ItemsManagement);
            Open_StockBalanceCommand = new RelayCommand(Open_StockBalance);
            Open_InventoryCountCommand = new RelayCommand(Open_InventoryCount);
            Open_StockTransferCommand = new RelayCommand(Open_StockTransfer);
            Open_WarehousReports = new RelayCommand(Open_Warehous_Reports);
            BackToDashboardCommand = new RelayCommand(BackToDashboard);
        }

        // =====================================================================
        // دالة موحدة لفتح كل شاشة في تبويب مستقل وضبط العنوان وشريط الإجراءات
        // =====================================================================
        private void NavigateTo(object viewModel, string title, bool showActionToolbar)
        {
            WeakReferenceMessenger.Default.Send(new ChangeTitleMessag(title));
            WeakReferenceMessenger.Default.Send(new ToolbarMessage(showActionToolbar, viewModel));
        }

        public void BackToDashboard()
        {
            CurrentViewModel_wh = null;
            WeakReferenceMessenger.Default.Send(new ChangeTitleMessag("إدارة المخازن والمستودعات"));
            WeakReferenceMessenger.Default.Send(new ToolbarMessage(false, null));
        }

        // =====================================================================
        // دوال فتح شاشات المستودعات
        // =====================================================================
        public void Open_Warehouses()
        {
            NavigateTo(App.Services.GetRequiredService<UC_Warehous_VM>(), "إدارة المستودعات", showActionToolbar: true);
        }

        public void Open_ItemCard()
        {
            NavigateTo(App.Services.GetRequiredService<UC_Item_Card_VM>(), "بطاقة الصنف", showActionToolbar: true);
        }

        public void Open_ItemsManagement()
        {
            NavigateTo(App.Services.GetRequiredService<UC_Items_Management_VM>(), "إدارة الأصناف", showActionToolbar: true);
        }

        public void Open_StockBalance()
        {
            NavigateTo(App.Services.GetRequiredService<UC_Stock_Balance_VM>(), "أرصدة المخزون", showActionToolbar: true);
        }

        public void Open_InventoryCount()
        {
            NavigateTo(App.Services.GetRequiredService<UC_Inventory_Count_VM>(), "الجرد المخزني", showActionToolbar: true);
        }

        public void Open_StockTransfer()
        {
            NavigateTo(App.Services.GetRequiredService<UC_Stock_Transfer_VM>(), "التحويل المخزني", showActionToolbar: true);
        }

        public void Open_Warehous_Reports()
        {
            NavigateTo(App.Services.GetRequiredService<UC_Warehous_Reports_VM>(), "تقارير المخزن", showActionToolbar: false);
        }
    }
}