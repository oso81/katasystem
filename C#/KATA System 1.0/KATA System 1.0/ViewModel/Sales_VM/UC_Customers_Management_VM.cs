using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Helpers;
using KATASystem_1_0.Views.Services;
using Microsoft.Extensions.DependencyInjection;

namespace KATASystem_1_0.ViewModel.Sales_VM
{
    public class CustomerInvoiceRow
    {
        public string Number { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public decimal Total { get; set; }
        public decimal Paid { get; set; }
        public decimal Remaining { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    /// <summary>سطر عميل في قائمة الإدارة. فواتير العميل تُقرأ تلقائياً عند توسيع السطر</summary>
    public partial class CustomerRow : ObservableObject
    {
        public int Id { get; set; }
        public int CustomerCode { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string? AccountNumber { get; set; }
        public string Status { get; set; } = "نشط";
        public string Notes { get; set; } = string.Empty;
        public decimal Balance { get; set; }
        public string BalanceText => Balance > 0 ? $"{AmountFormat.Format(Balance)} عليه" : Balance < 0 ? $"{AmountFormat.Format(-Balance)} له" : AmountFormat.Format(0m);
        [ObservableProperty] private bool _isSelected;
        [ObservableProperty] private bool _isExpanded;
        public ObservableCollection<CustomerInvoiceRow> Invoices { get; } = new();
    }

    /// <summary>إدارة العملاء: بحث وتصفية وفرز وحذف متعدد وتنقل بين السجلات وعرض فواتير العميل وتصدير PDF/Excel</summary>
    public partial class UC_Customers_Management_VM : ObservableObject
    {
        private readonly ICustomerService _customers;
        private readonly IMessageService _msg;
        private readonly IPartyLedgerService _ledger;
        private readonly ISalesService _sales;
        private readonly HashSet<int> _expandedLoaded = new();
        private Dictionary<int, decimal> _balances = new();
        private List<Customer> _all = new();

        public UC_Customers_Management_VM(ICustomerService customers, IMessageService msg, IPartyLedgerService ledger, ISalesService sales)
        {
            _customers = customers; _msg = msg; _ledger = ledger; _sales = sales;
            ClearSearchCommand = new RelayCommand(() => SearchText = string.Empty);
            ResetFiltersCommand = new RelayCommand(ResetFilters);
            SortByColumnCommand = new RelayCommand<string>(SortByColumn);
            NewCommand = new RelayCommand(OpenAddCard);
            EditCommand = new RelayCommand(OpenEditCard);
            DeleteCommand = new AsyncRelayCommand(DeleteAsync);
            PrintCommand = new AsyncRelayCommand(PrintListAsync);
            ExportCommand = new AsyncRelayCommand(ExportPdfAsync);
            ListCommand = new AsyncRelayCommand(ExportExcelAsync);
            FirstCommand = new RelayCommand(() => Go(0, absolute: true));
            LastCommand = new RelayCommand(() => Go(int.MaxValue, absolute: true));
            NextCommand = new RelayCommand(() => Go(1));
            PreviousCommand = new RelayCommand(() => Go(-1));
            SearchCommand = new RelayCommand(JumpToSearch);
            _ = LoadAsync(null);
            LiveData.Register(this, static vm => _ = vm.LoadAsync(vm.SelectedCustomer?.Id));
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

        public ObservableCollection<CustomerRow> Customers { get; } = new();

        [ObservableProperty] private CustomerRow? _selectedCustomer;

        [ObservableProperty] private bool _isAllCustomersSelected;
        partial void OnIsAllCustomersSelectedChanged(bool value) { foreach (var r in Customers) r.IsSelected = value; }

        private void Fail(Exception ex)
        {
            if (ex is ValidationException) _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else _msg.Show("حدث خطأ غير متوقع.", "إدارة العملاء", MessageType.Error, details: ex.GetBaseException().Message);
        }

        private async Task LoadAsync(int? selectId)
        {
            try
            {
                _all = await _customers.GetAllAsync();
                _balances = await _ledger.GetBalancesAsync(PartyKind.Customer);
                ApplyFilter();
                if (selectId != null) SelectedCustomer = Customers.FirstOrDefault(r => r.Id == selectId);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void ApplyFilter()
        {
            var q = (SearchText ?? string.Empty).Trim();
            IEnumerable<Customer> rows = _all;

            if (SelectedStatusFilter == "نشط") rows = rows.Where(c => c.IsActive);
            else if (SelectedStatusFilter == "متوقف") rows = rows.Where(c => !c.IsActive);

            if (q.Length > 0)
                rows = rows.Where(c =>
                    c.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    c.Phone.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    (c.Mobile != null && c.Mobile.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                    c.Address.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    c.Id.ToString().Contains(q));

            rows = SelectedSortOption switch
            {
                "CodeAsc" => rows.OrderBy(c => c.Id),
                "CodeDesc" => rows.OrderByDescending(c => c.Id),
                "NameAsc" => rows.OrderBy(c => c.Name),
                "NameDesc" => rows.OrderByDescending(c => c.Name),
                "AccountAsc" => rows.OrderBy(c => c.Account != null ? c.Account.AccountNumber : string.Empty),
                _ => rows.OrderBy(c => c.Id)
            };

            _expandedLoaded.Clear();
            Customers.Clear();
            foreach (var c in rows)
            {
                var row = new CustomerRow
                {
                    Id = c.Id, CustomerCode = c.Id, CustomerName = c.Name, Phone = c.Phone,
                    AccountNumber = c.Account?.AccountNumber,
                    Status = c.IsActive ? "نشط" : "متوقف", Notes = c.Notes ?? string.Empty,
                    Balance = _balances.TryGetValue(c.Id, out var bal) ? bal : 0m
                };
                row.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(CustomerRow.IsExpanded) && row.IsExpanded && _expandedLoaded.Add(row.Id))
                        _ = LoadInvoicesForAsync(row);
                };
                Customers.Add(row);
            }
        }

        private async Task LoadInvoicesForAsync(CustomerRow row)
        {
            try
            {
                var list = await _sales.GetInvoicesAsync(new SalesFilter { CustomerId = row.Id });
                row.Invoices.Clear();
                foreach (var inv in list)
                {
                    row.Invoices.Add(new CustomerInvoiceRow
                    {
                        Number = inv.DocumentNumber, Date = inv.DocumentDate,
                        Total = inv.NetTotal, Paid = inv.PaidAmount, Remaining = inv.RemainingAmount,
                        Status = PurchaseLabels.Status(inv.Status)
                    });
                }
            }
            catch { _expandedLoaded.Remove(row.Id); }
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
                "CustomerCode" => SelectedSortOption == "CodeAsc" ? "CodeDesc" : "CodeAsc",
                "CustomerName" => SelectedSortOption == "NameAsc" ? "NameDesc" : "NameAsc",
                "AccountNumber" => "AccountAsc",
                "Status" => SelectedSortOption,
                _ => SelectedSortOption
            };
        }

        // ===== فتح بطاقة العميل =====
        // البطاقة تُفتح في نافذتها الخاصة وتبقى شاشة الإدارة كما هي
        private void OpenAddCard()
        {
            try
            {
                MainViewModel.OpenCardWindow("AddCustomer", "Sales", "إضافة عميل",
                    () => App.Services.GetRequiredService<UC_Add_Customer_VM>());
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void OpenEditCard()
        {
            var row = SelectedCustomer ?? Customers.FirstOrDefault(r => r.IsSelected);
            if (row == null) { _msg.Show("اختر عميلاً من القائمة أولاً.", "إدارة العملاء", MessageType.Warning); return; }
            try
            {
                int id = row.Id;
                MainViewModel.OpenCardWindow($"EditCustomer:{id}", "Sales", "تعديل عميل", () =>
                {
                    var card = App.Services.GetRequiredService<UC_Add_Customer_VM>();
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
                var rows = Customers.Where(r => r.IsSelected).ToList();
                if (rows.Count == 0 && SelectedCustomer != null) rows.Add(SelectedCustomer);
                if (rows.Count == 0) { _msg.Show("حدد عميلاً واحداً على الأقل للحذف.", "إدارة العملاء", MessageType.Warning); return; }
                var answer = _msg.Show($"سيتم حذف {rows.Count} عميل. هل أنت متأكد؟", "تأكيد الحذف", MessageType.Question, MessageBoxButtons.YesNo);
                if (answer != DialogResult.Yes) return;
                var blocked = new List<string>();
                foreach (var r in rows)
                {
                    try { await _customers.DeleteAsync(r.Id); }
                    catch (ValidationException vex) { blocked.Add($"{r.CustomerName}: {vex.Message}"); }
                }
                await LoadAsync(null);
                if (blocked.Count > 0) _msg.Show(string.Join("\n", blocked), "تعذر حذف بعض العملاء", MessageType.Warning);
            }
            catch (Exception ex) { Fail(ex); }
        }

        // ===== التنقل بين السجلات =====
        private void Go(int delta, bool absolute = false)
        {
            if (Customers.Count == 0) return;
            var idx = SelectedCustomer == null ? -1 : Customers.IndexOf(SelectedCustomer);
            var next = absolute ? delta : idx + delta;
            if (next < 0) next = 0;
            if (next >= Customers.Count) next = Customers.Count - 1;
            SelectedCustomer = Customers[next];
        }

        private void JumpToSearch()
        {
            var q = (SearchText ?? string.Empty).Trim();
            if (q.Length == 0) return;
            SelectedCustomer = Customers.FirstOrDefault(r =>
                r.CustomerName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.Phone.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.CustomerCode.ToString().Contains(q));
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
                new() { Header = "اسم العميل", Weight = 2.0 },
                new() { Header = "الهاتف", Weight = 1.2 },
                new() { Header = "رقم الحساب", Weight = 1.0 },
                new() { Header = "الحالة", Weight = 0.8 },
                new() { Header = "الرصيد", IsNumeric = true, Weight = 1.2 },
                new() { Header = "ملاحظات", Weight = 1.5 }
            };
            var rows = Customers.Select((c, i) => (IReadOnlyList<string>)new[]
            {
                (i + 1).ToString(), c.CustomerName, c.Phone, c.AccountNumber ?? "-", c.Status, c.Balance.ToAmountString(), c.Notes
            }).ToList();
            var sum = new[] { "", $"الإجمالي ({Customers.Count} عميل)", "", "", "", Customers.Sum(c => c.Balance).ToAmountString(), "" };
            return (cols, rows, sum);
        }

        private async Task PrintListAsync()
        {
            try
            {
                if (Customers.Count == 0) { _msg.Show("لا توجد بيانات عملاء للطباعة.", "إدارة العملاء", MessageType.Information); return; }
                var (cols, rows, sum) = BuildExportData();
                ReportExporter.PrintReport(await GetCompanySafeAsync(), "قائمة العملاء", $"عدد العملاء: {Customers.Count}", cols, rows, sum);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportPdfAsync()
        {
            try
            {
                if (Customers.Count == 0) { _msg.Show("لا توجد بيانات عملاء للتصدير.", "إدارة العملاء", MessageType.Information); return; }
                var (cols, rows, sum) = BuildExportData();
                var path = ReportExporter.ExportToPdfFile(await GetCompanySafeAsync(), "قائمة العملاء", "Customers", $"عدد العملاء: {Customers.Count}", cols, rows, sum);
                if (path != null) _msg.Show($"تم تصدير قائمة العملاء إلى PDF:\n{path}", "إدارة العملاء", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportExcelAsync()
        {
            try
            {
                if (Customers.Count == 0) { _msg.Show("لا توجد بيانات عملاء للتصدير.", "إدارة العملاء", MessageType.Information); return; }
                var (cols, rows, sum) = BuildExportData();
                var path = ReportExporter.ExportToExcel("قائمة العملاء", "Customers", cols, rows, sum, $"عدد العملاء: {Customers.Count}", await GetCompanySafeAsync());
                if (path != null) _msg.Show($"تم تصدير قائمة العملاء إلى Excel:\n{path}", "إدارة العملاء", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }
    }
}
