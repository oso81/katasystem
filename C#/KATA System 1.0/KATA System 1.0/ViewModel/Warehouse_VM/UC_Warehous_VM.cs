using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Helpers;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Warehouse_VM
{
    public partial class WarehouseRow : ObservableObject
    {
        public int Id { get; init; }
        public int RowNumber { get; set; }
        public string WarehouseName { get; init; } = string.Empty;
        public string? ManagerName { get; init; }
        public string? PhoneNumber { get; init; }
        public string? Location { get; init; }
        public string WarehouseCode { get; init; } = string.Empty;
        public string? Notes { get; init; }
        public bool IsDefault { get; init; }
        [ObservableProperty] private bool _isSelected;
    }

    public partial class UC_Warehous_VM : ObservableObject
    {
        private readonly IWarehouseService _warehouses;
        private readonly IMessageService _msg;
        private List<Warehouse> _all = new();
        private int _currentId;   // 0 = مستودع جديد

        public UC_Warehous_VM(IWarehouseService warehouses, IMessageService msg)
        {
            _warehouses = warehouses; _msg = msg;
            AddWarehouseCommand = new AsyncRelayCommand(AddAsync);
            NewCommand = new RelayCommand(New);
            SaveCommand = new AsyncRelayCommand(SaveAsync);
            DeleteCommand = new AsyncRelayCommand(DeleteAsync);
            FirstCommand = new RelayCommand(() => Go(0, absolute: true));
            LastCommand = new RelayCommand(() => Go(int.MaxValue, absolute: true));
            NextCommand = new RelayCommand(() => Go(1));
            PreviousCommand = new RelayCommand(() => Go(-1));
            SearchCommand = new RelayCommand(JumpToSearch);
            PrintCommand = new AsyncRelayCommand(PrintListAsync);
            ExportCommand = new AsyncRelayCommand(ExportPdfAsync);
            ListCommand = new AsyncRelayCommand(ExportExcelAsync);
            _ = LoadAsync(null);
        }

        // ===== أوامر شريط الأدوات الموحد =====
        public IRelayCommand NewCommand { get; }
        public IAsyncRelayCommand SaveCommand { get; }
        public IAsyncRelayCommand DeleteCommand { get; }
        public IRelayCommand FirstCommand { get; }
        public IRelayCommand LastCommand { get; }
        public IRelayCommand NextCommand { get; }
        public IRelayCommand PreviousCommand { get; }
        public IRelayCommand SearchCommand { get; }
        public System.Windows.Input.ICommand? EditCommand => null;
        public IAsyncRelayCommand PrintCommand { get; }
        public IAsyncRelayCommand ExportCommand { get; }
        public IAsyncRelayCommand ListCommand { get; }
        [ObservableProperty] private string _searchText = string.Empty;

        public IAsyncRelayCommand AddWarehouseCommand { get; }

        // ===== نموذج المستودع =====
        [ObservableProperty] private string _warehouseName = string.Empty;
        [ObservableProperty] private string? _phoneNumber;
        [ObservableProperty] private string? _location;
        [ObservableProperty] private string? _managerName;
        [ObservableProperty] private string _warehouseCode = string.Empty;
        [ObservableProperty] private string? _selectedWarehouseCode;
        [ObservableProperty] private bool _isDefaultWarehouse;
        [ObservableProperty] private string? _notes;

        public ObservableCollection<string> WarehouseCodes { get; } = new();
        public ObservableCollection<WarehouseRow> Warehouses { get; } = new();

        [ObservableProperty] private WarehouseRow? _selectedWarehouse;
        partial void OnSelectedWarehouseChanged(WarehouseRow? value) { if (value != null) LoadIntoForm(value.Id); }

        [ObservableProperty] private bool _isAllWarehousesSelected;
        partial void OnIsAllWarehousesSelectedChanged(bool value) { foreach (var r in Warehouses) r.IsSelected = value; }

        private void Fail(Exception ex)
        {
            if (ex is ValidationException) _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else _msg.Show("حدث خطأ غير متوقع.", "المستودعات", MessageType.Error, details: ex.GetBaseException().Message);
        }

        private async Task LoadAsync(int? selectId)
        {
            try
            {
                _all = await _warehouses.GetAllAsync();
                Warehouses.Clear();
                WarehouseCodes.Clear();
                var n = 1;
                foreach (var w in _all)
                {
                    Warehouses.Add(new WarehouseRow
                    {
                        Id = w.Id, RowNumber = n++, WarehouseName = w.Name, ManagerName = w.ManagerName,
                        PhoneNumber = w.Phone, Location = w.Location, WarehouseCode = w.Code, Notes = w.Notes, IsDefault = w.IsDefault
                    });
                    WarehouseCodes.Add(w.Code);
                }
                if (selectId != null) SelectedWarehouse = Warehouses.FirstOrDefault(r => r.Id == selectId);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void LoadIntoForm(int id)
        {
            var w = _all.FirstOrDefault(x => x.Id == id);
            if (w == null) return;
            _currentId = w.Id;
            WarehouseName = w.Name;
            PhoneNumber = w.Phone;
            Location = w.Location;
            ManagerName = w.ManagerName;
            WarehouseCode = w.Code;
            SelectedWarehouseCode = w.Code;
            IsDefaultWarehouse = w.IsDefault;
            Notes = w.Notes;
        }

        private void New()
        {
            _currentId = 0;
            WarehouseName = string.Empty;
            PhoneNumber = null;
            Location = null;
            ManagerName = null;
            WarehouseCode = string.Empty;
            SelectedWarehouseCode = null;
            IsDefaultWarehouse = false;
            Notes = null;
            SelectedWarehouse = null;
        }

        private Warehouse BuildInput() => new()
        {
            Id = _currentId,
            Code = WarehouseCode,
            Name = WarehouseName,
            Phone = PhoneNumber,
            Location = Location,
            ManagerName = ManagerName,
            IsDefault = IsDefaultWarehouse,
            Notes = Notes,
            IsActive = true
        };

        private async Task AddAsync()
        {
            try
            {
                var input = BuildInput();
                input.Id = 0;
                var id = await _warehouses.SaveAsync(input);
                await LoadAsync(id);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task SaveAsync()
        {
            try
            {
                if (_currentId == 0) { _msg.Show("اختر مستودعاً من الجدول لتعديله، أو استخدم زر الإضافة.", "المستودعات", MessageType.Warning); return; }
                var id = await _warehouses.SaveAsync(BuildInput());
                await LoadAsync(id);
                _msg.Show("تم حفظ المستودع.", "المستودعات", MessageType.Information);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task DeleteAsync()
        {
            try
            {
                var rows = Warehouses.Where(r => r.IsSelected).ToList();
                if (rows.Count == 0 && SelectedWarehouse != null) rows.Add(SelectedWarehouse);
                if (rows.Count == 0) { _msg.Show("حدد مستودعاً واحداً على الأقل للحذف.", "المستودعات", MessageType.Warning); return; }
                var answer = _msg.Show($"سيتم حذف {rows.Count} مستودع. هل أنت متأكد؟", "تأكيد الحذف", MessageType.Question, MessageBoxButtons.YesNo);
                if (answer != DialogResult.Yes) return;
                var blocked = new List<string>();
                foreach (var r in rows)
                {
                    try { await _warehouses.DeleteAsync(r.Id); }
                    catch (ValidationException vex) { blocked.Add($"{r.WarehouseName}: {vex.Message}"); }
                }
                if (_currentId != 0 && rows.Any(r => r.Id == _currentId)) New();
                await LoadAsync(null);
                if (blocked.Count > 0) _msg.Show(string.Join("\n", blocked), "تعذر حذف بعض المستودعات", MessageType.Warning);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void Go(int delta, bool absolute = false)
        {
            if (Warehouses.Count == 0) return;
            var idx = SelectedWarehouse == null ? -1 : Warehouses.IndexOf(SelectedWarehouse);
            var next = absolute ? delta : idx + delta;
            if (next < 0) next = 0;
            if (next >= Warehouses.Count) next = Warehouses.Count - 1;
            SelectedWarehouse = Warehouses[next];
        }

        private void JumpToSearch()
        {
            var q = (SearchText ?? string.Empty).Trim();
            if (q.Length == 0) return;
            SelectedWarehouse = Warehouses.FirstOrDefault(r =>
                r.WarehouseName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.WarehouseCode.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        private static async Task<CompanySetting?> GetCompanySafeAsync()
        {
            if (App.Services?.GetService(typeof(ISettingsService)) is ISettingsService st)
                try { return await st.GetCompanyAsync(); } catch { }
            return null;
        }

        private (List<ExportColumn> Cols, List<IReadOnlyList<string>> Rows) BuildExportData()
        {
            var cols = new List<ExportColumn>
            {
                new() { Header = "م", Weight = 0.5 },
                new() { Header = "الكود", Weight = 0.9 },
                new() { Header = "اسم المستودع", Weight = 1.8 },
                new() { Header = "أمين المستودع", Weight = 1.3 },
                new() { Header = "الهاتف", Weight = 1.1 },
                new() { Header = "الموقع", Weight = 1.6 },
                new() { Header = "افتراضي", Weight = 0.7 }
            };
            var rows = Warehouses.Select(w => (IReadOnlyList<string>)new[]
            {
                w.RowNumber.ToString(), w.WarehouseCode, w.WarehouseName, w.ManagerName ?? "-", w.PhoneNumber ?? "-", w.Location ?? "-", w.IsDefault ? "نعم" : "لا"
            }).ToList();
            return (cols, rows);
        }

        private async Task PrintListAsync()
        {
            try
            {
                if (Warehouses.Count == 0) { _msg.Show("لا توجد مستودعات للطباعة.", "المستودعات", MessageType.Information); return; }
                var (cols, rows) = BuildExportData();
                ReportExporter.PrintReport(await GetCompanySafeAsync(), "قائمة المستودعات", $"عدد المستودعات: {Warehouses.Count}", cols, rows);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportPdfAsync()
        {
            try
            {
                if (Warehouses.Count == 0) { _msg.Show("لا توجد مستودعات للتصدير.", "المستودعات", MessageType.Information); return; }
                var (cols, rows) = BuildExportData();
                var path = ReportExporter.ExportToPdfFile(await GetCompanySafeAsync(), "قائمة المستودعات", "Warehouses", $"عدد المستودعات: {Warehouses.Count}", cols, rows);
                if (path != null) _msg.Show($"تم تصدير قائمة المستودعات إلى PDF:\n{path}", "المستودعات", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportExcelAsync()
        {
            try
            {
                if (Warehouses.Count == 0) { _msg.Show("لا توجد مستودعات للتصدير.", "المستودعات", MessageType.Information); return; }
                var (cols, rows) = BuildExportData();
                var path = ReportExporter.ExportToExcel("قائمة المستودعات", "Warehouses", cols, rows, null, $"عدد المستودعات: {Warehouses.Count}", await GetCompanySafeAsync());
                if (path != null) _msg.Show($"تم تصدير قائمة المستودعات إلى Excel:\n{path}", "المستودعات", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }
    }
}
