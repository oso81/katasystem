using KATASystem_1_0.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace KATA__System_1._0_Data
{
    // الدفعة 3: دليل الحسابات
    public partial class DBContext
    {
        public DbSet<Account> Accounts { get; set; }
        public DbSet<AccountingSetting> AccountingSettings { get; set; }

        partial void ConfigureB3(ModelBuilder mb)
        {
            mb.Entity<Account>(e =>
            {
                e.ToTable("Accounts");
                e.HasIndex(x => x.AccountNumber).IsUnique();
                e.HasOne(x => x.Parent).WithMany().HasForeignKey(x => x.ParentId);
                e.HasOne(x => x.Currency).WithMany().HasForeignKey(x => x.CurrencyId);
                e.HasData(SeedAccounts());
            });

            mb.Entity<AccountingSetting>(e =>
            {
                e.ToTable("AccountingSettings");
                foreach (var col in new[]
                {
                    nameof(AccountingSetting.CashAccountId), nameof(AccountingSetting.BankAccountId), nameof(AccountingSetting.CustomersAccountId),
                    nameof(AccountingSetting.SuppliersAccountId), nameof(AccountingSetting.InventoryAccountId), nameof(AccountingSetting.SalesAccountId),
                    nameof(AccountingSetting.SalesReturnAccountId), nameof(AccountingSetting.SalesDiscountAccountId), nameof(AccountingSetting.PurchaseDiscountAccountId),
                    nameof(AccountingSetting.CostOfGoodsSoldAccountId), nameof(AccountingSetting.InputTaxAccountId), nameof(AccountingSetting.OutputTaxAccountId),
                    nameof(AccountingSetting.InventoryAdjustmentAccountId)
                })
                {
                    e.HasOne(typeof(Account)).WithMany().HasForeignKey(col);
                }
                e.HasData(new AccountingSetting
                {
                    Id = 1, CashAccountId = 3, BankAccountId = 4, CustomersAccountId = 5, InventoryAccountId = 6, InputTaxAccountId = 7,
                    SuppliersAccountId = 11, OutputTaxAccountId = 12, SalesAccountId = 18, SalesReturnAccountId = 19,
                    PurchaseDiscountAccountId = 20, CostOfGoodsSoldAccountId = 22, SalesDiscountAccountId = 23, InventoryAdjustmentAccountId = 25
                });
            });
        }

        // دليل الحسابات الأساسي (يمكن تعديله وإضافة عليه من الشاشة)
        private static Account[] SeedAccounts()
        {
            Account A(int id, string no, string name, int? parent, int level, AccountType type, AccountCategory cat, FinalReportType rep, AccountNature nature) =>
                new Account
                {
                    Id = id, AccountNumber = no, Name = name, ParentId = parent, Level = level, AccountType = type,
                    Category = cat, FinalReport = rep, Nature = nature, CreatedAt = new DateTime(2026, 12, 5)
                };
            const AccountType M = AccountType.Main, S = AccountType.Sub;
            const FinalReportType BS = FinalReportType.BalanceSheet, IS = FinalReportType.IncomeStatement;
            const AccountNature D = AccountNature.Debit, C = AccountNature.Credit;
            return new[]
            {
                A(1, "1", "الأصول", null, 1, M, AccountCategory.Assets, BS, D),
                A(2, "11", "الأصول المتداولة", 1, 2, M, AccountCategory.Assets, BS, D),
                A(3, "1101", "الصندوق", 2, 3, S, AccountCategory.Assets, BS, D),
                A(4, "1102", "البنك", 2, 3, S, AccountCategory.Assets, BS, D),
                A(5, "1103", "العملاء", 2, 3, S, AccountCategory.Assets, BS, D),
                A(6, "1104", "المخزون", 2, 3, S, AccountCategory.Assets, BS, D),
                A(7, "1105", "ضريبة المدخلات", 2, 3, S, AccountCategory.Assets, BS, D),
                A(8, "12", "الأصول الثابتة", 1, 2, M, AccountCategory.Assets, BS, D),
                A(9, "2", "الخصوم", null, 1, M, AccountCategory.Liabilities, BS, C),
                A(10, "21", "الخصوم المتداولة", 9, 2, M, AccountCategory.Liabilities, BS, C),
                A(11, "2101", "الموردون", 10, 3, S, AccountCategory.Liabilities, BS, C),
                A(12, "2102", "ضريبة المخرجات", 10, 3, S, AccountCategory.Liabilities, BS, C),
                A(13, "2103", "مصروفات مستحقة", 10, 3, S, AccountCategory.Liabilities, BS, C),
                A(14, "3", "حقوق الملكية", null, 1, M, AccountCategory.Equity, BS, C),
                A(15, "3101", "رأس المال", 14, 2, S, AccountCategory.Equity, BS, C),
                A(16, "3102", "الأرباح المحتجزة", 14, 2, S, AccountCategory.Equity, BS, C),
                A(17, "4", "الإيرادات", null, 1, M, AccountCategory.Revenue, IS, C),
                A(18, "4101", "المبيعات", 17, 2, S, AccountCategory.Revenue, IS, C),
                A(19, "4102", "مردودات المبيعات", 17, 2, S, AccountCategory.Revenue, IS, D),
                A(20, "4103", "الخصم المكتسب", 17, 2, S, AccountCategory.Revenue, IS, C),
                A(21, "5", "المصروفات", null, 1, M, AccountCategory.Expenses, IS, D),
                A(22, "5101", "تكلفة البضاعة المباعة", 21, 2, S, AccountCategory.Expenses, IS, D),
                A(23, "5102", "الخصم المسموح به", 21, 2, S, AccountCategory.Expenses, IS, D),
                A(24, "5103", "مصروفات عمومية وإدارية", 21, 2, S, AccountCategory.Expenses, IS, D),
                A(25, "5104", "فروقات الجرد", 21, 2, S, AccountCategory.Expenses, IS, D),
            };
        }
    }
}
