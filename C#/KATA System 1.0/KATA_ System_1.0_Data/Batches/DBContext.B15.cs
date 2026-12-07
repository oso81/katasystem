using KATASystem_1_0.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace KATA__System_1._0_Data
{
    // B15 (المرحلة 2، 2.8a): السنوات والفترات المالية وإقفالها.
    public partial class DBContext
    {
        public DbSet<FiscalYear> FiscalYears { get; set; }
        public DbSet<FiscalPeriod> FiscalPeriods { get; set; }

        private static void ConfigureB15(ModelBuilder mb)
        {
            mb.Entity<FiscalYear>(e => { e.ToTable("FiscalYears"); e.HasIndex(x => x.StartDate).IsUnique(); });
            mb.Entity<FiscalPeriod>(e =>
            {
                e.ToTable("FiscalPeriods");
                e.HasOne(x => x.FiscalYear).WithMany(y => y.Periods).HasForeignKey(x => x.FiscalYearId).OnDelete(DeleteBehavior.Cascade);
                e.HasIndex(x => new { x.StartDate, x.EndDate });
            });
        }
    }
}
