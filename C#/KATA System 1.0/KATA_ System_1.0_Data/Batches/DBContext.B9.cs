using KATASystem_1_0.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace KATA__System_1._0_Data
{
    // B9 (المرحلة 2، الدفعة 1): صلاحية CanViewCost، IsActive للوحدات، قيد اتجاه المدين/الدائن بين المحلي والأجنبي،
    // وقاعدة "تعديل بند يلمس رأس المستند" حتى يعمل فحص التزامن RowVersion.
    public partial class DBContext
    {
        private static void ConfigureB9(ModelBuilder modelBuilder)
        {
            // لا يكون السطر مدينًا (محلي أو أجنبي) ودائنًا (محلي أو أجنبي) في نفس الوقت
            modelBuilder.Entity<JournalEntryLine>().ToTable("JournalEntryLines", t =>
                t.HasCheckConstraint("CK_JournalEntryLines_Direction",
                    "NOT (([DebitLocal] > 0 OR [DebitForeign] > 0) AND ([CreditLocal] > 0 OR [CreditForeign] > 0))"));
        }

        /// <summary>
        /// أي إضافة أو تعديل أو حذف لبند (سطر فاتورة، سطر قيد، ...) يجعل رأس المستند "معدّلاً" أيضاً،
        /// فيُفحص RowVersion الخاص بالرأس ولا يضيع تعديل مستخدم آخر بصمت.
        /// الشرط: الرأس يكون محمّلاً في نفس السياق (Include) عند تعديل البنود.
        /// </summary>
        private void TouchHeadersOfChangedLines()
        {
            var lineEntries = ChangeTracker.Entries()
                .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                .ToList();

            foreach (var entry in lineEntries)
            {
                foreach (var reference in entry.References)
                {
                    var fk = reference.Metadata is Microsoft.EntityFrameworkCore.Metadata.INavigation nav ? nav.ForeignKey : null;
                    if (fk == null || fk.DeleteBehavior != DeleteBehavior.Cascade || fk.DeclaringEntityType != entry.Metadata)
                        continue;

                    var header = reference.TargetEntry;
                    if (header == null || header.State != EntityState.Unchanged) continue;
                    if (header.Metadata.FindProperty("RowVersion") == null) continue;

                    header.State = EntityState.Modified;
                    var updated = header.Metadata.FindProperty("UpdatedAt");
                    if (updated != null && updated.ClrType == typeof(DateTime?))
                        header.Property("UpdatedAt").CurrentValue = DateTime.Now;
                }
            }
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            TouchHeadersOfChangedLines();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            TouchHeadersOfChangedLines();
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
    }
}
