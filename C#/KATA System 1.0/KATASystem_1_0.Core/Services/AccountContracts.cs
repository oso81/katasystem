using KATASystem_1_0.Core.Models;

namespace KATASystem_1_0.Core.Services
{
    public interface IAccountService
    {
        /// <summary>كل الحسابات مرتبة بالرقم (للشجرة)</summary>
        Task<List<Account>> GetAllAsync(CancellationToken ct = default);
        /// <summary>رقم مقترح لحساب جديد تحت الأب (null = حساب جذر)</summary>
        Task<string> GenerateNextCodeAsync(int? parentId, CancellationToken ct = default);
        /// <summary>يضيف (Id=0) أو يعدّل حساباً بعد كل التحققات. يرجع الـId.</summary>
        Task<int> SaveAsync(Account account, CancellationToken ct = default);
        /// <summary>يحذف الحساب إن لم يكن عليه حركة أو أبناء أو ارتباط. يرمي ValidationException بالسبب.</summary>
        Task DeleteAsync(int id, CancellationToken ct = default);
        /// <summary>الرصيد الحالي بالعملة المحلية (افتتاحي + حركات مرحّلة)، وللحساب الرئيسي مجموع أبنائه</summary>
        Task<decimal> GetBalanceAsync(int id, CancellationToken ct = default);
        /// <summary>هل للحساب حركات في القيود؟ (يقفل تغيير خصائصه الأساسية)</summary>
        Task<bool> HasMovementsAsync(int id, CancellationToken ct = default);
    }
}
