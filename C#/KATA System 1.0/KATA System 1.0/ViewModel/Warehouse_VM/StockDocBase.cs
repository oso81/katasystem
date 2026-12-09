using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Helpers;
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
        public event Action? QuantityChanged;

        public string ItemName => SelectedOption?.Name ?? string.Empty;
        public string UnitName => SelectedUnit?.UnitName ?? string.Empty;
        public List<StockUnitOption> Units => SelectedOption?.Units ?? new();
        public decimal ConversionFactor => SelectedUnit?.ConversionFactor ?? 1m;
        public bool HasOverflow => !MoneyMath.IsValidQuantity(Quantity) || !MoneyMath.TryStockQuantity(Quantity, ConversionFactor, out _);
        public decimal NetQuantity => MoneyMath.TryStockQuantity(Quantity, ConversionFactor, out var net) ? MoneyMath.RoundAmount(net) : 0m;
        public decimal CurrentQuantity => ConversionFactor == 0 ? 0 : (MoneyMath.TryDivideStockQuantity(BaseSystemQuantity, ConversionFactor, out var cur) ? MoneyMath.RoundAmount(cur) : 0m);
        public decimal ActualQuantity { get => Quantity; set => Quantity = value; }
        public decimal Difference => MoneyMath.TrySubtractStockQuantity(Quantity, CurrentQuantity, out var diff) ? MoneyMath.RoundAmount(diff) : 0m;

        partial void OnSelectedOptionChanged(StockItemOption? value)
        {
            OnPropertyChanged(nameof(ItemName)); OnPropertyChanged(nameof(Units));
            SelectedUnit = value?.Units.FirstOrDefault(u => u.IsDefault) ?? value?.Units.FirstOrDefault();
            ItemPicked?.Invoke(this);
        }
        partial void OnSelectedUnitChanged(StockUnitOption? value) { Refresh(); QuantityChanged?.Invoke(); }
        partial void OnQuantityChanged(decimal value) { Refresh(); OnPropertyChanged(nameof(ActualQuantity)); QuantityChanged?.Invoke(); }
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
        private bool _overflowWarned;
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
            PrintCommand = new AsyncRelayCommand(PrintA4Async);
            ExportCommand = new AsyncRelayCommand(ExportPdfAsync);
            ListCommand = new AsyncRelayCommand(ExportExcelAsync);
            Rows.CollectionChanged += (_, e) =>
            {
                if (e.NewItems != null) foreach (StockDocRow r in e.NewItems) { r.ItemPicked += OnItemPicked; r.QuantityChanged += OnRowQuantityChanged; }
                if (e.OldItems != null) foreach (StockDocRow r in e.OldItems) { r.ItemPicked -= OnItemPicked; r.QuantityChanged -= OnRowQuantityChanged; }
                int n = 0; foreach (var r in Rows) r.RowNumber = ++n;
                OnRowQuantityChanged();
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
        public IAsyncRelayCommand PrintCommand { get; }
        public IAsyncRelayCommand ExportCommand { get; }
        public IAsyncRelayCommand ListCommand { get; }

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
            else if (ex is OverflowException || ex.GetBaseException() is OverflowException)
                Msg.Show($"القيم المدخلة تتجاوز الحد الأقصى المسموح به للكمية ({MoneyMath.MaxQuantity:N0}). يرجى إدخال قيم صحيحة.", "تحقق من البيانات", MessageType.Warning);
            else Msg.Show("حدث خطأ غير متوقع.", Title, MessageType.Error, details: ex.GetBaseException().Message);
        }

        private void OnRowQuantityChanged()
        {
            if (Loading) return;
            if (Rows.Any(r => r.HasOverflow))
            {
                if (_overflowWarned) return;
                _overflowWarned = true;
                Msg.Show($"الكمية المدخلة تتجاوز الحد الأقصى المسموح به ({MoneyMath.MaxQuantity:N0}). يرجى إدخال قيمة صحيحة.", "تحقق من البيانات", MessageType.Warning);
                return;
            }
            _overflowWarned = false;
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
                _overflowWarned = false;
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
            _overflowWarned = false;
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
                r.BaseSystemQuantity = MoneyMath.TryMultiplyStockQuantity(l.SystemQuantity, r.ConversionFactor, out var baseSys) ? MoneyMath.RoundAmount(baseSys) : 0m;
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

        protected virtual string ExportSubtitle() =>
            $"رقم المستند: {DocumentNumber}  |  التاريخ: {(DocDate ?? DateTime.Today):yyyy/MM/dd}  |  الحالة: {StatusText}";

        protected virtual (List<ExportColumn> Columns, List<IReadOnlyList<string>> Rows, IReadOnlyList<string>? Summary) BuildExportTable()
        {
            var cols = new List<ExportColumn>
            {
                new() { Header = "م", Weight = 0.5 },
                new() { Header = "الصنف", Weight = 2.4 },
                new() { Header = "الوحدة", Weight = 1.0 },
                new() { Header = "الكمية", IsNumeric = true, Weight = 1.0 },
                new() { Header = "صافي الأساسية", IsNumeric = true, Weight = 1.1 },
                new() { Header = "ملاحظات", Weight = 1.6 }
            };
            var list = Rows.Where(r => r.SelectedOption != null).Select((r, i) => (IReadOnlyList<string>)new[]
            {
                (i + 1).ToString(), r.ItemName, r.UnitName, r.Quantity.ToString("N2"), r.NetQuantity.ToString("N2"), r.Notes ?? string.Empty
            }).ToList();
            decimal sumQty = 0m, sumNet = 0m;
            foreach (var r in Rows)
            {
                if (!MoneyMath.TryAddAmount(sumQty, r.Quantity, out sumQty)) sumQty = 0m;
                if (!MoneyMath.TryAddAmount(sumNet, r.NetQuantity, out sumNet)) sumNet = 0m;
            }
            var sum = new[] { "", "الإجمالي", "", sumQty.ToString("N2"), sumNet.ToString("N2"), "" };
            return (cols, list, sum);
        }

        private static async Task<CompanySetting?> GetCompanySafeAsync()
        {
            if (App.Services?.GetService(typeof(ISettingsService)) is ISettingsService st)
                try { return await st.GetCompanyAsync(); } catch { }
            return null;
        }

        private async Task PrintA4Async()
        {
            try
            {
                var (cols, rows, sum) = BuildExportTable();
                if (rows.Count == 0) { Msg.Show("لا توجد سطور في المستند للطباعة.", Title, MessageType.Information); return; }
                var comp = await GetCompanySafeAsync();
                ReportExporter.PrintReport(comp, Title, ExportSubtitle(), cols, rows, sum);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportPdfAsync()
        {
            try
            {
                var (cols, rows, sum) = BuildExportTable();
                if (rows.Count == 0) { Msg.Show("لا توجد سطور في المستند للتصدير.", Title, MessageType.Information); return; }
                var comp = await GetCompanySafeAsync();
                var safeNum = string.IsNullOrWhiteSpace(DocumentNumber) ? "Draft" : DocumentNumber.Replace("/", "-");
                var path = ReportExporter.ExportToPdfFile(comp, Title, $"StockDoc_{safeNum}", ExportSubtitle(), cols, rows, sum);
                if (path != null) Msg.Show($"تم تصدير المستند إلى PDF بنجاح:\n{path}", Title, MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportExcelAsync()
        {
            try
            {
                var (cols, rows, sum) = BuildExportTable();
                if (rows.Count == 0) { Msg.Show("لا توجد سطور في المستند للتصدير.", Title, MessageType.Information); return; }
                var comp = await GetCompanySafeAsync();
                var safeNum = string.IsNullOrWhiteSpace(DocumentNumber) ? "Draft" : DocumentNumber.Replace("/", "-");
                var path = ReportExporter.ExportToExcel(Title, $"StockDoc_{safeNum}", cols, rows, sum, ExportSubtitle(), comp);
                if (path != null) Msg.Show($"تم تصدير المستند إلى Excel بنجاح:\n{path}", Title, MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }
    }
}
