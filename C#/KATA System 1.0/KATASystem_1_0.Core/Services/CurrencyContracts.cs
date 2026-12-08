using KATASystem_1_0.Core.Models;

namespace KATASystem_1_0.Core.Services
{
    public class CurrencyInput
    {
        public int? Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Symbol { get; set; } = string.Empty;
        public decimal Rate { get; set; } = 1m;
        public bool IsActive { get; set; } = true;
    }

    /// <summary>العملات. العملة الأساسية لا تُنشأ ولا تُغيَّر من هنا (سعرها 1 دائماً)، وتُضاف وتُعدَّل العملات الأخرى فقط.</summary>
    public interface ICurrencyService
    {
        Task<List<Currency>> GetAllAsync(CancellationToken ct = default);
        Task<int> SaveAsync(CurrencyInput input, CancellationToken ct = default);
    }
}
