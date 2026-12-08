using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Accounting_VM
{
    public partial class DocumentPostingItem : ObservableObject
    {
        public int Id { get; set; }
        public DocumentType DocumentType { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateTime DocumentDate { get; set; }
        public string PartyName { get; set; } = string.Empty;
        public string WarehouseName { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public string Status { get; set; } = string.Empty;
        public bool CanPost { get; set; }
        public int? JournalEntryId { get; set; }

        [ObservableProperty] private bool _isSelected;
        public event Action? SelectionChanged;
        partial void OnIsSelectedChanged(bool value) => SelectionChanged?.Invoke();
    }

    /// <summary>ترحيل الفواتير والمستندات (مسودات المشتريات والمبيعات والمرتجعات) ومعاينة قيودها المالية</summary>
    public partial class UC_Documents_Posting_VM : ObservableObject
    {
        private const string Title = "ترحيل الفواتير والمستندات";
        private const string All = "الكل";
        private readonly IPostingService _svc;
        private readonly IMessageService _msg;

        public UC_Documents_Posting_VM(IPostingService svc, IMessageService msg)
        {
            _svc = svc;
            _msg = msg;

            LoadDocumentsCommand = new AsyncRelayCommand(LoadAsync);
            PostSelectedDocumentsCommand = new AsyncRelayCommand(PostSelectedAsync);
            UnpostSelectedDocumentsCommand = new RelayCommand(UnpostInfo);
            PreviewJournalCommand = new AsyncRelayCommand(PreviewJournalAsync);

            OperationTypes.Add(All);
            OperationTypes.Add("المشتريات");
            OperationTypes.Add("المبيعات");

            DocumentTypes.Add(All);
            DocumentTypes.Add("فاتورة شراء");
            DocumentTypes.Add("مرتجع شراء");
            DocumentTypes.Add("فاتورة بيع");
            DocumentTypes.Add("مرتجع بيع");

            InvoiceStatuses.Add(All);
            InvoiceStatuses.Add("مسودة");
            InvoiceStatuses.Add("مرحلة");
            InvoiceStatuses.Add("ملغاة");

            PostingStatuses.Add(All);
            PostingStatuses.Add("غير مرحلة");
            PostingStatuses.Add("مرحلة");

            SelectedOperationType = All;
            SelectedDocumentType = All;
            SelectedInvoiceStatus = All;
            SelectedPostingStatus = "غير مرحلة";

            _ = LoadAsync();
            LiveData.Register(this, static vm => _ = vm.LoadAsync());
        }

        public IAsyncRelayCommand LoadDocumentsCommand { get; }
        public IAsyncRelayCommand PostSelectedDocumentsCommand { get; }
        public IRelayCommand UnpostSelectedDocumentsCommand { get; }
        public IAsyncRelayCommand PreviewJournalCommand { get; }

        public ObservableCollection<string> OperationTypes { get; } = new();
        public ObservableCollection<string> DocumentTypes { get; } = new();
        public ObservableCollection<string> InvoiceStatuses { get; } = new();
        public ObservableCollection<string> PostingStatuses { get; } = new();
        public ObservableCollection<DocumentPostingItem> Documents { get; } = new();

        [ObservableProperty] private string _selectedOperationType = All;
        [ObservableProperty] private string _selectedDocumentType = All;
        [ObservableProperty] private string _selectedInvoiceStatus = All;
        [ObservableProperty] private string _selectedPostingStatus = "غير مرحلة";
        [ObservableProperty] private DateTime? _fromDate;
        [ObservableProperty] private DateTime? _toDate;
        [ObservableProperty] private DocumentPostingItem? _selectedDocument;
        [ObservableProperty] private bool _isAllDocumentsSelected;
        [ObservableProperty] private int _selectedCount;
        [ObservableProperty] private decimal _selectedTotalAmount;

        partial void OnIsAllDocumentsSelectedChanged(bool value)
        {
            foreach (var d in Documents) d.IsSelected = value;
            RecalcSelection();
        }

        private void RecalcSelection()
        {
            var sel = Documents.Where(d => d.IsSelected).ToList();
            SelectedCount = sel.Count;
            SelectedTotalAmount = sel.Sum(d => d.TotalAmount);
        }

        private void Fail(Exception ex)
        {
            if (ex is ValidationException) _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else _msg.Show("حدث خطأ غير متوقع.", Title, MessageType.Error, details: ex.GetBaseException().Message);
        }

        private DocumentPostingFilter BuildFilter() => new()
        {
            OperationGroup = SelectedOperationType,
            DocumentType = SelectedDocumentType switch
            {
                "فاتورة شراء" => DocumentType.PurchaseInvoice,
                "مرتجع شراء" => DocumentType.PurchaseReturn,
                "فاتورة بيع" => DocumentType.SalesInvoice,
                "مرتجع بيع" => DocumentType.SalesReturn,
                _ => null
            },
            Status = SelectedInvoiceStatus switch
            {
                "مسودة" => DocumentStatus.Draft,
                "مرحلة" => DocumentStatus.Posted,
                "ملغاة" => DocumentStatus.Cancelled,
                _ => null
            },
            PostedOnly = SelectedPostingStatus switch
            {
                "مرحلة" => true,
                "غير مرحلة" => false,
                _ => null
            },
            FromDate = FromDate,
            ToDate = ToDate
        };

        private async Task LoadAsync()
        {
            try
            {
                var list = await _svc.GetDocumentsAsync(BuildFilter());
                Documents.Clear();
                foreach (var r in list)
                {
                    var item = new DocumentPostingItem
                    {
                        Id = r.Id,
                        DocumentType = r.DocumentType,
                        DocumentNumber = r.DocumentNumber,
                        DocumentDate = r.DocumentDate,
                        PartyName = r.PartyName,
                        WarehouseName = r.WarehouseName,
                        TotalAmount = r.TotalAmount,
                        Status = r.Status,
                        CanPost = r.CanPost,
                        JournalEntryId = r.JournalEntryId
                    };
                    item.SelectionChanged += RecalcSelection;
                    Documents.Add(item);
                }
                IsAllDocumentsSelected = false;
                RecalcSelection();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private List<DocumentPostingItem> Chosen()
        {
            var list = Documents.Where(d => d.IsSelected).ToList();
            if (list.Count == 0 && SelectedDocument != null) list.Add(SelectedDocument);
            return list;
        }

        private async Task PostSelectedAsync()
        {
            try
            {
                var chosen = Chosen().Where(d => d.CanPost).ToList();
                if (chosen.Count == 0)
                {
                    _msg.Show("حدد مستنداً غير مرحل (مسودة) واحداً على الأقل للترحيل.", Title, MessageType.Information);
                    return;
                }
                var ask = _msg.Show($"اعتماد وترحيل {chosen.Count} مستنداً؟ سيتم تحديث المخزون وتوليد القيود المحاسبية.", "تأكيد الترحيل", MessageType.Question, MessageBoxButtons.YesNo);
                if (ask != DialogResult.Yes) return;

                var (done, failed) = await _svc.PostDocumentsAsync(chosen.Select(c => new DocumentPostingKey(c.DocumentType, c.Id)));
                await LoadAsync();
                var text = $"تم ترحيل {done} مستنداً بنجاح." + (failed.Count > 0 ? "\nتعذر ترحيل:\n" + string.Join("\n", failed) : string.Empty);
                _msg.Show(text, Title, failed.Count > 0 ? MessageType.Warning : MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void UnpostInfo()
        {
            _msg.Show("لضمان السلامة المحاسبية والمخزنية، لا يمكن إلغاء ترحيل الفواتير المعتمدة مباشرة. استخدم شاشة مرتجع المبيعات أو مرتجع المشتريات للتصحيح.", Title, MessageType.Warning);
        }

        private async Task PreviewJournalAsync()
        {
            try
            {
                var item = SelectedDocument ?? Documents.FirstOrDefault(d => d.IsSelected);
                if (item == null) { _msg.Show("اختر مستنداً لعرض قيده.", Title, MessageType.Information); return; }
                if (item.JournalEntryId == null) { _msg.Show("هذا المستند غير مرحل ولا يوجد له قيد مالي بعد.", Title, MessageType.Information); return; }
                var je = await _svc.GetJournalAsync(item.JournalEntryId.Value);
                if (je == null) { _msg.Show("القيد غير موجود.", Title, MessageType.Warning); return; }
                var lines = string.Join("\n", je.Lines.Select(l => $"{l.Account.AccountNumber} {l.Account.Name}: مدين {l.DebitLocal:N3} | دائن {l.CreditLocal:N3}"));
                _msg.Show($"القيد {je.DocumentNumber} بتاريخ {je.EntryDate:yyyy/MM/dd}\n{lines}\nالإجمالي: {je.TotalDebit:N3}", "القيد المالي", MessageType.Information);
            }
            catch (Exception ex) { Fail(ex); }
        }
    }
}
