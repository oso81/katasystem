using Microsoft.Extensions.DependencyInjection;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.ViewModel.Accounting_VM;
using KATASystem_1_0.Views.Services;
using System.Windows.Input;

namespace KATASystem_1_0.ViewModel
{
    public class UC_Main_Accounting_VM : ObservableObject
    {
        // =====================================================================
        // أوامر شاشات قسم إدارة الحسابات
        // =====================================================================
        public ICommand Open_ChartOfAccountsCommand { get; }
        public ICommand Open_JournalEntryCommand { get; }
        public ICommand Open_PaymentVoucherCommand { get; }
        public ICommand Open_JournalPostingCommand { get; }
        public ICommand Open_DocumentsPostingCommand { get; }
        public ICommand Open_StockMovementsPostingCommand { get; }
        public ICommand Open_FinancialReportsCommand { get; }

        // =====================================================================
        // الشاشة الفرعية الحالية داخل قسم الحسابات
        // =====================================================================
        private object? _currentViewModelAcc;
        public object? CurrentViewModel_acc
        {
            get => _currentViewModelAcc;
            set => SetProperty(ref _currentViewModelAcc, value);
        }

        public UC_Main_Accounting_VM()
        {
            Open_ChartOfAccountsCommand = new RelayCommand(Open_ChartOfAccounts);
            Open_JournalEntryCommand = new RelayCommand(Open_JournalEntry);
            Open_PaymentVoucherCommand = new RelayCommand(Open_PaymentVoucher);
            Open_JournalPostingCommand = new RelayCommand(Open_JournalPosting);
            Open_DocumentsPostingCommand = new RelayCommand(Open_DocumentsPosting);
            Open_StockMovementsPostingCommand = new RelayCommand(Open_StockMovementsPosting);
            Open_FinancialReportsCommand = new RelayCommand(Open_FinancialReports);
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
        // دوال فتح شاشات الحسابات
        // =====================================================================
        public void Open_ChartOfAccounts()
        {
            NavigateTo(App.Services.GetRequiredService<UC_Chart_Of_Accounts_VM>(), "دليل الحسابات", showActionToolbar: true);
        }

        public void Open_JournalEntry()
        {
            NavigateTo(App.Services.GetRequiredService<UC_Journal_Entry_VM>(), "قيد اليومية", showActionToolbar: true);
        }

        public void Open_PaymentVoucher()
        {
            NavigateTo(App.Services.GetRequiredService<UC_Payment_Voucher_VM>(), "سند الصرف والقبض", showActionToolbar: true);
        }

        public void Open_JournalPosting()
        {
            NavigateTo(App.Services.GetRequiredService<UC_Journal_Posting_VM>(), "ترحيل القيود المالية", showActionToolbar: false);
        }

        public void Open_DocumentsPosting()
        {
            NavigateTo(App.Services.GetRequiredService<UC_Documents_Posting_VM>(), "ترحيل الفواتير", showActionToolbar: false);
        }

        public void Open_StockMovementsPosting()
        {
            NavigateTo(App.Services.GetRequiredService<UC_Stock_Movements_Posting_VM>(), "ترحيل الحركات المخزنية", showActionToolbar: false);
        }

        public void Open_FinancialReports()
        {
            NavigateTo(App.Services.GetRequiredService<UC_Financial_Reports_VM>(), "التقارير المالية", showActionToolbar: false);
         
        }
    }
}