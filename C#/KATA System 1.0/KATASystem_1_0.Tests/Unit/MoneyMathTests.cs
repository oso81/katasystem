using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.ViewModel;
using KATASystem_1_0.ViewModel.Accounting_VM;
using KATASystem_1_0.ViewModel.Sales_VM;
using KATASystem_1_0.ViewModel.Warehouse_VM;

namespace KATASystem_1_0.Tests.Unit
{
    [TestClass]
    public class MoneyMathTests
    {
        [TestMethod]
        [DataRow("10.1235", "10.124")]
        [DataRow("10.1234", "10.123")]
        [DataRow("10.1245", "10.125")]   // AwayFromZero (NOT Banker's rounding)
        [DataRow("-10.1245", "-10.125")]
        [DataRow("0.0005", "0.001")]
        public void RoundAmount_UsesAwayFromZero3Decimals(string input, string expected)
        {
            var actual = MoneyMath.RoundAmount(decimal.Parse(input, System.Globalization.CultureInfo.InvariantCulture));
            Assert.AreEqual(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), actual);
        }

        [TestMethod]
        public void RoundAmount_Custom2Decimals_WorksProperly()
        {
            Assert.AreEqual(125.56m, MoneyMath.RoundAmount(125.555m, 2));
            Assert.AreEqual(125.55m, MoneyMath.RoundAmount(125.554m, 2));
        }

        [TestMethod]
        public void RoundPrice_Preserves6Decimals()
        {
            var unitCost = 1000m / 3m;
            Assert.AreEqual(333.333333m, MoneyMath.RoundPrice(unitCost));
            Assert.AreEqual(0.123457m, MoneyMath.RoundPrice(0.1234565m));
        }

        [TestMethod]
        public void LineTotal_CalculatesQuantityPriceDiscountTax_Accurately()
        {
            // 3 units × 150.500 - 25.250 discount + 63.9375 tax = 490.1875 -> 490.188
            var total = MoneyMath.LineTotal(3m, 150.500m, 25.250m, 63.9375m);
            Assert.AreEqual(490.188m, total);
        }

        [TestMethod]
        public void LineTotal_ZeroDiscountAndTax_MatchesExactProduct()
        {
            Assert.AreEqual(1200.000m, MoneyMath.LineTotal(12m, 100m));
        }

        [TestMethod]
        public void ToLocal_ConvertsForeignCurrencyWithExchangeRate()
        {
            // 250 USD × 535.25 = 133,812.500 YER
            Assert.AreEqual(133812.500m, MoneyMath.ToLocal(250m, 535.25m));
            // Fractional conversion rounding check
            Assert.AreEqual(33.334m, MoneyMath.ToLocal(10m, 3.33335m));
        }

        [TestMethod]
        public void BalanceDifference_DetectsBalancedAndImbalancedEntries()
        {
            Assert.AreEqual(0m, MoneyMath.BalanceDifference(1500.250m, 1500.250m));
            Assert.AreEqual(0.005m, MoneyMath.BalanceDifference(1500.255m, 1500.250m));
            Assert.AreEqual(-10.500m, MoneyMath.BalanceDifference(100m, 110.500m));
        }

