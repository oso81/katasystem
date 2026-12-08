using CommunityToolkit.Mvvm.Input;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;

namespace KATASystem_1_0.ViewModel
{
    public class SupplierViewModel : ObservableObject
    {
        // =====================================================================
        // الأوامر (تم الحفاظ على نفس الأسماء لضمان عدم كسر أي Binding في XAML)
        // =====================================================================
        public ICommand Open_ADDSuppliersCommand { get; }
        public ICommand Open_Supplier_Management_liersCommand { get; }
        public ICommand Open_Purchase_InvoiceCommand { get; }
        public ICommand Open_RerchasCommansd { get; }
        public ICommand Open_Procurement_ManagementCommand { get; }
        public ICommand Open_Procurement_ReportsCommand { get; }

        // =====================================================================
        // الشاشة الفرعية الحالية داخل قسم المشتريات والموردين
        // =====================================================================
        private object? _currentViewModelSupp;
        public object? CurrentViewModel_supp
        {
            get => _currentViewModelSupp;
            set => SetProperty(ref _currentViewModelSupp, value);
        }

        public SupplierViewModel()
        {
            Open_ADDSuppliersCommand = new RelayCommand(Opensupp);
            Open_Supplier_Management_liersCommand = new RelayCommand(Open_Supplier_Management);
            Open_Purchase_InvoiceCommand = new RelayCommand(Open_Purchase_Invoice);
            Open_RerchasCommansd = new RelayCommand(Open_Rerchas);
            Open_Procurement_ManagementCommand = new RelayCommand(Open_Procurement_Management);
            Open_Procurement_ReportsCommand = new RelayCommand(Open_Procurement_Reports);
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
        // دوال فتح الشاشات
        // =====================================================================
        public void Opensupp()
        {
            NavigateTo(App.Services.GetRequiredService<UC_ADD_Supplier_VM>(), "إضافة مورد", showActionToolbar: false);
        }

        public void Open_Supplier_Management()
        {
            NavigateTo(App.Services.GetRequiredService<UC_supp_man_VM>(), "إدارة الموردين", showActionToolbar: true);
        }

        public void Open_Purchase_Invoice()
        {
            NavigateTo(App.Services.GetRequiredService<UC_Purchase_Invoice_VM>(), "فاتورة شراء", showActionToolbar: true);
        }

        public void Open_Rerchas()
        {
            NavigateTo(App.Services.GetRequiredService<UC_Rerurns_VM>(), "مرتجع مشتريات", showActionToolbar: true);
        }

        public void Open_Procurement_Management()
        {
            NavigateTo(App.Services.GetRequiredService<UC_Procurement_Management_VM>(), "إدارة المشتريات", showActionToolbar: true);
        }

        public void Open_Procurement_Reports()
        {
            // شاشة التقارير لا تحتاج شريط الإجراءات العلوي
            NavigateTo(App.Services.GetRequiredService<UC_Procurement_Reports_VM>(), "تقارير المشتريات", showActionToolbar: false);
        }
    }
}