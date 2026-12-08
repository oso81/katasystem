using KATASystem_1_0.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace KATA__System_1._0_Data
{
    /// <summary>
    /// سياق قاعدة البيانات. الجداول مقسمة على 6 دفعات (ملفات في مجلد Batches) بنفس ترتيب الـ migrations:
    /// B1 الأساس والإعدادات، B2 المستخدمون والصلاحيات، B3 دليل الحسابات، B4 الأطراف (موردين وعملاء)،
    /// B5 المخزون، B6 المستندات والقيود.
    /// </summary>
    public partial class DBContext : DbContext
    {
        /// <summary>سلسلة الاتصال الاحتياطية عند التشغيل الأول قبل حفظ ملف الإعدادات المحلي</summary>
        public const string DefaultConnectionString = @"Server=.\SQLEXPRESS;Database=kata;Encrypt=True;TrustServerCertificate=True;Integrated Security=True";

        /// <summary>سلسلة الاتصال النشطة من ملف الإعدادات المحلي المشفّر (أو الافتراضية)</summary>
        public static string CurrentConnectionString => ConnectionConfig.GetConnectionString();

        public DBContext() { }

        // يستعمله IDbContextFactory<DBContext> المسجل في App.xaml.cs
        public DBContext(DbContextOptions<DBContext> options) : base(options) { }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            if (!optionsBuilder.IsConfigured)
                optionsBuilder.UseSqlServer(CurrentConnectionString);
        }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            // كل المبالغ والكميات (18,3). الاستثناءات (نسب، أسعار صرف، معاملات تحويل) تحدد في إعداد كل جدول
            configurationBuilder.Properties<decimal>().HavePrecision(18, 3);
        }

        // الجداول الموجودة من قبل
        public DbSet<Supplier> Suppliers { get; set; }

        partial void ConfigureB1(ModelBuilder modelBuilder);
        partial void ConfigureB2(ModelBuilder modelBuilder);
        partial void ConfigureB3(ModelBuilder modelBuilder);
        partial void ConfigureB4(ModelBuilder modelBuilder);
        partial void ConfigureB5(ModelBuilder modelBuilder);
        partial void ConfigureB6(ModelBuilder modelBuilder);

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            ConfigureB1(modelBuilder);
            ConfigureB2(modelBuilder);
            ConfigureB3(modelBuilder);
            ConfigureB4(modelBuilder);
            ConfigureB5(modelBuilder);
            ConfigureB6(modelBuilder);
            ConfigureB7(modelBuilder);
            ConfigureB8(modelBuilder);
            ConfigureB9(modelBuilder);
            ConfigureB10(modelBuilder);
            ConfigureB15(modelBuilder);

            ApplyDeleteRules(modelBuilder);
        }

        // الحذف المتسلسل (Cascade) فقط من الأب إلى تفاصيله المباشرة، وكل شيء غيره Restrict
        // حتى لا ينحذف عميل أو صنف أو حساب عليه مستندات بالخطأ، ولتفادي مشكلة multiple cascade paths في SQL Server.
        private static readonly HashSet<(string Dependent, string Principal)> CascadePairs = new()
        {
            ("ItemUnit", "Item"), ("ItemBarcode", "ItemUnit"),
            ("UserRole", "User"), ("UserRole", "Role"), ("RolePermission", "Role"),
            ("PurchaseInvoiceLine", "PurchaseInvoice"), ("PurchaseReturnLine", "PurchaseReturn"),
            ("SalesInvoiceLine", "SalesInvoice"), ("SalesReturnLine", "SalesReturn"),
            ("StockTransferLine", "StockTransfer"), ("InventoryCountLine", "InventoryCount"),
            ("JournalEntryLine", "JournalEntry")
        };

        private static void ApplyDeleteRules(ModelBuilder modelBuilder)
        {
            foreach (var fk in modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
            {
                var key = (fk.DeclaringEntityType.ClrType.Name, fk.PrincipalEntityType.ClrType.Name);
                fk.DeleteBehavior = CascadePairs.Contains(key) ? DeleteBehavior.Cascade : DeleteBehavior.Restrict;
            }
        }
    }
}