        [TestMethod]
        public void OverflowBounds_HugeQuantityPriceRateTotal_ThrowValidationExceptionInsteadOfOverflow()
        {
            // السيناريو المبلّغ عنه: كمية 999999999999999999 × سعر 50
            var ex1 = Assert.ThrowsException<ValidationException>(() => MoneyMath.LineTotal(999999999999999999m, 50m));
            StringAssert.Contains(ex1.Message, "الحد الأقصى");

            // تجاوز حد C# decimal نفسه
            var ex2 = Assert.ThrowsException<ValidationException>(() => MoneyMath.LineTotal(decimal.MaxValue, 50m));
            StringAssert.Contains(ex2.Message, "الحد الأقصى");

            // كمية وسعر كلٌ منهما ضمن الحد لكن حاصل ضربهما يتجاوز MaxAmount
            var ex3 = Assert.ThrowsException<ValidationException>(() => MoneyMath.LineTotal(100_000_000m, 50_000m));
            StringAssert.Contains(ex3.Message, "الحد الأقصى");

            // تحويل عملة أجنبية يتجاوز MaxAmount
            var ex4 = Assert.ThrowsException<ValidationException>(() => MoneyMath.ToLocal(5_000_000_000m, 500m));
            StringAssert.Contains(ex4.Message, "الحد الأقصى");

            var ex5 = Assert.ThrowsException<ValidationException>(() => MoneyMath.ToLocal(decimal.MaxValue, 2m));
            StringAssert.Contains(ex5.Message, "الحد الأقصى");

            // كمية أساسية تتجاوز decimal(18,6)
            var ex6 = Assert.ThrowsException<ValidationException>(() => MoneyMath.SafeBaseQuantity(200_000_000m, 10_000m));
            StringAssert.Contains(ex6.Message, "الحد الأقصى");

            // آخر سعر شراء أو تكلفة تتجاوز decimal(18,6)
            var ex7 = Assert.ThrowsException<ValidationException>(() => MoneyMath.SafeMultiplyPrice(10_000_000_000m, 500m));
            StringAssert.Contains(ex7.Message, "الحد الأقصى");

            // مجموع مبلغين يتجاوز MaxAmount
            var ex8 = Assert.ThrowsException<ValidationException>(() => MoneyMath.SafeAddAmount(600_000_000_000m, 600_000_000_000m));
            StringAssert.Contains(ex8.Message, "الحد الأقصى");
        }

        [TestMethod]
        public void TryHelpers_And_UiRowModels_NeverThrowOverflowExceptionOnAbsurdInputs()
        {
            Assert.IsFalse(MoneyMath.TryLineTotal(999999999999999999m, 50m, 0m, 0m, out _));
            Assert.IsFalse(MoneyMath.TryLineTotal(decimal.MaxValue, 50m, 0m, 0m, out _));
            Assert.IsFalse(MoneyMath.TryAutoTax(999999999999999999m, 50m, 0m, 15m, out _));
            Assert.IsFalse(MoneyMath.TryToLocal(5_000_000_000m, 500m, out _));
            Assert.IsFalse(MoneyMath.TryStockQuantity(200_000_000m, 10_000m, out _));

            // أسطر الواجهات لا تنهار عند إدخال أرقام ضخمة
            var pRow = new PurchaseLineRow { TaxRate = 15m, UnitPrice = 50m };
            pRow.OrderedQuantity = 999999999999999999m;
            Assert.AreEqual(0m, pRow.LineTotal);
            pRow.OrderedQuantity = decimal.MaxValue;
            Assert.AreEqual(0m, pRow.LineTotal);

            var sRow = new SalesLineRow { TaxRate = 15m, UnitPrice = 50m };
            sRow.OrderedQuantity = 999999999999999999m;
            Assert.AreEqual(0m, sRow.LineTotal);

            var prRow = new ReturnLineRow { UnitPrice = 50m, DiscountPerUnit = 2m, TaxPerUnit = 5m };
            prRow.ReturnQuantity = 999999999999999999m;
            Assert.IsTrue(prRow.HasOverflow);
            Assert.AreEqual(0m, prRow.LineTotal);

            var srRow = new SalesReturnLineRow { UnitPrice = 50m, DiscountPerUnit = 2m, TaxPerUnit = 5m };
            srRow.ReturnQuantity = decimal.MaxValue;
            Assert.IsTrue(srRow.HasOverflow);
            Assert.AreEqual(0m, srRow.LineTotal);

            var jRow = new JournalRow();
            jRow.ApplyCurrency(new Currency { Id = 2, Code = "USD", ExchangeRate = 535m, IsBase = false });
            jRow.ForeignDebit = 999999999999999999m;
            Assert.IsTrue(jRow.HasOverflow);
            Assert.AreEqual(0m, jRow.LocalDebit);

            var stRow = new StockDocRow { SelectedUnit = new StockUnitOption { ItemUnitId = 1, ConversionFactor = 1000m } };
            stRow.Quantity = 999999999999999999m;
            Assert.IsTrue(stRow.HasOverflow);
            Assert.AreEqual(0m, stRow.NetQuantity);
        }
    }
}
