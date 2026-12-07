using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Accounting_VM
{
    /// <summary>كشف حساب عميل أو مورد من القيود المرحّلة: رصيد افتتاحي قبل الفترة ثم حركات برصيد جارٍ.</summary>
    public partial class UC_Account_Statement_VM : ObservableObject
    {
        private readonly IPartyLedgerService _ledger;
        private readonly IMessageService _msg;
        private bool _ready;

        public UC_Account_Statement_VM(IPartyLedgerService ledger, IMessageService msg)
        {
            _ledger = ledger; _msg = msg;
            LoadCommand = new AsyncRelayCommand(LoadAsync);
            SetCustomerCommand = new AsyncRelayCommand(() => SwitchAsync(PartyKind.Customer));
            SetSupplierCommand = new AsyncRelayCommand(() => SwitchAsync(PartyKind.Supplier));
            _ = SwitchAsync(PartyKind.Customer);
            LiveData.Register(this, static vm => _ = vm.RefreshAsync());
        }

        public IAsyncRelayCommand LoadCommand { get; }
        public IAsyncRelayCommand SetCustomerCommand { get; }
        public IAsyncRelayCommand SetSupplierCommand { get; }
        public ObservableCollection<PartyOption> Parties { get; } = new();
        public ObservableCollection<StatementLine> Lines { get; } = new();

        [ObservableProperty] private PartyKind _kind = PartyKind.Customer;
        [ObservableProperty] private PartyOption? _selectedParty;
        [ObservableProperty] private DateTime? _fromDate;
        [ObservableProperty] private DateTime? _toDate = DateTime.Today;
        [ObservableProperty] private string _partyLabel = "العميل";
        [ObservableProperty] private string _balanceMeaning = "الرصيد الموجب = على العميل لنا";
        [ObservableProperty] private decimal _openingBalance;
        [ObservableProperty] private decimal _totalDebit;
        [ObservableProperty] private decimal _totalCredit;
        [ObservableProperty] private decimal _closingBalance;

        partial void OnSelectedPartyChanged(PartyOption? value) { if (_ready) _ = LoadAsync(); }

        private void Fail(Exception ex)
        {
            if (ex is ValidationException) _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else _msg.Show("حدث خطأ غير متوقع.", "كشف حساب", MessageType.Error, details: ex.GetBaseException().Message);
        }

        private async Task SwitchAsync(PartyKind kind)
        {
            try
            {
                _ready = false;
                Kind = kind;
                PartyLabel = kind == PartyKind.Customer ? "العميل" : "المورد";
                BalanceMeaning = kind == PartyKind.Customer ? "الرصيد الموجب = على العميل لنا" : "الرصيد الموجب = للمورد علينا";
                Parties.Clear(); foreach (var p in await _ledger.GetPartiesAsync(kind)) Parties.Add(p);
                SelectedParty = null; Lines.Clear();
                OpeningBalance = TotalDebit = TotalCredit = ClosingBalance = 0;
                _ready = true;
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task RefreshAsync()
        {
            try
            {
                if (!_ready) return;
                LiveData.Merge(Parties, await _ledger.GetPartiesAsync(Kind), p => p.Id, SelectedParty?.Id);
                if (SelectedParty != null) await LoadAsync();
            }
            catch { /* تحديث خلفي */ }
        }

        private async Task LoadAsync()
        {
            try
            {
                Lines.Clear();
                if (SelectedParty == null) { OpeningBalance = TotalDebit = TotalCredit = ClosingBalance = 0; return; }
                if (FromDate != null && ToDate != null && FromDate > ToDate) { _msg.Show("تاريخ البداية بعد تاريخ النهاية.", "كشف حساب", MessageType.Warning); return; }
                var st = await _ledger.GetStatementAsync(Kind, SelectedParty.Id, FromDate, ToDate);
                foreach (var l in st.Lines) Lines.Add(l);
                OpeningBalance = st.OpeningBalance; TotalDebit = st.TotalDebit; TotalCredit = st.TotalCredit; ClosingBalance = st.ClosingBalance;
            }
            catch (Exception ex) { Fail(ex); }
        }
    }
}
