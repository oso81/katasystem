using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Accounting_VM
{
    public class StatementAccountOption
    {
        public PartyKind Kind { get; set; }
        public int Id { get; set; }
        public string DisplayName { get; set; } = string.Empty;
    }

    public class AccountStatementRow
    {
        public DateTime EntryDate { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string DocumentType { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal Debit { get; set; }
        public decimal Credit { get; set; }
        public decimal RunningBalance { get; set; }
    }

    /// <summary>التقارير المالية. مفعّل حالياً: تبويب كشف الحساب (عملاء وموردون من القيود المرحّلة). بقية التبويبات في دفعة المحاسبة 2.8.</summary>
    public partial class UC_Financial_Reports_VM : ObservableObject
    {
        private readonly IPartyLedgerService _ledger;
        private readonly IMessageService _msg;

        public UC_Financial_Reports_VM(IPartyLedgerService ledger, IMessageService msg)
        {
            _ledger = ledger; _msg = msg;
            LoadAccountStatementCommand = new AsyncRelayCommand(LoadStatementAsync);
            _ = LoadAccountsAsync();
            LiveData.Register(this, static vm => _ = vm.LoadAccountsAsync());
        }

        public IAsyncRelayCommand LoadAccountStatementCommand { get; }
        public ObservableCollection<StatementAccountOption> Accounts { get; } = new();
        public ObservableCollection<AccountStatementRow> AccountStatementLines { get; } = new();

        [ObservableProperty] private int _selectedReportTabIndex;
        [ObservableProperty] private StatementAccountOption? _selectedAccount;
        [ObservableProperty] private DateTime? _fromDate;
        [ObservableProperty] private DateTime? _toDate = DateTime.Today;
        [ObservableProperty] private decimal _statementTotalDebit;
        [ObservableProperty] private decimal _statementTotalCredit;
        [ObservableProperty] private decimal _statementEndingBalance;

        private async Task LoadAccountsAsync()
        {
            try
            {
                var keep = SelectedAccount;
                var list = new List<StatementAccountOption>();
                foreach (var p in await _ledger.GetPartiesAsync(PartyKind.Customer)) list.Add(new StatementAccountOption { Kind = PartyKind.Customer, Id = p.Id, DisplayName = "عميل: " + p.Name });
                foreach (var p in await _ledger.GetPartiesAsync(PartyKind.Supplier)) list.Add(new StatementAccountOption { Kind = PartyKind.Supplier, Id = p.Id, DisplayName = "مورد: " + p.Name });
                Accounts.Clear(); foreach (var a in list) Accounts.Add(a);
                if (keep != null) SelectedAccount = Accounts.FirstOrDefault(a => a.Kind == keep.Kind && a.Id == keep.Id);
            }
            catch { /* تحديث خلفي */ }
        }

        private async Task LoadStatementAsync()
        {
            try
            {
                AccountStatementLines.Clear();
                StatementTotalDebit = StatementTotalCredit = StatementEndingBalance = 0;
                if (SelectedAccount == null) { _msg.Show("اختر العميل أو المورد أولاً.", "كشف الحساب", MessageType.Warning); return; }
                if (FromDate != null && ToDate != null && FromDate > ToDate) { _msg.Show("تاريخ البداية بعد تاريخ النهاية.", "كشف الحساب", MessageType.Warning); return; }
                var st = await _ledger.GetStatementAsync(SelectedAccount.Kind, SelectedAccount.Id, FromDate, ToDate);
                // سطر الرصيد الافتتاحي أولاً
                AccountStatementLines.Add(new AccountStatementRow { EntryDate = FromDate ?? DateTime.Today, DocumentType = "رصيد افتتاحي", Description = "الرصيد قبل بداية الفترة", RunningBalance = st.OpeningBalance });
                foreach (var l in st.Lines)
                    AccountStatementLines.Add(new AccountStatementRow { EntryDate = l.Date, DocumentNumber = l.DocumentNumber, DocumentType = l.DocumentType, Description = l.Description, Debit = l.Debit, Credit = l.Credit, RunningBalance = l.Balance });
                StatementTotalDebit = st.TotalDebit; StatementTotalCredit = st.TotalCredit; StatementEndingBalance = st.ClosingBalance;
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning); }
            catch (Exception ex) { _msg.Show("حدث خطأ غير متوقع.", "كشف الحساب", MessageType.Error, details: ex.GetBaseException().Message); }
        }
    }
}
