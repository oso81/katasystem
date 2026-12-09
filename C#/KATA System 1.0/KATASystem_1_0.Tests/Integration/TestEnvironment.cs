using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0_Data.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace KATASystem_1_0.Tests.Integration
{
    /// <summary>
    /// بيئة اختبار معزولة تماماً تنشئ قاعدة بيانات مؤقتة على .\SQLEXPRESS وتطبق كل الـ Migrations
    /// ثم تحذفها تلقائياً عند الانتهاء — لا تمس قاعدة البيانات الإنتاجية kata إطلاقاً.
    /// </summary>
    internal sealed class TestEnvironment : IAsyncDisposable
    {
        public string DatabaseName { get; }
        public string ConnectionString { get; }
        public IDbContextFactory<DBContext> Factory { get; }

        public CurrentUser CurrentUser { get; }
        public PermissionService Permissions { get; }
        public AuditService Audit { get; }
        public SequenceService Sequences { get; }
        public SettingsService Settings { get; }
        public AuthService Auth { get; }
        public UserService Users { get; }
        public AccountService Accounts { get; }
        public CurrencyService Currencies { get; }
        public WarehouseService Warehouses { get; }
        public UnitService Units { get; }
        public ItemCategoryService Categories { get; }
        public ItemService Items { get; }
        public SupplierService Suppliers { get; }
        public CustomerService Customers { get; }
        public PurchaseService Purchases { get; }
        public PurchaseReturnService PurchaseReturns { get; }
        public SalesService Sales { get; }
        public SalesReturnService SalesReturns { get; }
        public StockService Stock { get; }
        public VoucherService Vouchers { get; }
        public JournalService Journals { get; }
        public PostingService Posting { get; }
        public PartyLedgerService PartyLedger { get; }
        public FinancialReportService FinancialReports { get; }
        public OperationalReportService OperationalReports { get; }

        private TestEnvironment(string dbName, string connStr)
        {
            DatabaseName = dbName;
            ConnectionString = connStr;
            var opts = new DbContextOptionsBuilder<DBContext>()
                .UseSqlServer(connStr)
                .Options;
            Factory = new SimpleFactory(opts);

            CurrentUser = new CurrentUser();
            Permissions = new PermissionService(Factory);
            Audit = new AuditService(Factory, CurrentUser);
            Sequences = new SequenceService(Factory);
            Settings = new SettingsService(Factory, Audit);
            Auth = new AuthService(Factory, Settings, Audit, CurrentUser, Permissions);
            Users = new UserService(Factory, Auth, Permissions, Audit, CurrentUser);
            Accounts = new AccountService(Factory, Permissions, Audit);
            Currencies = new CurrencyService(Factory, Permissions, Audit);
            Warehouses = new WarehouseService(Factory, Permissions, Audit);
            Units = new UnitService(Factory, Permissions, Audit);
            Categories = new ItemCategoryService(Factory, Permissions, Audit);
            Items = new ItemService(Factory, Permissions, Audit);
            Suppliers = new SupplierService(Factory, Permissions, Audit, Accounts);
            Customers = new CustomerService(Factory, Permissions, Audit, Accounts);
            Purchases = new PurchaseService(Factory, Permissions, Audit, Sequences, CurrentUser);
            PurchaseReturns = new PurchaseReturnService(Factory, Permissions, Audit, Sequences, CurrentUser);
            Sales = new SalesService(Factory, Permissions, Audit, Sequences, CurrentUser);
            SalesReturns = new SalesReturnService(Factory, Permissions, Audit, Sequences, CurrentUser);
            Stock = new StockService(Factory, Permissions, Audit, Sequences, CurrentUser);
            Vouchers = new VoucherService(Factory, Permissions, Audit, Sequences, CurrentUser);
            Journals = new JournalService(Factory, Permissions, Audit, Sequences, CurrentUser);
            Posting = new PostingService(Factory, Permissions, Purchases, PurchaseReturns, Sales, SalesReturns, Stock);
            PartyLedger = new PartyLedgerService(Factory, Permissions);
            FinancialReports = new FinancialReportService(Factory, Permissions);
            OperationalReports = new OperationalReportService(Factory, Permissions);
        }

        public static async Task<TestEnvironment> CreateAsync()
        {
            var dbName = $"kata_test_{Guid.NewGuid():N}"[..24];
            var connStr = $@"Server=.\SQLEXPRESS;Database={dbName};Encrypt=True;TrustServerCertificate=True;Integrated Security=True";
            var env = new TestEnvironment(dbName, connStr);

            await using (var db = await env.Factory.CreateDbContextAsync())
            {
                await db.Database.MigrateAsync();
            }

            // تسجيل دخول المدير الافتراضي لتفعيل الصلاحيات الكاملة
            var login = await env.Auth.LoginAsync("admin", "Admin@123");
            if (!login.Success)
                throw new InvalidOperationException("Failed to log in seeded admin user: " + login.Error);

            return env;
        }

        public async ValueTask DisposeAsync()
        {
            SqlConnection.ClearAllPools();
            const string masterConn = @"Server=.\SQLEXPRESS;Database=master;Encrypt=True;TrustServerCertificate=True;Integrated Security=True";
            try
            {
                await using var cn = new SqlConnection(masterConn);
                await cn.OpenAsync();
                await using var cmd = cn.CreateCommand();
                cmd.CommandText = $@"
IF DB_ID(N'{DatabaseName}') IS NOT NULL
BEGIN
    ALTER DATABASE [{DatabaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE [{DatabaseName}];
END";
                await cmd.ExecuteNonQueryAsync();
            }
            catch
            {
                // تجاهل أخطاء التنظيف النهائي حتى لا تُخفي نتيجة الاختبار الأصلية
            }
        }

        private sealed class SimpleFactory : IDbContextFactory<DBContext>
        {
            private readonly DbContextOptions<DBContext> _options;
            public SimpleFactory(DbContextOptions<DBContext> options) => _options = options;
            public DBContext CreateDbContext() => new(_options);
        }
    }
}
