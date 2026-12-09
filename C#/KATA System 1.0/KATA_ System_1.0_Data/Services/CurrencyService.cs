using System.Text.Json;
using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace KATASystem_1_0_Data.Services
{
    public class CurrencyService : ICurrencyService
    {
        private const string Screen = "Settings.Initialization";
        private readonly IDbContextFactory<DBContext> _factory;
        private readonly IPermissionService _perm;
        private readonly IAuditService _audit;
        public CurrencyService(IDbContextFactory<DBContext> factory, IPermissionService perm, IAuditService audit)
        { _factory = factory; _perm = perm; _audit = audit; }

        public async Task<List<Currency>> GetAllAsync(CancellationToken ct = default)
        {
            if (!_perm.Can(Screen, PermissionAction.View)) throw new ValidationException("ليست لديك صلاحية عرض شاشة التهيئة.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.Currencies.AsNoTracking().OrderByDescending(c => c.IsBase).ThenBy(c => c.Code).ToListAsync(ct);
        }

        public async Task<int> SaveAsync(CurrencyInput i, CancellationToken ct = default)
        {
            var isNew = i.Id == null;
            if (!_perm.Can(Screen, isNew ? PermissionAction.Add : PermissionAction.Edit)) throw new ValidationException(isNew ? "ليست لديك صلاحية إضافة عملات." : "ليست لديك صلاحية تعديل العملات.");
            var code = (i.Code ?? string.Empty).Trim().ToUpperInvariant();
            var name = (i.Name ?? string.Empty).Trim();
            var symbol = (i.Symbol ?? string.Empty).Trim();
            if (name.Length == 0) throw new ValidationException("اسم العملة مطلوب.");
            if (name.Length > 100) throw new ValidationException("اسم العملة لا يزيد عن 100 خانة.");
            if (symbol.Length > 10) throw new ValidationException("رمز العملة المختصر لا يزيد عن 10 خانات.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            Currency c;
            string? old = null;
            if (isNew)
            {
                if (code.Length == 0 || code.Length > 10) throw new ValidationException("رمز العملة مطلوب (حتى 10 خانات).");
                if (await db.Currencies.AnyAsync(x => x.Code == code, ct)) throw new ValidationException("رمز العملة موجود من قبل.");
                MoneyMath.EnsureRate(i.Rate, "سعر الصرف");
                var rate = MoneyMath.RoundPrice(i.Rate);
                if (rate <= 0) throw new ValidationException("سعر الصرف يجب أن يكون أكبر من صفر.");
                c = new Currency { Code = code, Name = name, Symbol = symbol.Length == 0 ? code : symbol, ExchangeRate = rate, IsBase = false, IsActive = i.IsActive };
                db.Currencies.Add(c);
            }
            else
            {
                c = await db.Currencies.FirstOrDefaultAsync(x => x.Id == i.Id, ct) ?? throw new ValidationException("العملة غير موجودة.");
                old = JsonSerializer.Serialize(new { c.Name, c.Symbol, c.ExchangeRate, c.IsActive });
                c.Name = name; if (symbol.Length > 0) c.Symbol = symbol;
                if (c.IsBase)
                {
                    if (!i.IsActive) throw new ValidationException("لا يمكن إيقاف العملة الأساسية.");
                    c.ExchangeRate = 1m;
                }
                else
                {
                    MoneyMath.EnsureRate(i.Rate, "سعر الصرف");
                    var rate = MoneyMath.RoundPrice(i.Rate);
                    if (rate <= 0) throw new ValidationException("سعر الصرف يجب أن يكون أكبر من صفر.");
                    c.ExchangeRate = rate; c.IsActive = i.IsActive;
                }
            }
            await db.SaveChangesAsync(ct);
            await _audit.LogAsync(isNew ? AuditAction.Create : AuditAction.Update, Screen, nameof(Currency), c.Id.ToString(), old, JsonSerializer.Serialize(new { c.Code, c.Name, c.Symbol, c.ExchangeRate, c.IsActive }));
            DataChangeHub.Publish(null);
            return c.Id;
        }
    }
}
