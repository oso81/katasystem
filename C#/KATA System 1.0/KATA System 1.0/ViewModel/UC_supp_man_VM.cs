using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Helpers;
using KATASystem_1_0.Views.Services;
using Microsoft.Extensions.DependencyInjection;

namespace KATASystem_1_0.ViewModel
{
    public class SupplierInvoiceRow
    {
        public string Number { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public decimal Total { get; set; }
        public decimal Paid { get; set; }
        public decimal Remaining { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    /// <summary>سطر مورد في قائمة الإدارة. فواتير المورد تُقرأ عند توسيع السطر</summary>
    public partial class SupplierRow : ObservableObject
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Mobile { get; set; } = string.Empty;
        public string? AccountNumber { get; set; }
        public string Address { get; set; } = string.Empty;
        public string Status { get; set; } = "نشط";
        public string Notes { get; set; } = string.Empty;
        public decimal Balance { get; set; }
        public string BalanceText => Balance > 0 ? $"{AmountFormat.Format(Balance)} له" : Balance < 0 ? $"{AmountFormat.Format(-Balance)} عليه" : AmountFormat.Format(0m);
        [ObservableProperty] private bool _isSelected;
        [ObservableProperty] private bool _isExpanded;
        public ObservableCollection<SupplierInvoiceRow> Invoices { get; } = new();
    }

    /// <summary>إدارة الموردين: بحث وتصفية وفرز وحذف متعدد وتنقل بين السجلات وفتح البطاقة للإضافة/التعديل</summary>
    public partial class UC_supp_man_VM : ObservableObject
    {
        private readonly ISupplierService _suppliers;
        private readonly IMessageService _msg;
        private readonly IPurchaseService _purchases;
        private readonly HashSet<int> _expanded = new();
        private readonly IPartyLedgerService _ledger;
        private Dictionary<int, decimal> _balances = new();
        private List<Supplier> _all = new();

        public UC_supp_man_VM(ISupplierService suppliers, IMessageService msg, IPurchaseService purchases, IPartyLedgerService ledger)
        { _ledger = ledger;
            _suppliers = suppliers; _msg = msg; _purchases = purchases;
            ClearSearchCommand = new RelayCommand(() => SearchText = string.Empty);
            ResetFiltersCommand = new RelayCommand(ResetFilters);
            SortByColumnCommand = new RelayCommand<string>(SortByColumn);
            NewCommand = new RelayCommand(OpenAddCard);
            EditCommand = new RelayCommand(OpenEditCard);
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
            LiveData.Register(this, static vm => _ = vm.LoadAsync(vm.SelectedSuppliers?.Id));
        }

        // ===== أوامر شريط الأدوات الموحد =====
        public IRelayCommand NewCommand { get; }
        public System.Windows.Input.ICommand? SaveCommand => null;
        public IRelayCommand EditCommand { get; }
        public IAsyncRelayCommand DeleteCommand { get; }
        public IAsyncRelayCommand PrintCommand { get; }
        public IAsyncRelayCommand ExportCommand { get; }
        public IAsyncRelayCommand ListCommand { get; }
        public IRelayCommand FirstCommand { get; }
        public IRelayCommand LastCommand { get; }
        public IRelayCommand NextCommand { get; }
        public IRelayCommand PreviousCommand { get; }
        public IRelayCommand SearchCommand { get; }

        // ===== البحث والتصفية والفرز =====
        [ObservableProperty] private string _searchText = string.Empty;
        partial void OnSearchTextChanged(string value) => ApplyFilter();

        [ObservableProperty] private string _selectedStatusFilter = "All";
        partial void OnSelectedStatusFilterChanged(string value) => ApplyFilter();

        [ObservableProperty] private string _selectedSortOption = "Default";
        partial void OnSelectedSortOptionChanged(string value) => ApplyFilter();

        public IRelayCommand ClearSearchCommand { get; }
        public IRelayCommand ResetFiltersCommand { get; }
        public IRelayCommand<string> SortByColumnCommand { get; }

        public ObservableCollection<SupplierRow> Suppliers { get; } = new();

        [ObservableProperty] private SupplierRow? _selectedSuppliers;

        [ObservableProperty] private bool _isAllSuppliersSelected;
        partial void OnIsAllSuppliersSelectedChanged(bool value) { foreach (var r in Suppliers) r.IsSelected = value; }

        private void Fail(Exception ex)
        {
            if (ex is ValidationException) _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else _msg.Show("حدث خطأ غير متوقع.", "إدارة الموردين", MessageType.Error, details: ex.GetBaseException().Message);
        }

        private async Task LoadAsync(int? selectId)
        {
            try
            {
                _all = await _suppliers.GetAllAsync();
                _balances = await _ledger.GetBalancesAsync(PartyKind.Supplier);
                ApplyFilter();
                if (selectId != null) SelectedSuppliers = Suppliers.FirstOrDefault(r => r.Id == selectId);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void ApplyFilter()
        {
            var q = (SearchText ?? string.Empty).Trim();
            IEnumerable<Supplier> rows = _all;

            if (SelectedStatusFilter == "نشط") rows = rows.Where(s => s.IsActive);
            else if (SelectedStatusFilter == "متوقف") rows = rows.Where(s => !s.IsActive);

            if (q.Length > 0)
                rows = rows.Where(s =>
                    s.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    s.Phone.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    s.Mobile.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    s.Address.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    s.Id.ToString().Contains(q));

            rows = SelectedSortOption switch
            {
                "IdAsc" => rows.OrderBy(s => s.Id),
                "IdDesc" => rows.OrderByDescending(s => s.Id),
                "NameAsc" => rows.OrderBy(s => s.Name),
                "NameDesc" => rows.OrderByDescending(s => s.Name),
                _ => rows.OrderBy(s => s.Id)
            };

            Suppliers.Clear();
            foreach (var s in rows)
            {
                var row = new SupplierRow
                {
                    Id = s.Id, Name = s.Name, Phone = s.Phone, Mobile = s.Mobile,
                    AccountNumber = s.Account?.AccountNumber, Address = s.Address,
                    Status = s.IsActive ? "نشط" : "متوقف", Notes = s.Notes,
                    Balance = _balances.TryGetValue(s.Id, out var bal) ? bal : 0m
                };
                row.PropertyChanged += OnRowChanged;
                Suppliers.Add(row);
                if (_expanded.Contains(s.Id)) row.IsExpanded = true;   // يبقى السطر موسّعاً بعد التحديث
            }
        }

        private void OnRowChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(SupplierRow.IsExpanded) || sender is not SupplierRow row) return;
            if (row.IsExpanded) { _expanded.Add(row.Id); _ = LoadInvoicesAsync(row); }
            else _expanded.Remove(row.Id);
        }

        private async Task LoadInvoicesAsync(SupplierRow row)
        {
            try
            {
                var list = await _purchases.GetInvoicesAsync(new PurchaseFilter { SupplierId = row.Id });
                row.Invoices.Clear();
                foreach (var i in list.OrderByDescending(x => x.DocumentDate).ThenByDescending(x => x.Id))
                    row.Invoices.Add(new SupplierInvoiceRow
                    {
                        Number = i.DocumentNumber, Date = i.DocumentDate, Total = i.NetTotal, Paid = i.PaidAmount,
                        Remaining = i.RemainingAmount, Status = PurchaseLabels.Status(i.Status)
                    });
            }
            catch { /* لا صلاحية عرض المشتريات أو خطأ مؤقت: تبقى القائمة فارغة */ }
        }

        private void ResetFilters()
        {
            SearchText = string.Empty;
            SelectedStatusFilter = "All";
            SelectedSortOption = "Default";
        }

        private void SortByColumn(string? column)
        {
            SelectedSortOption = column switch
            {
                "Id" => SelectedSortOption == "IdAsc" ? "IdDesc" : "IdAsc",
                "Name" => SelectedSortOption == "NameAsc" ? "NameDesc" : "NameAsc",
                _ => SelectedSortOption
            };
        }

        // ===== فتح بطاقة المورد =====
        // البطاقة تُفتح في نافذتها الخاصة وتبقى شاشة الإدارة كما هي
        private void OpenAddCard()
        {
            try
            {
                MainViewModel.OpenCardWindow("AddSupplier", "Suppliers", "إضافة مورد",
                    () => App.Services.GetRequiredService<UC_ADD_Supplier_VM>());
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void OpenEditCard()
        {
            var row = SelectedSuppliers ?? Suppliers.FirstOrDefault(r => r.IsSelected);
            if (row == null) { _msg.Show("اختر مورداً من القائمة أولاً.", "إدارة الموردين", MessageType.Warning); return; }
            try
            {
                int id = row.Id;
                MainViewModel.OpenCardWindow($"EditSupplier:{id}", "Suppliers", "تعديل مورد", () =>
                {
                    var card = App.Services.GetRequiredService<UC_ADD_Supplier_VM>();
                    _ = card.LoadForEditAsync(id);
                    return card;
                });
            }
            catch (Exception ex) { Fail(ex); }
        }

        // ===== الحذف =====
        private async Task DeleteAsync()
        {
            try
            {
                var rows = Suppliers.Where(r => r.IsSelected).ToList();
                if (rows.Count == 0 && SelectedSuppliers != null) rows.Add(SelectedSuppliers);
                if (rows.Count == 0) { _msg.Show("حدد مورداً واحداً على الأقل للحذف.", "إدارة الموردين", MessageType.Warning); return; }
                var answer = _msg.Show($"سيتم حذف {rows.Count} مورد. هل أنت متأكد؟", "تأكيد الحذف", MessageType.Question, MessageBoxButtons.YesNo);
                if (answer != DialogResult.Yes) return;
                var blocked = new List<string>();
                foreach (var r in rows)
                {
                    try { await _suppliers.DeleteAsync(r.Id); }
                    catch (ValidationException vex) { blocked.Add($"{r.Name}: {vex.Message}"); }
                }
                await LoadAsync(null);
                if (blocked.Count > 0) _msg.Show(string.Join("\n", blocked), "تعذر حذف بعض الموردين", MessageType.Warning);
            }
            catch (Exception ex) { Fail(ex); }
        }

        // ===== التنقل بين السجلات =====
        private void Go(int delta, bool absolute = false)
        {
            if (Suppliers.Count == 0) return;
            var idx = SelectedSuppliers == null ? -1 : Suppliers.IndexOf(SelectedSuppliers);
            var next = absolute ? delta : idx + delta;
            if (next < 0) next = 0;
            if (next >= Suppliers.Count) next = Suppliers.Count - 1;
            SelectedSuppliers = Suppliers[next];
        }

        private void JumpToSearch()
        {
            var q = (SearchText ?? string.Empty).Trim();
            if (q.Length == 0) return;
            SelectedSuppliers = Suppliers.FirstOrDefault(r =>
                r.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.Phone.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.Id.ToString().Contains(q));
        }

        private static async Task<CompanySetting?> GetCompanySafeAsync()
        {
            if (App.Services?.GetService(typeof(ISettingsService)) is ISettingsService st)
                try { return await st.GetCompanyAsync(); } catch { }
            return null;
        }

        private (List<ExportColumn> Cols, List<IReadOnlyList<string>> Rows, IReadOnlyList<string> Summary) BuildExportData()
        {
            var cols = new List<ExportColumn>
            {
                new() { Header = "م", Weight = 0.5 },
                new() { Header = "اسم المورد", Weight = 2.0 },
                new() { Header = "الهاتف", Weight = 1.2 },
                new() { Header = "رقم الحساب", Weight = 1.0 },
                new() { Header = "الحالة", Weight = 0.8 },
                new() { Header = "الرصيد", IsNumeric = true, Weight = 1.2 },
                new() { Header = "ملاحظات", Weight = 1.5 }
            };
            var rows = Suppliers.Select((s, i) => (IReadOnlyList<string>)new[]
            {
                (i + 1).ToString(), s.Name, s.Phone, s.AccountNumber ?? "-", s.Status, s.Balance.ToAmountString(), s.Notes
            }).ToList();
            var sum = new[] { "", $"الإجمالي ({Suppliers.Count} مورد)", "", "", "", Suppliers.Sum(s => s.Balance).ToAmountString(), "" };
            return (cols, rows, sum);
        }

        private async Task PrintListAsync()
        {
            try
            {
                if (Suppliers.Count == 0) { _msg.Show("لا توجد بيانات موردين للطباعة.", "إدارة الموردين", MessageType.Information); return; }
                var (cols, rows, sum) = BuildExportData();
                ReportExporter.PrintReport(await GetCompanySafeAsync(), "قائمة الموردين", $"عدد الموردين: {Suppliers.Count}", cols, rows, sum);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportPdfAsync()
        {
            try
            {
                if (Suppliers.Count == 0) { _msg.Show("لا توجد بيانات موردين للتصدير.", "إدارة الموردين", MessageType.Information); return; }
                var (cols, rows, sum) = BuildExportData();
                var path = ReportExporter.ExportToPdfFile(await GetCompanySafeAsync(), "قائمة الموردين", "Suppliers", $"عدد الموردين: {Suppliers.Count}", cols, rows, sum);
                if (path != null) _msg.Show($"تم تصدير قائمة الموردين إلى PDF:\n{path}", "إدارة الموردين", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportExcelAsync()
        {
            try
            {
                if (Suppliers.Count == 0) { _msg.Show("لا توجد بيانات موردين للتصدير.", "إدارة الموردين", MessageType.Information); return; }
                var (cols, rows, sum) = BuildExportData();
                var path = ReportExporter.ExportToExcel("قائمة الموردين", "Suppliers", cols, rows, sum, $"عدد الموردين: {Suppliers.Count}", await GetCompanySafeAsync());
                if (path != null) _msg.Show($"تم تصدير قائمة الموردين إلى Excel:\n{path}", "إدارة الموردين", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }
    }
}
