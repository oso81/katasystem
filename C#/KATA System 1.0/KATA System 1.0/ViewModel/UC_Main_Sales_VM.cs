using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using KATASystem_1_0.ViewModel.Sales_VM;
using Microsoft.Extensions.DependencyInjection;
using System.Windows.Input;

namespace KATASystem_1_0.ViewModel
{
    public class UC_Main_Sales_VM : ObservableObject
    {
        // =====================================================================
        // أوامر شاشات قسم المبيعات
        // =====================================================================
        public ICommand Open_AddCustomerCommand { get; }
        public ICommand Open_CustomersManagementCommand { get; }
        public ICommand Open_SalesInvoiceCommand { get; }
        public ICommand Open_QuickSaleCommand { get; }
        public ICommand Open_SalesReturnCommand { get; }
        public ICommand Open_SalesManagementCommand { get; }
        public ICommand Open_SalesReportsCommand { get; }

        // =====================================================================
        // الشاشة الفرعية الحالية داخل قسم المبيعات
        // =====================================================================
        private object? _currentViewModelSales;
        public object? CurrentViewModel_sales
        {
            get => _currentViewModelSales;
            set => SetProperty(ref _currentViewModelSales, value);
        }

        public UC_Main_Sales_VM()
        {
            Open_AddCustomerCommand = new RelayCommand(Open_AddCustomer);
            Open_CustomersManagementCommand = new RelayCommand(Open_CustomersManagement);
            Open_SalesInvoiceCommand = new RelayCommand(Open_SalesInvoice);
            Open_QuickSaleCommand = new RelayCommand(Open_QuickSale);
            Open_SalesReturnCommand = new RelayCommand(Open_SalesReturn);
            Open_SalesManagementCommand = new RelayCommand(Open_SalesManagement);
            Open_SalesReportsCommand = new RelayCommand(Open_SalesReports);
        }

        // =====================================================================
        // دالة موحدة لفتح كل شاشة في تبويب مستقل وضبط العنوان وشريط الإجراءات
        // =====================================================================
        private void NavigateTo(object viewModel, string title, bool showActionToolbar)
        {
            WeakReferenceMessenger.Default.Send(new ChangeTitleMessag(title));
            WeakReferenceMessenger.Default.Send(new ToolbarMessage(showActionToolbar, viewModel));
        }

        // =====================================================================
        // دوال فتح شاشات المبيعات
        // =====================================================================
        public void Open_AddCustomer()
        {
            NavigateTo(App.Services.GetRequiredService<UC_Add_Customer_VM>(), "إضافة عميل", showActionToolbar: false);
        }

        public void Open_CustomersManagement()
        {
            NavigateTo(App.Services.GetRequiredService<UC_Customers_Management_VM>(), "إدارة العملاء", showActionToolbar: true);
        }

        public void Open_SalesInvoice()
        {
            NavigateTo(App.Services.GetRequiredService<UC_Sales_Invoice_VM>(), "فاتورة مبيعات", showActionToolbar: true);
        }

        public void Open_QuickSale()
        {
            NavigateTo(App.Services.GetRequiredService<UC_Quick_Sale_VM>(), "بيع سريع", showActionToolbar: true);
        }

        public void Open_SalesReturn()
        {
            NavigateTo(App.Services.GetRequiredService<UC_Sales_Return_VM>(), "مرتجع مبيعات", showActionToolbar: true);
        }

        public void Open_SalesManagement()
        {
            NavigateTo(App.Services.GetRequiredService<UC_Sales_Management_VM>(), "إدارة المبيعات", showActionToolbar: true);
        }

        public void Open_SalesReports()
        {
            NavigateTo(App.Services.GetRequiredService<UC_Sales_Reports_VM>(), "تقارير المبيعات", showActionToolbar: false);
        }
    }
}