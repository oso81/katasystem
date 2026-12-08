using KATASystem_1_0.Core.Services;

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
    }
}
