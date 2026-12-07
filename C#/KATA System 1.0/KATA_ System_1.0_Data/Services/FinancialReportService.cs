using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace KATASystem_1_0_Data.Services
{
    public class FinancialReportService : IFinancialReportService
    {
        private readonly IDbContextFactory<DBContext> _factory;
        private readonly IPermissionService _perm;
        public FinancialReportService(IDbContextFactory<DBContext> factory, IPermissionService perm) { _factory = factory; _perm = perm; }

        private void RequireView()
        {
            if (!_perm.Can("Accounting.FinancialReports", PermissionAction.View))
                throw new ValidationException("ليست لديك صلاحية عرض التقارير المالية.");
        }

        private class Acc { public int Id; public int? ParentId; public string Code = ""; public string Name = ""; public int Level; public AccountType Type; public AccountCategory Cat; public decimal SignedOpening; }
        private class Sums { public decimal Before, PeriodDebit, PeriodCredit; }

        // المدين - الدائن من القيود المرحّلة: قبل from، وداخل [from, to] (to شاملة اليوم كاملاً)
        private async Task<(List<Acc> accs, Dictionary<int, Sums> sums)> LoadAsync(DateTime? from, DateTime to, CancellationToken ct)
        {
            await using var db = await _factory.CreateDbContextAsync(ct);
            var accs = (await db.Accounts.AsNoTracking().ToListAsync(ct)).Select(a => new Acc
            {
                Id = a.Id, ParentId = a.ParentId, Code = a.AccountNumber, Name = a.Name, Level = a.Level, Type = a.AccountType, Cat = a.Category,
                SignedOpening = a.Nature == AccountNature.Debit ? a.OpeningBalance : -a.OpeningBalance
            }).ToList();
            var end = to.Date.AddDays(1);
            var q = db.JournalEntryLines.AsNoTracking().Where(l => l.JournalEntry.IsPosted && l.JournalEntry.EntryDate < end);
            var sums = new Dictionary<int, Sums>();
            Sums Get(int id) { if (!sums.TryGetValue(id, out var s)) sums[id] = s = new Sums(); return s; }
            var start = from?.Date;
            if (start != null)
            {
                var before = await q.Where(l => l.JournalEntry.EntryDate < start.Value).GroupBy(l => l.AccountId)
                    .Select(g => new { Id = g.Key, D = g.Sum(x => x.DebitLocal), C = g.Sum(x => x.CreditLocal) }).ToListAsync(ct);
                foreach (var r in before) Get(r.Id).Before += r.D - r.C;
            }
            var inPeriod = start == null ? q : q.Where(l => l.JournalEntry.EntryDate >= start.Value);
            var period = await inPeriod.GroupBy(l => l.AccountId)
                .Select(g => new { Id = g.Key, D = g.Sum(x => x.DebitLocal), C = g.Sum(x => x.CreditLocal) }).ToListAsync(ct);
            foreach (var r in period) { var s = Get(r.Id); s.PeriodDebit += r.D; s.PeriodCredit += r.C; }
            return (accs, sums);
        }

        public async Task<TrialBalanceResult> GetTrialBalanceAsync(DateTime? from, DateTime to, int? maxLevel, CancellationToken ct = default)
        {
            RequireView();
            if (from != null && from.Value.Date > to.Date) throw new ValidationException("تاريخ البداية بعد تاريخ النهاية.");
            var (accs, sums) = await LoadAsync(from, to, ct);
            // لكل حساب: صافي الافتتاح (مدين موجب) + حركة الفترة، ثم نجمع الأبناء في الآباء
            var open = accs.ToDictionary(a => a.Id, a => a.SignedOpening + (sums.TryGetValue(a.Id, out var s) ? s.Before : 0m));
            var pd = accs.ToDictionary(a => a.Id, a => sums.TryGetValue(a.Id, out var s) ? s.PeriodDebit : 0m);
            var pc = accs.ToDictionary(a => a.Id, a => sums.TryGetValue(a.Id, out var s) ? s.PeriodCredit : 0m);
            var byId = accs.ToDictionary(a => a.Id);
            var open2 = new Dictionary<int, decimal>(open); var pd2 = new Dictionary<int, decimal>(pd); var pc2 = new Dictionary<int, decimal>(pc);
            foreach (var a in accs)
            {
                var p = a.ParentId; var guard = 0;
                while (p != null && byId.TryGetValue(p.Value, out var pa) && guard++ < 50)
                {
                    open2[pa.Id] += open[a.Id]; pd2[pa.Id] += pd[a.Id]; pc2[pa.Id] += pc[a.Id]; p = pa.ParentId;
                }
            }
            // الأب = حركته المباشرة (إن وُجدت) + مجموع أبنائه. مجاميع الأسفل من الحسابات الفرعية فقط.
            var res = new TrialBalanceResult { MaxLevel = accs.Count == 0 ? 1 : accs.Max(a => a.Level) };
            foreach (var a in accs.OrderBy(a => a.Code, StringComparer.Ordinal))
            {
                if (maxLevel != null && a.Level > maxLevel) continue;
                var o = open2[a.Id]; var d = pd2[a.Id]; var c = pc2[a.Id];
                var cl = o + d - c;
                if (o == 0 && d == 0 && c == 0) continue;
                res.Rows.Add(new TrialBalanceRow
                {
                    AccountId = a.Id, AccountCode = a.Code, AccountName = a.Name, Level = a.Level, IsMain = a.Type == AccountType.Main,
                    OpeningDebit = o > 0 ? o : 0, OpeningCredit = o < 0 ? -o : 0, PeriodDebit = d, PeriodCredit = c,
                    ClosingDebit = cl > 0 ? cl : 0, ClosingCredit = cl < 0 ? -cl : 0
                });
            }
            foreach (var a in accs.Where(a => a.Type == AccountType.Sub))
            {
                var o = open[a.Id]; var cl = o + pd[a.Id] - pc[a.Id];
                if (o > 0) res.SumOpeningDebit += o; else res.SumOpeningCredit -= o;
                res.SumPeriodDebit += pd[a.Id]; res.SumPeriodCredit += pc[a.Id];
                if (cl > 0) res.SumClosingDebit += cl; else res.SumClosingCredit -= cl;
            }
            return res;
        }

        public async Task<IncomeStatementResult> GetIncomeStatementAsync(DateTime? from, DateTime to, CancellationToken ct = default)
        {
            RequireView();
            if (from != null && from.Value.Date > to.Date) throw new ValidationException("تاريخ البداية بعد تاريخ النهاية.");
            var (accs, sums) = await LoadAsync(from, to, ct);
            var r = new IncomeStatementResult();
            foreach (var a in accs.Where(a => a.Type == AccountType.Sub).OrderBy(a => a.Code, StringComparer.Ordinal))
            {
                if (!sums.TryGetValue(a.Id, out var s)) continue;
                if (a.Cat == AccountCategory.Revenue)
                {
                    var amt = s.PeriodCredit - s.PeriodDebit;
                    if (amt != 0) { r.Revenues.Add(new ReportAmountLine { AccountName = a.Name, Amount = amt }); r.TotalRevenues += amt; }
                }
                else if (a.Cat == AccountCategory.Expenses)
                {
                    var amt = s.PeriodDebit - s.PeriodCredit;
                    if (amt != 0) { r.Expenses.Add(new ReportAmountLine { AccountName = a.Name, Amount = amt }); r.TotalExpenses += amt; }
                }
            }
            return r;
        }

        public async Task<BalanceSheetResult> GetBalanceSheetAsync(DateTime asOf, CancellationToken ct = default)
        {
            RequireView();
            var (accs, sums) = await LoadAsync(null, asOf, ct);   // from=null: كل الحركة حتى التاريخ في خانة الفترة
            var r = new BalanceSheetResult();
            decimal incomeNet = 0;   // مدين - دائن لحسابات الإيرادات والمصروفات
            foreach (var a in accs.Where(a => a.Type == AccountType.Sub).OrderBy(a => a.Code, StringComparer.Ordinal))
            {
                var net = a.SignedOpening + (sums.TryGetValue(a.Id, out var s) ? s.PeriodDebit - s.PeriodCredit : 0m);
                if (net == 0) continue;
                switch (a.Cat)
                {
                    case AccountCategory.Assets: r.Assets.Add(new ReportAmountLine { AccountName = a.Name, Amount = net }); r.TotalAssets += net; break;
                    case AccountCategory.Liabilities: r.LiabilitiesAndEquity.Add(new ReportAmountLine { AccountName = a.Name, Amount = -net }); r.TotalLiabilities += -net; break;
                    case AccountCategory.Equity: r.LiabilitiesAndEquity.Add(new ReportAmountLine { AccountName = a.Name, Amount = -net }); r.TotalEquity += -net; break;
                    default: incomeNet += net; break;
                }
            }
            r.UnclosedNetIncome = -incomeNet;   // ربح = دائن صافي
            if (r.UnclosedNetIncome != 0)
            {
                r.LiabilitiesAndEquity.Add(new ReportAmountLine { AccountName = "صافي ربح/خسارة الفترة (غير مقفل)", Amount = r.UnclosedNetIncome });
                r.TotalEquity += r.UnclosedNetIncome;
            }
            return r;
        }
    }
}
