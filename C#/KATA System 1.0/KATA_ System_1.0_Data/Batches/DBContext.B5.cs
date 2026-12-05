using KATASystem_1_0.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace KATA__System_1._0_Data
{
    // الدفعة 5: المخزون (الأساسيات والأرصدة والحركات)
    public partial class DBContext
    {
        public DbSet<Warehouse> Warehouses { get; set; }
        public DbSet<ItemCategory> ItemCategories { get; set; }
        public DbSet<Unit> Units { get; set; }
        public DbSet<Item> Items { get; set; }
        public DbSet<ItemUnit> ItemUnits { get; set; }
        public DbSet<ItemBarcode> ItemBarcodes { get; set; }
        public DbSet<StockBalance> StockBalances { get; set; }
        public DbSet<StockMovement> StockMovements { get; set; }

        partial void ConfigureB5(ModelBuilder mb)
        {
            mb.Entity<Warehouse>(e =>
            {
                e.ToTable("Warehouses");
                e.HasIndex(x => x.Code).IsUnique();
                e.HasData(new Warehouse { Id = 1, Code = "WH01", Name = "المستودع الرئيسي", IsDefault = true, IsActive = true });
            });

            mb.Entity<ItemCategory>(e =>
            {
                e.ToTable("ItemCategories");
                e.HasOne(x => x.Parent).WithMany().HasForeignKey(x => x.ParentId);
                e.HasData(new ItemCategory { Id = 1, Name = "عام", IsActive = true });
            });

            mb.Entity<Unit>(e =>
            {
                e.ToTable("Units");
                e.HasIndex(x => x.Name).IsUnique();
                e.HasData(new Unit { Id = 1, Name = "قطعة" });
            });

            mb.Entity<Item>(e =>
            {
                e.ToTable("Items");
                e.Property(x => x.DefaultTaxRate).HasPrecision(9, 4);
                e.HasIndex(x => x.Code).IsUnique();
                e.HasIndex(x => x.Name);
                e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId);
                e.HasOne(x => x.DefaultWarehouse).WithMany().HasForeignKey(x => x.DefaultWarehouseId);
            });

            mb.Entity<ItemUnit>(e =>
            {
                e.ToTable("ItemUnits");
                e.Property(x => x.ConversionFactor).HasPrecision(18, 6);
                e.HasIndex(x => new { x.ItemId, x.UnitId }).IsUnique();
                e.HasOne(x => x.Item).WithMany(i => i.Units).HasForeignKey(x => x.ItemId);
                e.HasOne(x => x.Unit).WithMany().HasForeignKey(x => x.UnitId);
            });

            mb.Entity<ItemBarcode>(e =>
            {
                e.ToTable("ItemBarcodes");
                e.HasIndex(x => x.Barcode).IsUnique();
                e.HasOne(x => x.ItemUnit).WithMany(u => u.Barcodes).HasForeignKey(x => x.ItemUnitId);
            });

            mb.Entity<StockBalance>(e =>
            {
                e.ToTable("StockBalances");
                e.HasIndex(x => new { x.ItemId, x.WarehouseId }).IsUnique();
                e.HasOne(x => x.Item).WithMany().HasForeignKey(x => x.ItemId);
                e.HasOne(x => x.Warehouse).WithMany().HasForeignKey(x => x.WarehouseId);
            });

            mb.Entity<StockMovement>(e =>
            {
                e.ToTable("StockMovements");
                e.HasIndex(x => new { x.ItemId, x.WarehouseId, x.MovementDate });
                e.HasIndex(x => new { x.DocumentType, x.DocumentId });
                e.HasOne(x => x.Item).WithMany().HasForeignKey(x => x.ItemId);
                e.HasOne(x => x.Warehouse).WithMany().HasForeignKey(x => x.WarehouseId);
            });
        }
    }
}
