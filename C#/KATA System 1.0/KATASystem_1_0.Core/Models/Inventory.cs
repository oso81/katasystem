using System.ComponentModel.DataAnnotations;

namespace KATASystem_1_0.Core.Models
{
    // ===== الدفعة 5: المخزون (البيانات الأساسية والأرصدة والحركات) =====

    public class Warehouse
    {
        public int Id { get; set; }
        [MaxLength(20)] public string Code { get; set; } = string.Empty;
        [MaxLength(150)] public string Name { get; set; } = string.Empty;
        [MaxLength(30)] public string? Phone { get; set; }
        [MaxLength(300)] public string? Location { get; set; }
        [MaxLength(150)] public string? ManagerName { get; set; }   // أمين المستودع
        public bool IsDefault { get; set; }
        public string? Notes { get; set; }
        public bool IsActive { get; set; } = true;
        public override string ToString() => Name;
    }

    public class ItemCategory
    {
        public int Id { get; set; }
        [MaxLength(150)] public string Name { get; set; } = string.Empty;
        public int? ParentId { get; set; }
        public ItemCategory? Parent { get; set; }
        public bool IsActive { get; set; } = true;
        public override string ToString() => Name;
    }

    /// <summary>وحدة قياس (قطعة، كرتون، كيلو...)</summary>
    public class Unit
    {
        public int Id { get; set; }
        [MaxLength(50)] public string Name { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public override string ToString() => Name;
    }

    public class Item
    {
        /// <summary>رمز التزامن (يمنع مسح تعديل مستخدم عند حفظ مستخدم آخر نسخة أقدم من البطاقة)</summary>
        public byte[]? RowVersion { get; set; }
        public int Id { get; set; }
        [MaxLength(30)] public string Code { get; set; } = string.Empty;       // رقم الصنف
        [MaxLength(200)] public string Name { get; set; } = string.Empty;
        public int? CategoryId { get; set; }
        public ItemCategory? Category { get; set; }
        public bool IsActive { get; set; } = true;
        public string? Description { get; set; }
        public decimal MinQuantity { get; set; }
        public decimal MaxQuantity { get; set; }
        public int? DefaultWarehouseId { get; set; }
        public Warehouse? DefaultWarehouse { get; set; }
        public decimal DefaultTaxRate { get; set; }                              // نسبة مئوية، مثال 5 = 5%
        public string? Notes { get; set; }
        [MaxLength(500)] public string? ImagePath { get; set; }
        public bool TracksExpiry { get; set; }
        public DateTime? ProductionDate { get; set; }
        public DateTime? ExpiryDate { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public List<ItemUnit> Units { get; set; } = new();
    }

    /// <summary>وحدات الصنف مع معامل التحويل للوحدة الأساسية (الافتراضية = 1) والأسعار لكل وحدة</summary>
    public class ItemUnit
    {
        public int Id { get; set; }
        public int ItemId { get; set; }
        public Item Item { get; set; } = null!;
        public int UnitId { get; set; }
        public Unit Unit { get; set; } = null!;
        public decimal ConversionFactor { get; set; } = 1m;
        public bool IsDefault { get; set; }
        public bool IsSaleUnit { get; set; }
        public bool IsPurchaseUnit { get; set; }
        public bool IsStorageUnit { get; set; }
        public decimal PurchasePrice { get; set; }
        public decimal WholesalePrice { get; set; }
        public decimal RetailPrice { get; set; }
        public decimal LastPurchasePrice { get; set; }

        public List<ItemBarcode> Barcodes { get; set; } = new();
    }

    public class ItemBarcode
    {
        public int Id { get; set; }
        public int ItemUnitId { get; set; }
        public ItemUnit ItemUnit { get; set; } = null!;
        [MaxLength(60)] public string Barcode { get; set; } = string.Empty;
        public bool IsPrimary { get; set; }
    }

    /// <summary>الرصيد الحالي (بالوحدة الأساسية) لكل صنف في كل مستودع. يتحدث من الحركات</summary>
    public class StockBalance
    {
        /// <summary>رمز التزامن (يمنع ضياع تعديل مستخدم عند تعديل نفس السجل من مستخدم آخر)</summary>
        public byte[]? RowVersion { get; set; }
        public int Id { get; set; }
        public int ItemId { get; set; }
        public Item Item { get; set; } = null!;
        public int WarehouseId { get; set; }
        public Warehouse Warehouse { get; set; } = null!;
        public decimal Quantity { get; set; }
        /// <summary>متوسط التكلفة المتحرك لكل وحدة أساسية بالعملة الأساسية، يُحدَّث عند كل وارد (شراء، مرتجع بيع، تحويل، زيادة جرد)</summary>
        public decimal AverageCost { get; set; }
    }

    /// <summary>كل حركة مخزون. الكمية موجبة للداخل وسالبة للخارج، بالوحدة الأساسية</summary>
    public class StockMovement
    {
        public long Id { get; set; }
        public int ItemId { get; set; }
        public Item Item { get; set; } = null!;
        public int WarehouseId { get; set; }
        public Warehouse Warehouse { get; set; } = null!;
        public StockMovementType MovementType { get; set; }
        public decimal Quantity { get; set; }
        public decimal UnitCost { get; set; }
        public DocumentType DocumentType { get; set; }
        public int? DocumentId { get; set; }
        [MaxLength(30)] public string? DocumentNumber { get; set; }
        public DateTime MovementDate { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
