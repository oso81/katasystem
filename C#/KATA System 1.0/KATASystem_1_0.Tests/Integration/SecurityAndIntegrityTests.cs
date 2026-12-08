using System.Diagnostics;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;

namespace KATASystem_1_0.Tests.Integration
{
    [TestClass]
    public class SecurityAndIntegrityTests
    {
        [TestMethod]
        public async Task RolePermissions_EnforceAccessControl_AndAccountLockoutWorks()
        {
            await using var env = await TestEnvironment.CreateAsync();

            // 1) إنشاء دور محدود (مشاهدة المبيعات فقط بدون ترحيل وبدون تقارير مالية)
            int limitedRoleId = await env.Users.AddRoleAsync("كاشير محدود", "دور لاختبار الصلاحيات");
            await env.Users.SavePermissionsAsync(limitedRoleId, new[]
            {
                new PermissionRow { ScreenKey = "Sales.SalesInvoice", CanView = true, CanAdd = true, CanPost = false },
                new PermissionRow { ScreenKey = "Accounting.FinancialReports", CanView = false }
            });

            int cashierId = await env.Users.SaveUserAsync(new UserListItem
            {
                UserName = "cashier01",
                FullName = "كاشير تجريبي",
                RoleId = limitedRoleId,
                IsActive = true
            }, "Cashier@123");

            // 2) ضبط سياسة القفل بـ 3 محاولات فاشلة ثم اختبار قفل الحساب تلقائياً
            var policy = await env.Auth.GetPolicyAsync();
            policy.EnableLockout = true;
            policy.MaxFailedAttempts = 3;
            policy.LockoutMinutes = 10;
            await env.Auth.SavePolicyAsync(policy);

            await env.Auth.LogoutAsync();

            var fail1 = await env.Auth.LoginAsync("cashier01", "Wrong1");
            var fail2 = await env.Auth.LoginAsync("cashier01", "Wrong2");
            var fail3 = await env.Auth.LoginAsync("cashier01", "Wrong3");
            Assert.IsFalse(fail1.Success);
            Assert.IsFalse(fail2.Success);
            Assert.IsFalse(fail3.Success);
            StringAssert.Contains(fail3.Error, "قفل الحساب");

            // حتى مع كلمة المرور الصحيحة يجب أن يرفض الدخول أثناء القفل
            var blocked = await env.Auth.LoginAsync("cashier01", "Cashier@123");
            Assert.IsFalse(blocked.Success);
            StringAssert.Contains(blocked.Error, "مقفل");

            // 3) المدير يفك القفل بإعادة حفظ التفعيل ثم يسجل الكاشير دخوله ويُختبر منع الصلاحيات
            var adminRelogin = await env.Auth.LoginAsync("admin", "Admin@123");
            Assert.IsTrue(adminRelogin.Success);
            await env.Users.SaveUserAsync(new UserListItem
            {
                Id = cashierId,
                UserName = "cashier01",
                FullName = "كاشير تجريبي",
                RoleId = limitedRoleId,
                IsActive = true
            }, null);

            await env.Auth.LogoutAsync();
            var cashierLogin = await env.Auth.LoginAsync("cashier01", "Cashier@123");
            Assert.IsTrue(cashierLogin.Success);

            // يجب رفض وصول الكاشير إلى ميزان المراجعة وفواتير المشتريات
            await Assert.ThrowsExceptionAsync<ValidationException>(() =>
                env.FinancialReports.GetTrialBalanceAsync(null, DateTime.Today, null));
            await Assert.ThrowsExceptionAsync<ValidationException>(() =>
                env.Purchases.GetLookupsAsync());
        }

