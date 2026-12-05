using KATASystem_1_0.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace KATA__System_1._0_Data
{
    // B8: تجميد معامل التحويل والتكلفة في بنود المستندات (في الموديل) + قيد حماية على سطور القيود
    public partial class DBContext
    {
        private static void ConfigureB8(ModelBuilder modelBuilder)
        {
            // سطر القيد: مبالغ غير سالبة، ولا يكون مدين ودائن معاً في نفس السطر (بالعملة المحلية والأجنبية)
            modelBuilder.Entity<JournalEntryLine>().ToTable("JournalEntryLines", t =>
                t.HasCheckConstraint("CK_JournalEntryLines_DebitCredit",
                    "[DebitLocal] >= 0 AND [CreditLocal] >= 0 AND [DebitForeign] >= 0 AND [CreditForeign] >= 0 " +
                    "AND NOT ([DebitLocal] > 0 AND [CreditLocal] > 0) " +
                    "AND NOT ([DebitForeign] > 0 AND [CreditForeign] > 0)"));
        }
    }
}
