using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Warehouse_VM
{
    /// <summary>تحويل بين مخزنين: الاعتماد يخرج من المصدر ويدخل للوجهة بتكلفة المصدر. لا قيد محاسبي.</summary>
    public partial class UC_Stock_Transfer_VM : StockDocBase
    {
        protected override string Title => "التحويل المخزني";

        public UC_Stock_Transfer_VM(IStockService svc, IMessageService msg) : base(svc, msg)
        {
            ApproveTransferCommand = new AsyncRelayCommand(ApproveCoreAsync);
            ViewJournalEntryCommand = new RelayCommand(() =>
                Msg.Show("التحويل بين المخازن لا ينشئ قيداً محاسبياً، لأن قيمة المخزون لا تتغير.", Title, MessageType.Information));
            _ = InitAsync();
            LiveData.Register(this, static vm => _ = vm.RefreshLookupsAsync());
        }

        public IAsyncRelayCommand ApproveTransferCommand { get; }
        public IRelayCommand ViewJournalEntryCommand { get; }
        public ObservableCollection<Warehouse> SourceWarehouses { get; } = new();
        public ObservableCollection<Warehouse> DestinationWarehouses { get; } = new();
        public ObservableCollection<StockDocRow> TransferItems => Rows;
        [ObservableProperty] private Warehouse? _selectedSourceWarehouse;
        [ObservableProperty] private Warehouse? _selectedDestinationWarehouse;
        [ObservableProperty] private StockDocRow? _selectedTransferItem;
        public DateTime? TransferDate { get => DocDate; set => DocDate = value; }
        protected override void DateAliasChanged() => OnPropertyChanged(nameof(TransferDate));

        private async Task RefreshLookupsAsync()
        {
            try
            {
                var s = SelectedSourceWarehouse?.Id; var d = SelectedDestinationWarehouse?.Id;
                await LoadLookupsAsync();
                SelectedSourceWarehouse = SourceWarehouses.FirstOrDefault(w => w.Id == s);
                SelectedDestinationWarehouse = DestinationWarehouses.FirstOrDefault(w => w.Id == d);
            }
            catch (Exception ex) { Fail(ex); }
        }

        protected override void ApplyLookups(StockLookups l)
        {
            SourceWarehouses.Clear(); DestinationWarehouses.Clear();
            foreach (var w in l.Warehouses) { SourceWarehouses.Add(w); DestinationWarehouses.Add(w); }
        }
        protected override Task<string> PeekNumberAsync() => Svc.PeekTransferNumberAsync();
        protected override Task<List<int>> GetIdsAsync() => Svc.GetTransferIdsAsync();
        protected override Task<StockDocView?> GetAsync(int id) => Svc.GetTransferAsync(id);
        protected override Task<StockDocView?> FindAsync(string number) => Svc.FindTransferAsync(number);
        protected override Task<StockSaveResult> SaveCoreAsync(StockDocDto dto, bool post) => Svc.SaveTransferAsync(dto, post);
        protected override Task DeleteCoreAsync(int id) => Svc.DeleteTransferDraftAsync(id);
        protected override StockDocDto BuildHeader() => new()
        {
            WarehouseId = SelectedSourceWarehouse?.Id ?? 0, ToWarehouseId = SelectedDestinationWarehouse?.Id ?? 0
        };
        protected override void ApplyHeader(StockDocView v)
        {
            SelectedSourceWarehouse = SourceWarehouses.FirstOrDefault(w => w.Id == v.WarehouseId);
            SelectedDestinationWarehouse = DestinationWarehouses.FirstOrDefault(w => w.Id == v.ToWarehouseId);
        }
        protected override void ResetHeader() { SelectedSourceWarehouse = null; SelectedDestinationWarehouse = null; }
        protected override string ApproveQuestion() =>
            $"سيتم اعتماد التحويل من «{SelectedSourceWarehouse?.Name}» إلى «{SelectedDestinationWarehouse?.Name}» وتحريك المخزون، ولا يمكن تعديله بعد ذلك.\nمتابعة؟";

        protected override string ExportSubtitle() =>
            $"رقم التحويل: {DocumentNumber}  |  من: {SelectedSourceWarehouse?.Name ?? "-"}  ←  إلى: {SelectedDestinationWarehouse?.Name ?? "-"}  |  التاريخ: {(DocDate ?? DateTime.Today):yyyy/MM/dd}  |  الحالة: {StatusText}";
    }
}
