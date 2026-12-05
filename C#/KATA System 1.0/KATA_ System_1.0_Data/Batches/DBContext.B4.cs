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
            mb.Entity<suppliers>(e =>
            {
                e.ToTable("suppliers");
                e.HasOne(x => x.Account).WithMany().HasForeignKey(x => x.AccountId);
                e.HasIndex(x => x.Supplier_Name);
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
