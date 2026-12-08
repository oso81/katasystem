using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Settings_VM
{
    public class AuditLogRow
    {
        public int RowNumber { get; set; }
        public DateTime Timestamp { get; set; }
        public string Username { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string ScreenName { get; set; } = string.Empty;
        public string ActionType { get; set; } = string.Empty;
        public string DocumentNumber { get; set; } = string.Empty;
        public string Details { get; set; } = string.Empty;
        public string MachineName { get; set; } = "-";   // لا يُسجَّل اسم الجهاز حالياً
    }

    /// <summary>سجل العمليات والرقابة: قراءة فقط مع فلترة وترقيم صفحات وتصدير CSV.</summary>
    public partial class UC_Audit_Log_VM : ObservableObject
    {
        private const string All = "الكل";
        private const int PageSize = 50;
        private readonly IAuditQueryService _svc;
        private readonly IMessageService _msg;
        private bool _ready;
        private int _total;

        private static readonly (string Key, string Name)[] ModuleNames =
        {
            ("Purchases", "المشتريات"), ("Warehouse", "المستودعات"), ("Sales", "المبيعات"), ("Accounting", "المحاسبة"),
            ("Settings", "الإعدادات"), ("Database", "قاعدة البيانات"), ("Backup", "النسخ الاحتياطي")
        };
        private static readonly (AuditAction A, string Name)[] ActionNames =
        {
            (AuditAction.Create, "إضافة"), (AuditAction.Update, "تعديل"), (AuditAction.Delete, "حذف"), (AuditAction.Post, "ترحيل"), (AuditAction.Print, "طباعة"),
            (AuditAction.Login, "دخول"), (AuditAction.Logout, "خروج"), (AuditAction.Backup, "نسخ احتياطي"), (AuditAction.Restore, "استعادة"), (AuditAction.LoginFailed, "دخول فاشل")
        };
        private static readonly Dictionary<string, string> ScreenNames = new()
        {
            ["Purchases.AddSupplier"] = "إضافة مورد", ["Purchases.SuppliersManagement"] = "إدارة الموردين", ["Purchases.PurchaseInvoice"] = "فاتورة الشراء", ["Purchases.PurchaseReturn"] = "مرتجع الشراء",
            ["Warehouse.Warehouses"] = "المستودعات", ["Warehouse.ItemCard"] = "بطاقة الصنف", ["Warehouse.ItemsManagement"] = "إدارة الأصناف", ["Warehouse.StockBalance"] = "أرصدة المخزون",
            ["Warehouse.InventoryCount"] = "جرد المخزون", ["Warehouse.StockTransfer"] = "تحويل مخزني",
            ["Sales.AddCustomer"] = "إضافة عميل", ["Sales.CustomersManagement"] = "إدارة العملاء", ["Sales.SalesInvoice"] = "فاتورة البيع", ["Sales.QuickSale"] = "بيع سريع", ["Sales.SalesReturn"] = "مرتجع البيع",
            ["Accounting.ChartOfAccounts"] = "دليل الحسابات", ["Accounting.JournalEntry"] = "قيد اليومية", ["Accounting.PaymentVoucher"] = "سندات القبض والصرف", ["Accounting.JournalPosting"] = "ترحيل القيود",
            ["Accounting.FinancialReports"] = "التقارير المالية",
            ["Settings.General"] = "الإعدادات العامة", ["Settings.UsersPermissions"] = "المستخدمون والصلاحيات", ["Settings.AuditLog"] = "سجل العمليات",
            ["Backup.BackupRestore"] = "النسخ والاستعادة"
        };

        public UC_Audit_Log_VM(IAuditQueryService svc, IMessageService msg)
        {
            _svc = svc; _msg = msg;
            Modules = new ObservableCollection<string>(new[] { All }.Concat(ModuleNames.Select(m => m.Name)));
            ActionTypes = new ObservableCollection<string>(new[] { All }.Concat(ActionNames.Select(a => a.Name)));
            _selectedModule = All; _selectedActionType = All;
            _fromDate = DateTime.Today.AddDays(-7); _toDate = DateTime.Today;
            LoadAuditLogCommand = new AsyncRelayCommand(() => { PageNumber = 1; return LoadAsync(); });
            NextPageCommand = new AsyncRelayCommand(async () => { if (PageNumber * PageSize < _total) { PageNumber++; await LoadAsync(); } });
            PreviousPageCommand = new AsyncRelayCommand(async () => { if (PageNumber > 1) { PageNumber--; await LoadAsync(); } });
            ExportAuditLogCommand = new AsyncRelayCommand(ExportAsync);
            _ = InitAsync();
        }

        public ObservableCollection<AuditLogRow> AuditLogs { get; } = new();
        public ObservableCollection<UserListItem> Users { get; } = new();
        public ObservableCollection<string> Modules { get; }
        public ObservableCollection<string> ActionTypes { get; }
        public IAsyncRelayCommand LoadAuditLogCommand { get; }
        public IAsyncRelayCommand NextPageCommand { get; }
        public IAsyncRelayCommand PreviousPageCommand { get; }
        public IAsyncRelayCommand ExportAuditLogCommand { get; }

        [ObservableProperty] private AuditLogRow? _selectedAuditLog;
        [ObservableProperty] private UserListItem? _selectedUser;
        [ObservableProperty] private string _selectedModule;
        [ObservableProperty] private string _selectedActionType;
        [ObservableProperty] private DateTime? _fromDate;
        [ObservableProperty] private DateTime? _toDate;
        [ObservableProperty] private string _searchKeyword = string.Empty;
        [ObservableProperty] private int _totalEventsCount;
        [ObservableProperty] private int _sensitiveActionsCount;
        [ObservableProperty] private int _failedLoginsCount;
        [ObservableProperty] private int _pageNumber = 1;

        private async Task InitAsync()
        {
            try
            {
                Users.Add(new UserListItem { Id = 0, FullName = All });
                foreach (var u in await _svc.GetUsersAsync()) Users.Add(u);
                SelectedUser = Users[0];
                _ready = true;
                await LoadAsync();
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, "سجل العمليات", MessageType.Warning); }
            catch (Exception ex) { _msg.Show("تعذر تحميل سجل العمليات.", "سجل العمليات", MessageType.Error, details: ex.GetBaseException().Message); }
        }

        private AuditQuery BuildQuery() => new()
        {
            From = FromDate, To = ToDate,
            UserId = SelectedUser == null || SelectedUser.Id == 0 ? null : SelectedUser.Id,
            Module = ModuleNames.FirstOrDefault(m => m.Name == SelectedModule).Key,
            Action = ActionNames.Where(a => a.Name == SelectedActionType).Select(a => (AuditAction?)a.A).FirstOrDefault(),
            Keyword = SearchKeyword, Page = PageNumber, PageSize = PageSize
        };

        private static string Doc(AuditRow r)
        {
            if (!string.IsNullOrWhiteSpace(r.NewValues) && r.NewValues!.TrimStart().StartsWith("{"))
            {
                try
                {
                    using var d = JsonDocument.Parse(r.NewValues);
                    if (d.RootElement.TryGetProperty("DocumentNumber", out var n) && n.ValueKind == JsonValueKind.String) return n.GetString() ?? string.Empty;
                }
                catch { /* JSON مقتطع: نتجاهله */ }
            }
            return r.EntityId;
        }

        private static AuditLogRow ToRow(AuditRow r, int n) => new()
        {
            RowNumber = n, Timestamp = r.Timestamp, Username = r.UserName, FullName = r.UserName,
            ScreenName = ScreenNames.TryGetValue(r.ScreenKey, out var s) ? s : r.ScreenKey,
            ActionType = ActionNames.FirstOrDefault(a => a.A == r.Action).Name ?? r.Action.ToString(),
            DocumentNumber = Doc(r),
            Details = string.IsNullOrWhiteSpace(r.Notes) ? r.EntityName : $"{r.EntityName}: {r.Notes}"
        };

        private async Task LoadAsync()
        {
            if (!_ready) return;
            try
            {
                if (FromDate != null && ToDate != null && FromDate > ToDate) { _msg.Show("تاريخ البداية بعد تاريخ النهاية.", "سجل العمليات", MessageType.Warning); return; }
                var page = await _svc.QueryAsync(BuildQuery());
                _total = page.Total; TotalEventsCount = page.Total; SensitiveActionsCount = page.SensitiveCount; FailedLoginsCount = page.FailedLogins;
                AuditLogs.Clear();
                var start = (PageNumber - 1) * PageSize;
                for (int i = 0; i < page.Rows.Count; i++) AuditLogs.Add(ToRow(page.Rows[i], start + i + 1));
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, "سجل العمليات", MessageType.Warning); }
            catch (Exception ex) { _msg.Show("تعذر تحميل سجل العمليات.", "سجل العمليات", MessageType.Error, details: ex.GetBaseException().Message); }
        }

        private async Task ExportAsync()
        {
            try
            {
                var rows = await _svc.ExportAsync(BuildQuery(), 20000);
                if (rows.Count == 0) { _msg.Show("لا توجد عمليات للتصدير بهذه الفلاتر.", "سجل العمليات", MessageType.Warning); return; }
                var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "CSV|*.csv", FileName = $"audit-log-{DateTime.Now:yyyyMMdd-HHmm}.csv" };
                if (dlg.ShowDialog() != true) return;
                static string Q(string? v) { var t = v ?? string.Empty; if (t.Length > 0 && "=+-@\t\r".IndexOf(t[0]) >= 0) t = "'" + t; return "\"" + t.Replace("\"", "\"\"") + "\""; }
                var sb = new StringBuilder();
                sb.AppendLine("التاريخ,المستخدم,الشاشة,العملية,المستند,التفاصيل");
                int n = 0;
                foreach (var r in rows) { var x = ToRow(r, ++n); sb.AppendLine(string.Join(",", Q(x.Timestamp.ToString("yyyy-MM-dd HH:mm:ss")), Q(x.Username), Q(x.ScreenName), Q(x.ActionType), Q(x.DocumentNumber), Q(x.Details))); }
                await File.WriteAllTextAsync(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
                _msg.Show($"تم تصدير {rows.Count} عملية.", "سجل العمليات", MessageType.Success);
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, "سجل العمليات", MessageType.Warning); }
            catch (Exception ex) { _msg.Show("تعذر التصدير.", "سجل العمليات", MessageType.Error, details: ex.GetBaseException().Message); }
        }
    }
}
