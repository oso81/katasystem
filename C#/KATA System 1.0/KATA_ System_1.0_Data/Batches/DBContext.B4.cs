using KATASystem_1_0.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace KATA__System_1._0_Data
{
    // الدفعة 4: الأطراف (الموردين والعملاء)
    public partial class DBContext
    {
        public DbSet<Customer> Customers { get; set; }

        partial void ConfigureB4(ModelBuilder mb)
        {
            mb.Entity<Supplier>(e =>
            {
                // أسماء نظيفة في الكود، وأسماء الجدول والأعمدة القديمة كما هي في قاعدة البيانات (بدون أي تغيير فيها)
                e.ToTable("suppliers");
                e.Property(x => x.Id).HasColumnName("Supplier_ID");
                e.Property(x => x.Name).HasColumnName("Supplier_Name");
                e.Property(x => x.Address).HasColumnName("Addresd");
                e.HasOne(x => x.Account).WithMany().HasForeignKey(x => x.AccountId);
                e.HasIndex(x => x.Name);
            });

            mb.Entity<Customer>(e =>
            {
                e.ToTable("Customers");
                e.HasOne(x => x.Account).WithMany().HasForeignKey(x => x.AccountId);
                e.HasIndex(x => x.Name);
                e.HasIndex(x => x.Phone);
            });
        }
    }
}
