using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Accounting_VM
{
    public partial class JournalListItem : ObservableObject
    {
        public int Id { get; set; }
        public string EntryNumber { get; set; } = string.Empty;
        public DateTime EntryDate { get; set; }
        public string DocumentType { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal TotalDebit { get; set; }
        public decimal TotalCredit { get; set; }
        public string Status { get; set; } = string.Empty;
        public bool IsPosted { get; set; }
        public bool IsManual { get; set; }
        [ObservableProperty] private bool _isSelected;
    }

    /// <summary>ترحيل القيود اليدوية وفك ترحيلها، وإقفال وفتح الفترات المالية. القيود الآلية مرحّلة بمستنداتها.</summary>
    public partial class UC_Journal_Posting_VM : ObservableObject
    {
        private const string Title = "ترحيل القيود";
        private const string All = "الكل";
        private readonly IJournalService _svc;
        private readonly IMessageService _msg;
        private List<FiscalPeriod> _periods = new();
        private readonly FiscalPeriod _noPeriod = new() { Id = 0, Name = "كل الفترات" };

        public UC_Journal_Posting_VM(IJournalService svc, IMessageService msg)
        {
            _svc = svc; _msg = msg;
            LoadJournalsCommand = new AsyncRelayCommand(LoadAsync);
            PostSelectedCommand = new AsyncRelayCommand(() => ApplyAsync(true));
            UnpostSelectedCommand = new AsyncRelayCommand(() => ApplyAsync(false));
            OpenJournalDetailsCommand = new AsyncRelayCommand(DetailsAsync);
            ClosePeriodCommand = new AsyncRelayCommand(() => SetClosedAsync(true));
            OpenPeriodCommand = new AsyncRelayCommand(() => SetClosedAsync(false));
            DocumentTypes.Add(All); DocumentTypes.Add("قيد يومي"); DocumentTypes.Add("قيود المستندات (آلية)");
            PostingStatuses.Add(All); PostingStatuses.Add("مرحل"); PostingStatuses.Add("غير مرحل");
            SelectedDocumentType = All; SelectedPostingStatus = All;
            _ = InitAsync();
            LiveData.Register(this, static vm => _ = vm.LoadAsync());
        }

        public IAsyncRelayCommand LoadJournalsCommand { get; }
        public IAsyncRelayCommand PostSelectedCommand { get; }
        public IAsyncRelayCommand UnpostSelectedCommand { get; }
        public IAsyncRelayCommand OpenJournalDetailsCommand { get; }
        public IAsyncRelayCommand ClosePeriodCommand { get; }
        public IAsyncRelayCommand OpenPeriodCommand { get; }

        public ObservableCollection<string> DocumentTypes { get; } = new();
        public ObservableCollection<string> PostingStatuses { get; } = new();
        public ObservableCollection<FiscalPeriod> FiscalPeriods { get; } = new();
        public ObservableCollection<string> PrintTemplates { get; } = new();
        public ObservableCollection<JournalListItem> Journals { get; } = new();
        [ObservableProperty] private string _selectedDocumentType = All;
        [ObservableProperty] private string _selectedPostingStatus = All;
        [ObservableProperty] private FiscalPeriod? _selectedFiscalPeriod;
        [ObservableProperty] private string? _selectedPrintTemplate;
        [ObservableProperty] private JournalListItem? _selectedJournal;
        [ObservableProperty] private DateTime? _fromDate;
        [ObservableProperty] private DateTime? _toDate;
        [ObservableProperty] private string _notes = string.Empty;
        [ObservableProperty] private bool _showAffectedParentAccounts;
        [ObservableProperty] private bool _isAllJournalsSelected;
        [ObservableProperty] private decimal _sumDebit;
        [ObservableProperty] private decimal _sumCredit;

        partial void OnIsAllJournalsSelectedChanged(bool value) { foreach (var j in Journals) j.IsSelected = value; }
        partial void OnSelectedFiscalPeriodChanged(FiscalPeriod? value)
        {
            if (value != null && value.Id != 0) { FromDate = value.StartDate; ToDate = value.EndDate; }
        }

        private void Fail(Exception ex)
        {
            if (ex is ValidationException) _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else _msg.Show("حدث خطأ غير متوقع.", Title, MessageType.Error, details: ex.GetBaseException().Message);
        }

        private static string TypeName(DocumentType t) => t switch
        {
            Core.Models.DocumentType.Manual => "قيد يومي",
            Core.Models.DocumentType.PurchaseInvoice => "فاتورة مشتريات",
            Core.Models.DocumentType.PurchaseReturn => "مرتجع مشتريات",
            Core.Models.DocumentType.SalesInvoice => "فاتورة مبيعات",
            Core.Models.DocumentType.SalesReturn => "مرتجع مبيعات",
            Core.Models.DocumentType.ReceiptVoucher => "سند قبض",
            Core.Models.DocumentType.PaymentVoucher => "سند صرف",
            Core.Models.DocumentType.StockTransfer => "تحويل مخزني",
            Core.Models.DocumentType.InventoryCount => "جرد",
            _ => "قيد"
        };

        private async Task InitAsync()
        {
            try
            {
                await ReloadPeriodsAsync();
                var today = DateTime.Today;
                SelectedFiscalPeriod = _periods.FirstOrDefault(p => p.StartDate <= today && p.EndDate >= today) ?? _noPeriod;
                await LoadAsync();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ReloadPeriodsAsync()
        {
            var keep = SelectedFiscalPeriod?.Id;
            _periods = await _svc.GetPeriodsAsync();
            FiscalPeriods.Clear(); FiscalPeriods.Add(_noPeriod);
            foreach (var p in _periods) { p.Name = p.IsClosed && !p.Name.EndsWith(" (مقفلة)") ? p.Name + " (مقفلة)" : p.Name; FiscalPeriods.Add(p); }
            if (keep != null) SelectedFiscalPeriod = FiscalPeriods.FirstOrDefault(p => p.Id == keep);
        }

        private async Task LoadAsync()
        {
            try
            {
                DocumentType? t = SelectedDocumentType == "قيد يومي" ? Core.Models.DocumentType.Manual : null;
                bool? posted = SelectedPostingStatus == "مرحل" ? true : SelectedPostingStatus == "غير مرحل" ? false : null;
                var rows = await _svc.ListAsync(t, FromDate, ToDate, posted);
                if (SelectedDocumentType == "قيود المستندات (آلية)") rows = rows.Where(r => r.DocumentType != Core.Models.DocumentType.Manual).ToList();
                Journals.Clear();
                foreach (var r in rows)
                    Journals.Add(new JournalListItem
                    {
                        Id = r.Id, EntryNumber = r.DocumentNumber, EntryDate = r.Date, DocumentType = TypeName(r.DocumentType), Description = r.Description ?? string.Empty,
                        TotalDebit = r.TotalDebit, TotalCredit = r.TotalCredit, IsPosted = r.IsPosted, Status = r.IsPosted ? "مرحل" : "غير مرحل",
                        IsManual = r.DocumentType == Core.Models.DocumentType.Manual
                    });
                SumDebit = Journals.Sum(j => j.TotalDebit); SumCredit = Journals.Sum(j => j.TotalCredit);
                IsAllJournalsSelected = false;
            }
            catch (Exception ex) { Fail(ex); }
        }

        private IEnumerable<JournalListItem> Chosen() => Journals.Where(j => j.IsSelected).DefaultIfEmpty(SelectedJournal!).Where(j => j != null);

        private async Task ApplyAsync(bool post)
        {
            try
            {
                var chosen = Chosen().ToList();
                if (chosen.Count == 0) { _msg.Show("حدد قيداً واحداً على الأقل.", Title, MessageType.Information); return; }
                var ask = _msg.Show(post ? $"ترحيل {chosen.Count} قيد؟" : $"إلغاء ترحيل {chosen.Count} قيد؟ (القيود اليدوية فقط)", "تأكيد", MessageType.Question, MessageBoxButtons.YesNo);
                if (ask != DialogResult.Yes) return;
                var ids = chosen.Select(c => c.Id).ToList();
                var (done, failed) = post ? await _svc.PostAsync(ids) : await _svc.UnpostAsync(ids);
                await LoadAsync();
                var msg = $"تم {(post ? "ترحيل" : "إلغاء ترحيل")} {done} قيد." + (failed.Count > 0 ? "\nلم يتم:\n" + string.Join("\n", failed) : string.Empty);
                _msg.Show(msg, Title, failed.Count > 0 ? MessageType.Warning : MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task DetailsAsync()
        {
            try
            {
                var item = SelectedJournal ?? Journals.FirstOrDefault(j => j.IsSelected);
                if (item == null) { _msg.Show("اختر قيداً.", Title, MessageType.Information); return; }
                var je = await _svc.GetAsync(item.Id);
                if (je == null) return;
                var lines = string.Join("\n", je.Lines.Select(l => $"{l.Account.AccountNumber} {l.Account.Name}: مدين {l.DebitLocal:N3} | دائن {l.CreditLocal:N3}"));
                _msg.Show($"القيد {je.DocumentNumber} بتاريخ {je.EntryDate:yyyy/MM/dd}\n{lines}\nالإجمالي: {je.TotalDebit:N3}", "القيد المالي", MessageType.Information);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task SetClosedAsync(bool close)
        {
            try
            {
                var p = SelectedFiscalPeriod;
                if (p == null || p.Id == 0) { _msg.Show("اختر فترة مالية محددة.", Title, MessageType.Information); return; }
                var ask = _msg.Show(close ? $"إقفال الفترة «{p.Name}»؟ لن يرحَّل أي قيد بتاريخ داخلها حتى تفتح." : $"فتح الفترة «{p.Name}»؟", "تأكيد", MessageType.Question, MessageBoxButtons.YesNo);
                if (ask != DialogResult.Yes) return;
                await _svc.SetPeriodClosedAsync(p.Id, close);
                await ReloadPeriodsAsync();
                _msg.Show(close ? "تم إقفال الفترة." : "تم فتح الفترة.", Title, MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }
    }
}
