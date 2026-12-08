using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Accounting_VM
{
    public partial class StockMovementPostingItem : ObservableObject
    {
        public int DocumentId { get; set; }
        public DocumentType DocumentType { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateTime MovementDate { get; set; }
        public string WarehouseName { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public decimal Quantity { get; set; }
        public string UnitName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public bool CanPost { get; set; }
        public int? JournalEntryId { get; set; }

        [ObservableProperty] private bool _isSelected;
    }

    /// <summary>ترحيل الحركات المخزنية (التحويلات المخزنية ومستندات الجرد) ومعاينة قيودها</summary>
    public partial class UC_Stock_Movements_Posting_VM : ObservableObject
    {
        private const string Title = "ترحيل الحركات المخزنية";
        private const string All = "الكل";
        private readonly IPostingService _svc;
        private readonly IWarehouseService _warehouses;
        private readonly IMessageService _msg;
        private readonly Warehouse _allWh = new() { Id = 0, Name = "كل المستودعات" };

        public UC_Stock_Movements_Posting_VM(IPostingService svc, IWarehouseService warehouses, IMessageService msg)
        {
            _svc = svc;
            _warehouses = warehouses;
            _msg = msg;

            LoadMovementsCommand = new AsyncRelayCommand(LoadAsync);
            PostSelectedMovementsCommand = new AsyncRelayCommand(PostSelectedAsync);
            UnpostSelectedMovementsCommand = new RelayCommand(UnpostInfo);
            PreviewJournalCommand = new AsyncRelayCommand(PreviewJournalAsync);

            MovementTypes.Add(All);
            MovementTypes.Add("تحويل مخزني");
            MovementTypes.Add("جرد مخزني");

            DocumentTypes.Add(All);
            DocumentTypes.Add("تحويل مخزني");
            DocumentTypes.Add("جرد مخزني");

            PostingStatuses.Add(All);
            PostingStatuses.Add("غير مرحلة");
            PostingStatuses.Add("مرحلة");

            PrintTemplates.Add("نموذج A4 قياسي");
            PrintTemplates.Add("ملخص الحركات");

            SelectedMovementType = All;
            SelectedDocumentType = All;
            SelectedPostingStatus = "غير مرحلة";
            SelectedPrintTemplate = PrintTemplates[0];

            _ = InitAsync();
            LiveData.Register(this, static vm => _ = vm.LoadAsync());
        }

        public IAsyncRelayCommand LoadMovementsCommand { get; }
        public IAsyncRelayCommand PostSelectedMovementsCommand { get; }
        public IRelayCommand UnpostSelectedMovementsCommand { get; }
        public IAsyncRelayCommand PreviewJournalCommand { get; }

        public ObservableCollection<string> MovementTypes { get; } = new();
        public ObservableCollection<Warehouse> Warehouses { get; } = new();
        public ObservableCollection<string> DocumentTypes { get; } = new();
        public ObservableCollection<string> PostingStatuses { get; } = new();
        public ObservableCollection<string> PrintTemplates { get; } = new();
        public ObservableCollection<StockMovementPostingItem> StockMovements { get; } = new();

        [ObservableProperty] private string _selectedMovementType = All;
        [ObservableProperty] private Warehouse? _selectedWarehouse;
        [ObservableProperty] private string _selectedDocumentType = All;
        [ObservableProperty] private string _selectedPostingStatus = "غير مرحلة";
        [ObservableProperty] private DateTime? _fromDate;
        [ObservableProperty] private DateTime? _toDate;
        [ObservableProperty] private string _notes = string.Empty;
        [ObservableProperty] private string? _selectedPrintTemplate;
        [ObservableProperty] private bool _showAffectedParentAccounts;
        [ObservableProperty] private StockMovementPostingItem? _selectedMovement;
        [ObservableProperty] private bool _isAllMovementsSelected;
        [ObservableProperty] private int _totalMovementsCount;

        partial void OnIsAllMovementsSelectedChanged(bool value)
        {
            foreach (var m in StockMovements) m.IsSelected = value;
        }

        private void Fail(Exception ex)
        {
            if (ex is ValidationException) _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else _msg.Show("حدث خطأ غير متوقع.", Title, MessageType.Error, details: ex.GetBaseException().Message);
        }

        private async Task InitAsync()
        {
            try
            {
                var whs = await _warehouses.GetAllAsync();
                Warehouses.Clear();
                Warehouses.Add(_allWh);
                foreach (var w in whs.Where(w => w.IsActive)) Warehouses.Add(w);
                SelectedWarehouse = _allWh;
                await LoadAsync();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private StockPostingFilter BuildFilter() => new()
        {
            MovementCategory = SelectedMovementType,
            WarehouseId = SelectedWarehouse?.Id > 0 ? SelectedWarehouse.Id : null,
            DocumentType = SelectedDocumentType switch
            {
                "تحويل مخزني" => DocumentType.StockTransfer,
                "جرد مخزني" => DocumentType.InventoryCount,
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
                var list = await _svc.GetStockMovementsAsync(BuildFilter());
                StockMovements.Clear();
                foreach (var r in list)
                {
                    StockMovements.Add(new StockMovementPostingItem
                    {
                        DocumentId = r.DocumentId,
                        DocumentType = r.DocumentType,
                        DocumentNumber = r.DocumentNumber,
                        MovementDate = r.MovementDate,
                        WarehouseName = r.WarehouseName,
                        ItemName = r.ItemName,
                        Quantity = r.Quantity,
                        UnitName = r.UnitName,
                        Status = r.Status,
                        CanPost = r.CanPost,
                        JournalEntryId = r.JournalEntryId
                    });
                }
                TotalMovementsCount = StockMovements.Count;
                IsAllMovementsSelected = false;
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task PostSelectedAsync()
        {
            try
            {
                var chosen = StockMovements.Where(m => m.IsSelected).ToList();
                if (chosen.Count == 0 && SelectedMovement != null) chosen.Add(SelectedMovement);
                var keys = chosen.Where(m => m.CanPost).Select(m => new DocumentPostingKey(m.DocumentType, m.DocumentId)).Distinct().ToList();
                if (keys.Count == 0)
                {
                    _msg.Show("حدد حركة مخزنية غير مرحلة واحدة على الأقل للترحيل.", Title, MessageType.Information);
                    return;
                }
                var ask = _msg.Show($"اعتماد وترحيل {keys.Count} مستند مخزني؟ سيتم تحديث الأرصدة وتوليد قيود فروقات الجرد.", "تأكيد الترحيل", MessageType.Question, MessageBoxButtons.YesNo);
                if (ask != DialogResult.Yes) return;

                var (done, failed) = await _svc.PostStockDocumentsAsync(keys);
                await LoadAsync();
                var text = $"تم ترحيل {done} مستند مخزني بنجاح." + (failed.Count > 0 ? "\nتعذر ترحيل:\n" + string.Join("\n", failed) : string.Empty);
                _msg.Show(text, Title, failed.Count > 0 ? MessageType.Warning : MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void UnpostInfo()
        {
            _msg.Show("لا يمكن إلغاء ترحيل الحركات المخزنية المعتمدة مباشرة حفاظاً على تسلسل التكلفة والأرصدة. قم بإنشاء تحويل عكسي أو تسوية جرد جديدة.", Title, MessageType.Warning);
        }

        private async Task PreviewJournalAsync()
        {
            try
            {
                var item = SelectedMovement ?? StockMovements.FirstOrDefault(m => m.IsSelected);
                if (item == null) { _msg.Show("اختر حركة مخزنية لعرض قيدها.", Title, MessageType.Information); return; }
                if (item.JournalEntryId == null)
                {
                    _msg.Show("لا يوجد قيد مالي مرتبط بهذه الحركة (التحويل بين المخازن لا يولّد قيداً، أو المستند غير مرحل).", Title, MessageType.Information);
                    return;
                }
                var je = await _svc.GetJournalAsync(item.JournalEntryId.Value);
                if (je == null) { _msg.Show("القيد غير موجود.", Title, MessageType.Warning); return; }
                var lines = string.Join("\n", je.Lines.Select(l => $"{l.Account.AccountNumber} {l.Account.Name}: مدين {l.DebitLocal:N3} | دائن {l.CreditLocal:N3}"));
                _msg.Show($"القيد {je.DocumentNumber} بتاريخ {je.EntryDate:yyyy/MM/dd}\n{lines}\nالإجمالي: {je.TotalDebit:N3}", "القيد المالي", MessageType.Information);
            }
            catch (Exception ex) { Fail(ex); }
        }
    }
}
