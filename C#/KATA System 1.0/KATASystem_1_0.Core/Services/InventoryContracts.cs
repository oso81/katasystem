using KATASystem_1_0.Core.Models;

namespace KATASystem_1_0.Core.Services
{
    /// <summary>المستودعات: عرض وحفظ وحذف مع منع حذف المستودع المستخدم</summary>
    public interface IWarehouseService
    {
        Task<List<Warehouse>> GetAllAsync(CancellationToken ct = default);
        Task<int> SaveAsync(Warehouse input, CancellationToken ct = default);
        Task DeleteAsync(int id, CancellationToken ct = default);
    }

    /// <summary>تصنيفات الأصناف (هرمية اختيارية بأب واحد)</summary>
    public interface IItemCategoryService
    {
        Task<List<ItemCategory>> GetAllAsync(CancellationToken ct = default);
        Task<int> AddAsync(string name, int? parentId, CancellationToken ct = default);
        Task RenameAsync(int id, string name, int? parentId, CancellationToken ct = default);
        Task DeleteAsync(int id, CancellationToken ct = default);
    }

    /// <summary>وحدات القياس العامة (قطعة، كرتون، ...)</summary>
    public interface IUnitService
    {
        Task<List<Unit>> GetAllAsync(CancellationToken ct = default);
        Task<int> AddAsync(string name, CancellationToken ct = default);
        Task RenameAsync(int id, string name, CancellationToken ct = default);
        Task DeleteAsync(int id, CancellationToken ct = default);
    }

    /// <summary>الأصناف مع وحداتها وأسعارها وباركوداتها كرسم واحد يُحفظ دفعة واحدة</summary>
    public interface IItemService
    {
        Task<List<Item>> GetAllAsync(CancellationToken ct = default);
        Task<Item?> GetAsync(int id, CancellationToken ct = default);
        Task<string> GenerateNextCodeAsync(CancellationToken ct = default);
        Task<int> SaveAsync(Item input, CancellationToken ct = default);
        Task DeleteAsync(int id, CancellationToken ct = default);
        /// <summary>إجمالي الكمية المتوفرة لكل صنف عبر كل المستودعات (بالوحدة الأساسية)</summary>
        Task<Dictionary<int, decimal>> GetStockTotalsAsync(CancellationToken ct = default);
    }
}
