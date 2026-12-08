using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Warehouse_VM
{
    /// <summary>جرد مخزن: يعبأ بالأصناف ذات الرصيد، والفروقات تسوى عند الاعتماد بحركة وقيد صافٍ.</summary>
    public partial class UC_Inventory_Count_VM : StockDocBase
    {
        protected override string Title => "الجرد المخزني";

        public UC_Inventory_Count_VM(IStockService svc, IMessageService msg) : base(svc, msg)
        {
            ApproveInventoryCountCommand = new AsyncRelayCommand(ApproveCoreAsync);
            ViewJournalEntryCommand = new AsyncRelayCommand(ViewJournalAsync);
            _ = InitAsync();
            LiveData.Register(this, static vm => _ = vm.RefreshLookupsAsync());
        }

        public IAsyncRelayCommand ApproveInventoryCountCommand { get; }
        public IAsyncRelayCommand ViewJournalEntryCommand { get; }
        public ObservableCollection<Warehouse> Warehouses { get; } = new();
        public ObservableCollection<StockDocRow> InventoryItems => Rows;
        [ObservableProperty] private Warehouse? _selectedWarehouse;
        [ObservableProperty] private StockDocRow? _selectedInventoryItem;
        public DateTime? CountDate { get => DocDate; set => DocDate = value; }
        protected override void DateAliasChanged() => OnPropertyChanged(nameof(CountDate));

        partial void OnSelectedWarehouseChanged(Warehouse? value)
        {
            if (!Loading && CurrentId == 0) _ = FillFromWarehouseAsync();
        }

        private async Task RefreshLookupsAsync()
        {
            try
            {
                var w = SelectedWarehouse?.Id;
                Loading = true; await LoadLookupsAsync(); SelectedWarehouse = Warehouses.FirstOrDefault(x => x.Id == w); Loading = false;
            }
            catch (Exception ex) { Loading = false; Fail(ex); }
        }

        protected override void ApplyLookups(StockLookups l)
        {
            Warehouses.Clear(); foreach (var w in l.Warehouses) Warehouses.Add(w);
        }

        private async Task FillFromWarehouseAsync()
        {
            try
            {
                Rows.Clear();
                if (SelectedWarehouse == null) return;
                var q = await Svc.GetWarehouseQuantitiesAsync(SelectedWarehouse.Id);
                foreach (var kv in q.Where(k => k.Value != 0 && ItemMap.ContainsKey(k.Key)).OrderBy(k => ItemMap[k.Key].Code))
                {
                    var r = new StockDocRow { SelectedOption = ItemMap[kv.Key], BaseSystemQuantity = kv.Value };
                    r.Quantity = r.CurrentQuantity; r.Refresh();
                    Rows.Add(r);
                }
            }
            catch (Exception ex) { Fail(ex); }
        }

        protected override async void OnItemPicked(StockDocRow row)
        {
            if (Loading || IsReadOnlyDocument || SelectedWarehouse == null || row.SelectedOption == null) return;
            try
            {
                var q = await Svc.GetWarehouseQuantitiesAsync(SelectedWarehouse.Id);
                row.BaseSystemQuantity = q.TryGetValue(row.SelectedOption.Id, out var v) ? v : 0m;
                row.Quantity = row.CurrentQuantity; row.Refresh();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ViewJournalAsync()
        {
            try
            {
                if (CurrentId == 0 || Status == DocumentStatus.Draft) { Msg.Show("القيد يُنشأ عند اعتماد الجرد.", "القيد المحاسبي", MessageType.Information); return; }
                var je = await Svc.GetCountJournalAsync(CurrentId);
                if (je == null) { Msg.Show("لا يوجد قيد لهذا الجرد (لا فروقات مالية).", "القيد المحاسبي", MessageType.Information); return; }
                var lines = string.Join("\n", je.Lines.Select(l => $"{l.Account.AccountNumber} {l.Account.Name}: مدين {l.DebitLocal:N3} | دائن {l.CreditLocal:N3}"));
                Msg.Show($"القيد {je.DocumentNumber} بتاريخ {je.EntryDate:yyyy/MM/dd}\n{lines}\nالإجمالي: {je.TotalDebit:N3}", "القيد المحاسبي", MessageType.Information);
            }
            catch (Exception ex) { Fail(ex); }
        }

        protected override Task<string> PeekNumberAsync() => Svc.PeekCountNumberAsync();
        protected override Task<List<int>> GetIdsAsync() => Svc.GetCountIdsAsync();
        protected override Task<StockDocView?> GetAsync(int id) => Svc.GetCountAsync(id);
        protected override Task<StockDocView?> FindAsync(string number) => Svc.FindCountAsync(number);
        protected override Task<StockSaveResult> SaveCoreAsync(StockDocDto dto, bool post) => Svc.SaveCountAsync(dto, post);
        protected override Task DeleteCoreAsync(int id) => Svc.DeleteCountDraftAsync(id);
        protected override StockDocDto BuildHeader() => new() { WarehouseId = SelectedWarehouse?.Id ?? 0 };
        protected override void ApplyHeader(StockDocView v) => SelectedWarehouse = Warehouses.FirstOrDefault(w => w.Id == v.WarehouseId);
        protected override void ResetHeader() => SelectedWarehouse = null;
        protected override string ApproveQuestion() =>
            $"سيتم اعتماد جرد «{SelectedWarehouse?.Name}» وتسوية الفروقات بحركات مخزنية وقيد محاسبي، ولا يمكن تعديله بعد ذلك.\nمتابعة؟";

        protected override string ExportSubtitle() =>
            $"رقم الجرد: {DocumentNumber}  |  المستودع: {SelectedWarehouse?.Name ?? "-"}  |  التاريخ: {(DocDate ?? DateTime.Today):yyyy/MM/dd}  |  الحالة: {StatusText}";

        protected override (List<Helpers.ExportColumn> Columns, List<IReadOnlyList<string>> Rows, IReadOnlyList<string>? Summary) BuildExportTable()
        {
            var cols = new List<Helpers.ExportColumn>
            {
                new() { Header = "م", Weight = 0.5 },
                new() { Header = "الصنف", Weight = 2.2 },
                new() { Header = "الوحدة", Weight = 0.9 },
                new() { Header = "الرصيد الدفتري", IsNumeric = true, Weight = 1.1 },
                new() { Header = "الكمية الفعلية", IsNumeric = true, Weight = 1.1 },
                new() { Header = "الفرق", IsNumeric = true, Weight = 1.0 },
                new() { Header = "ملاحظات", Weight = 1.4 }
            };
            var list = Rows.Where(r => r.SelectedOption != null).Select((r, i) => (IReadOnlyList<string>)new[]
            {
                (i + 1).ToString(), r.ItemName, r.UnitName,
                r.CurrentQuantity.ToString("N2"), r.ActualQuantity.ToString("N2"), r.Difference.ToString("N2"),
                r.Notes ?? string.Empty
            }).ToList();
            var sum = new[]
            {
                "", "الإجمالي", "",
                Rows.Sum(r => r.CurrentQuantity).ToString("N2"),
                Rows.Sum(r => r.ActualQuantity).ToString("N2"),
                Rows.Sum(r => r.Difference).ToString("N2"), ""
            };
            return (cols, list, sum);
        }
    }
}