        [TestMethod]
        public async Task ChartOfAccounts_GeneratesSequentialCodes_AndPreventsDeletingUsedAccount()
        {
            await using var env = await TestEnvironment.CreateAsync();

            var all = await env.Accounts.GetAllAsync();
            var parentAssets = all.First(a => a.AccountType == AccountType.Main && a.Category == AccountCategory.Assets && a.Level == 2);
            var suggestedCode = await env.Accounts.GenerateNextCodeAsync(parentAssets.Id);
            Assert.IsTrue(suggestedCode.StartsWith(parentAssets.AccountNumber, StringComparison.Ordinal));

            int newAccId = await env.Accounts.SaveAsync(new Account
            {
                AccountNumber = suggestedCode,
                Name = "صندوق فرعي اختباري",
                ParentId = parentAssets.Id,
                Level = parentAssets.Level + 1,
                AccountType = AccountType.Sub,
                Category = parentAssets.Category,
                FinalReport = parentAssets.FinalReport,
                Nature = AccountNature.Debit,
                CurrencyId = 1,
                IsActive = true
            });

            // ترحيل قيد على الحساب الجديد
            var otherSub = all.First(a => a.AccountType == AccountType.Sub && a.IsActive && a.Id != newAccId);
            await env.Journals.SaveAsync(new JournalDto
            {
                Date = DateTime.Today,
                Description = "حركة لاختبار حماية الحذف",
                Lines = new List<JournalLineDto>
                {
                    new() { AccountId = newAccId, CurrencyId = 1, ExchangeRate = 1m, Debit = 150m },
                    new() { AccountId = otherSub.Id, CurrencyId = 1, ExchangeRate = 1m, Credit = 150m }
                }
            }, post: true);

            Assert.IsTrue(await env.Accounts.HasMovementsAsync(newAccId));
            Assert.AreEqual(150m, await env.Accounts.GetBalanceAsync(newAccId));

            // منع حذف الحساب لأن عليه حركات
            await Assert.ThrowsExceptionAsync<ValidationException>(() => env.Accounts.DeleteAsync(newAccId));
        }

        [TestMethod]
        public async Task PerformanceSanity_BulkItemsAndIndexedQueriesStayFast()
        {
            await using var env = await TestEnvironment.CreateAsync();

            // إدراج 250 صنفاً دفعة واحدة مع وحدات وأرصدة للتحقق من أداء الفهارس وتقرير تقييم المخزون
            await using (var db = await env.Factory.CreateDbContextAsync())
            {
                for (int i = 1; i <= 250; i++)
                {
                    var item = new Item
                    {
                        Code = $"PERF-{i:D4}",
                        Name = $"صنف اختبار أداء رقم {i}",
                        CategoryId = 1,
                        DefaultWarehouseId = 1,
                        IsActive = true,
                        Units = new List<ItemUnit>
                        {
                            new() { UnitId = 1, ConversionFactor = 1m, IsDefault = true, PurchasePrice = 10m + i, RetailPrice = 20m + i }
                        }
                    };
                    db.Items.Add(item);
                }
                await db.SaveChangesAsync();

                var ids = db.Items.Where(x => x.Code.StartsWith("PERF-")).Select(x => x.Id).ToList();
                foreach (var id in ids)
                    db.StockBalances.Add(new StockBalance { ItemId = id, WarehouseId = 1, Quantity = 10m, AverageCost = 25m });
                await db.SaveChangesAsync();
            }

            var sw = Stopwatch.StartNew();
            var valuation = await env.OperationalReports.GetStockValuationReportAsync(1, null, null);
            var balances = await env.Stock.GetBalancesAsync(1, null, null);
            sw.Stop();

            Assert.AreEqual(250, valuation.TotalItemsCount);
            Assert.AreEqual(2500m, valuation.TotalStockQuantity);
            Assert.AreEqual(2500m * 25m, valuation.TotalInventoryValue);
            Assert.AreEqual(250, balances.Count);
            Assert.IsTrue(sw.ElapsedMilliseconds < 5000, $"Indexed report queries took too long: {sw.ElapsedMilliseconds} ms");
        }
    }
}
