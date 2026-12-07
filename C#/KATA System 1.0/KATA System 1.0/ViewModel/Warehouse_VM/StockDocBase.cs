using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Warehouse_VM
{
    /// <summary>سطر مشترك للتحويل والجرد. الكمية بوحدة السطر، والمخزن يحسب بالوحدة الأساسية.</summary>
    public partial class StockDocRow : ObservableObject
    {
        public int RowNumber { get; set; }
        [ObservableProperty] private bool _isSelected;
        [ObservableProperty] private StockItemOption? _selectedOption;
        [ObservableProperty] private StockUnitOption? _selectedUnit;
        [ObservableProperty] private decimal _quantity;
        [ObservableProperty] private string _notes = string.Empty;
        /// <summary>رصيد النظام بالوحدة الأساسية (للجرد)</summary>
        public decimal BaseSystemQuantity { get; set; }
        public event Action<StockDocRow>? ItemPicked;

        public string ItemName => SelectedOption?.Name ?? string.Empty;
        public string UnitName => SelectedUnit?.UnitName ?? string.Empty;
        public List<StockUnitOption> Units => SelectedOption?.Units ?? new();
        public decimal ConversionFactor => SelectedUnit?.ConversionFactor ?? 1m;
        public decimal NetQuantity => MoneyMath.RoundAmount(Quantity * ConversionFactor);
        public decimal CurrentQuantity => ConversionFactor == 0 ? 0 : MoneyMath.RoundAmount(BaseSystemQuantity / ConversionFactor);
        public decimal ActualQuantity { get => Quantity; set => Quantity = value; }
        public decimal Difference => MoneyMath.RoundAmount(Quantity - CurrentQuantity);

        partial void OnSelectedOptionChanged(StockItemOption? value)
        {
            OnPropertyChanged(nameof(ItemName)); OnPropertyChanged(nameof(Units));
            SelectedUnit = value?.Units.FirstOrDefault(u => u.IsDefault) ?? value?.Units.FirstOrDefault();
            ItemPicked?.Invoke(this);
        }
        partial void OnSelectedUnitChanged(StockUnitOption? value) => Refresh();
        partial void OnQuantityChanged(decimal value) { Refresh(); OnPropertyChanged(nameof(ActualQuantity)); }
        public void Refresh()
        {
            OnPropertyChanged(nameof(UnitName)); OnPropertyChanged(nameof(ConversionFactor)); OnPropertyChanged(nameof(NetQuantity));
            OnPropertyChanged(nameof(CurrentQuantity)); OnPropertyChanged(nameof(Difference));
        }
    }

    /// <summary>أساس شاشتي التحويل والجرد: مسودة، حفظ، اعتماد، تنقل، بحث.</summary>
    public abstract partial class StockDocBase : ObservableObject
    {
        protected readonly IStockService Svc;
        protected readonly IMessageService Msg;
        protected List<int> Ids = new();
        protected int CurrentId;
        protected byte[]? RowVersion;
        protected DocumentStatus Status = DocumentStatus.Draft;
        protected bool Loading;
        protected Dictionary<int, StockItemOption> ItemMap = new();
        protected abstract string Title { get; }

        protected StockDocBase(IStockService svc, IMessageService msg)
        {
            Svc = svc; Msg = msg;
            SaveCommand = new AsyncRelayCommand(() => SaveAsync(false));
            NewCommand = new AsyncRelayCommand(NewCoreAsync);
            DeleteCommand = new AsyncRelayCommand(DeleteAsync);
            FirstCommand = new AsyncRelayCommand(() => GoAsync(0, true));
            LastCommand = new AsyncRelayCommand(() => GoAsync(int.MaxValue, true));
            NextCommand = new AsyncRelayCommand(() => GoAsync(1, false));
            PreviousCommand = new AsyncRelayCommand(() => GoAsync(-1, false));
            SearchCommand = new AsyncRelayCommand(SearchAsync);
            Rows.CollectionChanged += (_, e) =>
            {
                if (e.NewItems != null) foreach (StockDocRow r in e.NewItems) r.ItemPicked += OnItemPicked;
                if (e.OldItems != null) foreach (StockDocRow r in e.OldItems) r.ItemPicked -= OnItemPicked;
                int n = 0; foreach (var r in Rows) r.RowNumber = ++n;
            };
        }

        public IAsyncRelayCommand SaveCommand { get; }
        public IAsyncRelayCommand NewCommand { get; }
        public IAsyncRelayCommand DeleteCommand { get; }
        public IAsyncRelayCommand FirstCommand { get; }
        public IAsyncRelayCommand LastCommand { get; }
        public IAsyncRelayCommand NextCommand { get; }
        public IAsyncRelayCommand PreviousCommand { get; }
        public IAsyncRelayCommand SearchCommand { get; }

        public ObservableCollection<StockDocRow> Rows { get; } = new();
        public ObservableCollection<StockItemOption> AllItems { get; } = new();
        [ObservableProperty] private string _documentNumber = string.Empty;
        [ObservableProperty] private string _statusText = "مسودة";
        [ObservableProperty] private bool _isReadOnlyDocument;
        [ObservableProperty] private string _searchText = string.Empty;
        [ObservableProperty] private DateTime? _docDate = DateTime.Today;
        [ObservableProperty] private string _notes = string.Empty;
        [ObservableProperty] private bool _isAllItemsSelected;

        partial void OnDocDateChanged(DateTime? value) => DateAliasChanged();
        protected virtual void DateAliasChanged() { }
        public bool IsEditable => !IsReadOnlyDocument;
        partial void OnIsReadOnlyDocumentChanged(bool value) => OnPropertyChanged(nameof(IsEditable));
        partial void OnIsAllItemsSelectedChanged(bool value) { foreach (var r in Rows) r.IsSelected = value; }

        protected abstract Task<string> PeekNumberAsync();
        protected abstract Task<List<int>> GetIdsAsync();
        protected abstract Task<StockDocView?> GetAsync(int id);
        protected abstract Task<StockDocView?> FindAsync(string number);
        protected abstract Task<StockSaveResult> SaveCoreAsync(StockDocDto dto, bool post);
        protected abstract Task DeleteCoreAsync(int id);
        protected abstract StockDocDto BuildHeader();
        protected abstract void ApplyHeader(StockDocView v);
        protected abstract void ResetHeader();
        protected abstract string ApproveQuestion();
        protected virtual void OnItemPicked(StockDocRow row) { }

        protected void Fail(Exception ex)
        {
            if (ex is ValidationException) Msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else Msg.Show("حدث خطأ غير متوقع.", Title, MessageType.Error, details: ex.GetBaseException().Message);
        }

        protected async Task LoadLookupsAsync()
        {
            var l = await Svc.GetLookupsAsync();
            ItemMap = l.Items.ToDictionary(i => i.Id);
            AllItems.Clear(); foreach (var i in l.Items) AllItems.Add(i);
            ApplyLookups(l);
        }
        protected abstract void ApplyLookups(StockLookups l);

        protected async Task InitAsync()
        {
            try { await LoadLookupsAsync(); Ids = await GetIdsAsync(); await NewCoreAsync(); }
            catch (Exception ex) { Fail(ex); }
        }

        protected async Task NewCoreAsync()
        {
            try
            {
                Loading = true;
                CurrentId = 0; RowVersion = null; Status = DocumentStatus.Draft;
                Rows.Clear(); Notes = string.Empty; DocDate = DateTime.Today;
                IsReadOnlyDocument = false; StatusText = "مسودة"; IsAllItemsSelected = false;
                ResetHeader();
                DocumentNumber = await PeekNumberAsync();
                Loading = false;
                await AfterNewAsync();
            }
            catch (Exception ex) { Loading = false; Fail(ex); }
        }
        protected virtual Task AfterNewAsync() => Task.CompletedTask;

        protected void LoadView(StockDocView v)
        {
            Loading = true;
            CurrentId = v.Id; RowVersion = v.RowVersion; Status = v.Status;
            DocumentNumber = v.DocumentNumber; DocDate = v.Date; Notes = v.Notes ?? string.Empty;
            ApplyHeader(v);
            Rows.Clear();
            foreach (var l in v.Lines)
            {
                if (!ItemMap.TryGetValue(l.ItemId, out var opt)) continue;
                var r = new StockDocRow { SelectedOption = opt };
                r.SelectedUnit = opt.Units.FirstOrDefault(u => u.ItemUnitId == l.ItemUnitId) ?? r.SelectedUnit;
                r.Quantity = l.Quantity; r.Notes = l.Notes ?? string.Empty;
                r.BaseSystemQuantity = MoneyMath.RoundAmount(l.SystemQuantity * r.ConversionFactor);
                r.Refresh();
                Rows.Add(r);
            }
            IsReadOnlyDocument = v.Status != DocumentStatus.Draft;
            StatusText = v.Status == DocumentStatus.Posted ? "معتمد" : v.Status == DocumentStatus.Cancelled ? "ملغى" : "مسودة";
            Loading = false;
        }

        protected async Task OpenAsync(int id)
        {
            var v = await GetAsync(id);
            if (v == null) { Msg.Show("المستند غير موجود.", Title, MessageType.Warning); return; }
            LoadView(v);
        }

        private bool GuardEditable()
        {
            if (!IsReadOnlyDocument) return true;
            Msg.Show("المستند المعتمد لا يعدل.", Title, MessageType.Warning);
            return false;
        }

        protected StockDocDto BuildDto()
        {
            var dto = BuildHeader();
            dto.Id = CurrentId; dto.RowVersion = RowVersion; dto.Date = (DocDate ?? DateTime.Today).Date; dto.Notes = string.IsNullOrWhiteSpace(Notes) ? null : Notes.Trim();
            foreach (var r in Rows.Where(r => r.SelectedOption != null && r.SelectedUnit != null))
                dto.Lines.Add(new StockLineDto
                {
                    ItemId = r.SelectedOption!.Id, ItemUnitId = r.SelectedUnit!.ItemUnitId, Quantity = r.Quantity,
                    Notes = string.IsNullOrWhiteSpace(r.Notes) ? null : r.Notes.Trim()
                });
            return dto;
        }

        protected async Task SaveAsync(bool post)
        {
            if (!GuardEditable()) return;
            try
            {
                if (post)
                {
                    var ask = Msg.Show(ApproveQuestion(), "تأكيد الاعتماد", MessageType.Question, MessageBoxButtons.YesNo);
                    if (ask != DialogResult.Yes) return;
                }
                var res = await SaveCoreAsync(BuildDto(), post);
                Ids = await GetIdsAsync();
                var v = await GetAsync(res.Id);
                if (v != null) LoadView(v);
                var warn = res.Warnings.Count > 0 ? "\n" + string.Join("\n", res.Warnings) : string.Empty;
                Msg.Show((post ? $"تم اعتماد المستند {res.DocumentNumber}." : $"تم حفظ المسودة {res.DocumentNumber}.") + warn, Title,
                    res.Warnings.Count > 0 ? MessageType.Warning : MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        protected Task ApproveCoreAsync() => SaveAsync(true);

        private async Task DeleteAsync()
        {
            try
            {
                if (CurrentId == 0) { Msg.Show("لا يوجد مستند محفوظ لحذفه.", Title, MessageType.Warning); return; }
                if (Status != DocumentStatus.Draft) { Msg.Show("لا يمكن حذف مستند معتمد.", Title, MessageType.Warning); return; }
                var ask = Msg.Show($"حذف المسودة {DocumentNumber}؟", "تأكيد الحذف", MessageType.Question, MessageBoxButtons.YesNo);
                if (ask != DialogResult.Yes) return;
                await DeleteCoreAsync(CurrentId);
                Ids = await GetIdsAsync();
                await NewCoreAsync();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task GoAsync(int step, bool absolute)
        {
            try
            {
                Ids = await GetIdsAsync();
                if (Ids.Count == 0) { Msg.Show("لا توجد مستندات محفوظة.", Title, MessageType.Information); return; }
                var idx = CurrentId == 0 ? (step > 0 ? -1 : Ids.Count) : Ids.IndexOf(CurrentId);
                var target = absolute ? (step == 0 ? 0 : Ids.Count - 1) : Math.Clamp(idx + step, 0, Ids.Count - 1);
                await OpenAsync(Ids[target]);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task SearchAsync()
        {
            try
            {
                var key = (SearchText ?? string.Empty).Trim();
                if (key.Length == 0) return;
                var hit = await FindAsync(key);
                if (hit == null) { Msg.Show("لا يوجد مستند بهذا الرقم.", "بحث", MessageType.Information); return; }
                LoadView(hit);
            }
            catch (Exception ex) { Fail(ex); }
        }
    }
}
