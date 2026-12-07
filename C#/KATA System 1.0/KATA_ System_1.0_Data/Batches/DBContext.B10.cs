using KATASystem_1_0.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace KATA__System_1._0_Data
{
    // B13 (المرحلة 2، 2.6c): تخصيص سندات القبض والصرف على الفواتير المفتوحة، وعكس السند المعتمد بقيد عكسي.
    public partial class DBContext
    {
        public DbSet<VoucherAllocation> VoucherAllocations { get; set; }

        private static void ConfigureB10(ModelBuilder mb)
        {
            mb.Entity<StockBalance>().Property(x => x.AverageCost).HasPrecision(18, 6);
            mb.Entity<VoucherAllocation>(e =>
            {
                e.ToTable("VoucherAllocations", t => t.HasCheckConstraint("CK_VoucherAllocations_OneInvoice",
                    "([SalesInvoiceId] IS NOT NULL AND [PurchaseInvoiceId] IS NULL) OR ([SalesInvoiceId] IS NULL AND [PurchaseInvoiceId] IS NOT NULL)"));
                e.HasOne(x => x.Voucher).WithMany(v => v.Allocations).HasForeignKey(x => x.VoucherId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.SalesInvoice).WithMany().HasForeignKey(x => x.SalesInvoiceId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.PurchaseInvoice).WithMany().HasForeignKey(x => x.PurchaseInvoiceId).OnDelete(DeleteBehavior.Restrict);
                e.HasIndex(x => x.SalesInvoiceId);
                e.HasIndex(x => x.PurchaseInvoiceId);
            });
            mb.Entity<Voucher>(e =>
                e.HasOne(x => x.ReversalJournalEntry).WithMany().HasForeignKey(x => x.ReversalJournalEntryId).OnDelete(DeleteBehavior.Restrict));
        }
    }
}
