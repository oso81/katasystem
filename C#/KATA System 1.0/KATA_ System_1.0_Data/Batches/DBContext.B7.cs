using KATASystem_1_0.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace KATA__System_1._0_Data
{
    // B7: تعديلات بعد مراجعة المرحلة 1: دقة الأسعار والكميات 6 خانات + رمز التزامن RowVersion
    public partial class DBContext
    {
        // أسماء الخصائص التي تحتاج دقة 6 خانات (الأسعار، التكاليف، الكميات، معاملات التحويل، أسعار الصرف)
        private static readonly HashSet<string> HighPrecision = new()
        {
            "Quantity", "BaseQuantity", "ReceivedQuantity", "NetQuantity", "SystemQuantity", "ActualQuantity", "Difference",
            "MinQuantity", "MaxQuantity", "ConversionFactor", "ExchangeRate",
            "UnitPrice", "UnitCost", "PurchasePrice", "WholesalePrice", "RetailPrice", "LastPurchasePrice"
        };

        private static void ConfigureB7(ModelBuilder modelBuilder)
        {
            foreach (var entity in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in entity.GetProperties())
                {
                    if (p.ClrType == typeof(decimal) && HighPrecision.Contains(p.Name))
                    {
                        p.SetPrecision(18);
                        p.SetScale(6);
                    }
                    if (p.Name == "RowVersion" && p.ClrType == typeof(byte[]))
                    {
                        p.IsConcurrencyToken = true;
                        p.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.OnAddOrUpdate;
                        p.SetColumnType("rowversion");
                    }
                }
            }
        }
    }
}
