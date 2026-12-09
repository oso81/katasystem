using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace KATASystem_1_0_Data.Services
{
    /// <summary>أرصدة الأطراف وكشف الحساب + إعادة احتساب متبقي الفاتورة (مصدر واحد تستعمله السندات والمرتجعات).</summary>
    public class PartyLedgerService : IPartyLedgerService
    {
        private readonly IDbContextFactory<DBContext> _factory;
        private readonly IPermissionService _perm;

        public PartyLedgerService(IDbContextFactory<DBContext> factory, IPermissionService perm) { _factory = factory; _perm = perm; }

        private void RequireView(PartyKind kind)
        {
            var own = kind == PartyKind.Customer ? "Sales.CustomersManagement" : "Purchases.SuppliersManagement";
            var extraDoc = kind == PartyKind.Customer
                ? (_perm.Can("Sales.SalesInvoice", PermissionAction.View) || _perm.Can("Sales.QuickSale", PermissionAction.View) || _perm.Can("Sales.Management", PermissionAction.View))
                : (_perm.Can("Purchases.PurchaseInvoice", PermissionAction.View) || _perm.Can("Purchases.Management", PermissionAction.View));
            if (!(_perm.Can(own, PermissionAction.View) || extraDoc || _perm.Can("Accounting.PaymentVoucher", PermissionAction.View) || _perm.Can("Accounting.FinancialReports", PermissionAction.View)))
                throw new ValidationException("ليست لديك صلاحية عرض أرصدة الحسابات.");
        }

        public async Task<List<PartyOption>> GetPartiesAsync(PartyKind kind, CancellationToken ct = default)
        {
            RequireView(kind);
            await using var db = await _factory.CreateDbContextAsync(ct);
            return kind == PartyKind.Customer
                ? await db.Customers.AsNoTracking().OrderBy(c => c.Name).Select(c => new PartyOption { Id = c.Id, Name = c.Name }).ToListAsync(ct)
                : await db.Suppliers.AsNoTracking().OrderBy(c => c.Name).Select(c => new PartyOption { Id = c.Id, Name = c.Name }).ToListAsync(ct);
        }

        // إشارة الطرف: العميل مدين بطبيعته (موجب = عليه لنا)، المورد دائن بطبيعته (موجب = له علينا)
        private static decimal Sign(PartyKind kind, decimal debitMinusCredit) => kind == PartyKind.Customer ? debitMinusCredit : -debitMinusCredit;

        public async Task<Dictionary<int, decimal>> GetBalancesAsync(PartyKind kind, CancellationToken ct = default)
        {
            RequireView(kind);
            await using var db = await _factory.CreateDbContextAsync(ct);
            var parties = kind == PartyKind.Customer
                ? await db.Customers.AsNoTracking().Select(c => new { c.Id, c.AccountId }).ToListAsync(ct)
                : await db.Suppliers.AsNoTracking().Select(c => new { c.Id, c.AccountId }).ToListAsync(ct);
            var accIds = parties.Where(p => p.AccountId != null).Select(p => p.AccountId!.Value).Distinct().ToList();
            var open = await db.Accounts.AsNoTracking().Where(a => accIds.Contains(a.Id))
                .Select(a => new { a.Id, a.OpeningBalance, a.Nature }).ToListAsync(ct);
            var sums = await db.JournalEntryLines.AsNoTracking()
                .Where(l => accIds.Contains(l.AccountId) && l.JournalEntry.IsPosted)
                .GroupBy(l => l.AccountId)
                .Select(g => new { Id = g.Key, Debit = g.Sum(x => x.DebitLocal), Credit = g.Sum(x => x.CreditLocal) })
                .ToListAsync(ct);
            var res = new Dictionary<int, decimal>();
            foreach (var p in parties)
            {
                if (p.AccountId == null) { res[p.Id] = 0m; continue; }
                var o = open.FirstOrDefault(x => x.Id == p.AccountId);
                var s = sums.FirstOrDefault(x => x.Id == p.AccountId);
                var signedOpening = o == null ? 0m : (o.Nature == AccountNature.Debit ? o.OpeningBalance : -o.OpeningBalance);
                res[p.Id] = Sign(kind, signedOpening + (s?.Debit ?? 0m) - (s?.Credit ?? 0m));
            }
            return res;
        }

        public async Task<decimal> GetBalanceAsync(PartyKind kind, int partyId, CancellationToken ct = default)
        {
            var all = await GetBalancesAsync(kind, ct);
            return all.TryGetValue(partyId, out var b) ? b : 0m;
        }

        private static string DocLabel(DocumentType t) => t switch
        {
            DocumentType.PurchaseInvoice => "فاتورة شراء", DocumentType.PurchaseReturn => "مرتجع شراء",
            DocumentType.SalesInvoice => "فاتورة مبيعات", DocumentType.SalesReturn => "مرتجع مبيعات",
            DocumentType.ReceiptVoucher => "سند قبض", DocumentType.PaymentVoucher => "سند صرف",
            DocumentType.JournalEntry => "قيد يومية", _ => "قيد"
        };

        public async Task<PartyStatement> GetStatementAsync(PartyKind kind, int partyId, DateTime? from, DateTime? to, CancellationToken ct = default)
        {
            RequireView(kind);
            await using var db = await _factory.CreateDbContextAsync(ct);
            string name; int? accId;
            if (kind == PartyKind.Customer)
            {
                var c = await db.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == partyId, ct) ?? throw new ValidationException("العميل غير موجود.");
                name = c.Name; accId = c.AccountId;
            }
            else
            {
                var c = await db.Suppliers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == partyId, ct) ?? throw new ValidationException("المورد غير موجود.");
                name = c.Name; accId = c.AccountId;
            }
            var st = new PartyStatement { Kind = kind, PartyName = name };
            if (accId == null) return st;
            var acc = await db.Accounts.AsNoTracking().FirstAsync(a => a.Id == accId, ct);
            var signedOpening = acc.Nature == AccountNature.Debit ? acc.OpeningBalance : -acc.OpeningBalance;
            var f = from?.Date; var t = to?.Date;
            var q = db.JournalEntryLines.AsNoTracking().Where(l => l.AccountId == accId && l.JournalEntry.IsPosted);
            if (f != null)
            {
                var before = await q.Where(l => l.JournalEntry.EntryDate < f).GroupBy(l => 1)
                    .Select(g => new { D = g.Sum(x => x.DebitLocal), C = g.Sum(x => x.CreditLocal) }).FirstOrDefaultAsync(ct);
                signedOpening += (before?.D ?? 0m) - (before?.C ?? 0m);
            }
            if (f != null) q = q.Where(l => l.JournalEntry.EntryDate >= f);
            if (t != null) q = q.Where(l => l.JournalEntry.EntryDate <= t);
            var rows = await q.OrderBy(l => l.JournalEntry.EntryDate).ThenBy(l => l.JournalEntryId).ThenBy(l => l.Id)
                .Select(l => new
                {
                    l.JournalEntry.EntryDate, l.JournalEntry.DocumentType, l.JournalEntry.ReferenceNumber, l.JournalEntry.DocumentNumber,
                    EntryDesc = l.JournalEntry.Description, LineDesc = l.Description, l.DebitLocal, l.CreditLocal
                }).ToListAsync(ct);
            var running = Sign(kind, signedOpening);
            st.OpeningBalance = running;
            foreach (var r in rows)
            {
                running += Sign(kind, r.DebitLocal - r.CreditLocal);
                st.Lines.Add(new StatementLine
                {
                    Date = r.EntryDate, DocumentType = DocLabel(r.DocumentType),
                    DocumentNumber = string.IsNullOrEmpty(r.ReferenceNumber) ? r.DocumentNumber : r.ReferenceNumber!,
                    Description = r.EntryDesc ?? r.LineDesc ?? string.Empty, Debit = r.DebitLocal, Credit = r.CreditLocal, Balance = running
                });
            }
            st.TotalDebit = rows.Sum(r => r.DebitLocal); st.TotalCredit = rows.Sum(r => r.CreditLocal);
            st.ClosingBalance = running;
            return st;
        }

        // ============================================================================================
        // متبقي الفاتورة: صافي - المدفوع عند الإنشاء - سندات معتمدة غير معكوسة - تخفيض المرتجعات المعتمدة (لا يقل عن صفر).
        // يُستدعى داخل معاملة الاعتماد بعد قفل KATA_Stock، ويُخزَّن في RemainingAmount (مشتق بالكامل ويمكن إعادة احتسابه).
        // ============================================================================================
        internal static async Task RecomputeSalesInvoiceAsync(DBContext db, int invoiceId, CancellationToken ct)
        {
            var inv = await db.SalesInvoices.FirstAsync(i => i.Id == invoiceId, ct);
            var vouchers = await db.VoucherAllocations.Where(a => a.SalesInvoiceId == invoiceId && a.Voucher.Status == DocumentStatus.Posted).SumAsync(a => a.Amount, ct);
            var returns = await db.SalesReturns.Where(r => r.OriginalInvoiceId == invoiceId && r.Status == DocumentStatus.Posted).SumAsync(r => r.RemainingAmount, ct);
            inv.RemainingAmount = Math.Max(0m, MoneyMath.RoundAmount(inv.NetTotal - inv.PaidAmount - vouchers - returns));
        }

        internal static async Task RecomputePurchaseInvoiceAsync(DBContext db, int invoiceId, CancellationToken ct)
        {
            var inv = await db.PurchaseInvoices.FirstAsync(i => i.Id == invoiceId, ct);
            var vouchers = await db.VoucherAllocations.Where(a => a.PurchaseInvoiceId == invoiceId && a.Voucher.Status == DocumentStatus.Posted).SumAsync(a => a.Amount, ct);
            var returns = await db.PurchaseReturns.Where(r => r.OriginalInvoiceId == invoiceId && r.Status == DocumentStatus.Posted).SumAsync(r => r.RemainingAmount, ct);
            inv.RemainingAmount = Math.Max(0m, MoneyMath.RoundAmount(inv.NetTotal - inv.PaidAmount - vouchers - returns));
        }
    }
}
