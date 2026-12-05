using KATASystem_1_0.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace KATA__System_1._0_Data
{
    // الدفعة 2: المستخدمون والصلاحيات
    public partial class DBContext
    {
        public DbSet<User> Users { get; set; }
        public DbSet<Role> Roles { get; set; }
        public DbSet<UserRole> UserRoles { get; set; }
        public DbSet<RolePermission> RolePermissions { get; set; }

        partial void ConfigureB2(ModelBuilder mb)
        {
            mb.Entity<User>(e =>
            {
                e.ToTable("Users");
                e.HasIndex(x => x.UserName).IsUnique();
                // المستخدم الأول: admin / كلمة المرور الأولية Admin@123 (مخزنة كـ PBKDF2). يُجبر على تغييرها عند أول دخول
                e.HasData(new User
                {
                    Id = 1,
                    UserName = "admin",
                    FullName = "مدير النظام",
                    PasswordHash = "PBKDF2$100000$S0FUQVNZU1RTQUxUMDEyMw==$VW0eplQU6LYdoPgzl7O5nqNzgGsFkX1IO+gmPcHuWc4=",
                    IsActive = true,
                    MustChangePassword = true,
                    CreatedAt = new DateTime(2026, 12, 5)
                });
            });

            mb.Entity<Role>(e =>
            {
                e.ToTable("Roles");
                e.HasIndex(x => x.Name).IsUnique();
                e.HasData(new Role { Id = 1, Name = "مدير النظام", Description = "كل الصلاحيات", IsSystem = true });
            });

            mb.Entity<UserRole>(e =>
            {
                e.ToTable("UserRoles");
                e.HasKey(x => new { x.UserId, x.RoleId });
                e.HasOne(x => x.User).WithMany(u => u.UserRoles).HasForeignKey(x => x.UserId);
                e.HasOne(x => x.Role).WithMany(r => r.UserRoles).HasForeignKey(x => x.RoleId);
                e.HasData(new { UserId = 1, RoleId = 1 });
            });

            mb.Entity<RolePermission>(e =>
            {
                e.ToTable("RolePermissions");
                e.HasIndex(x => new { x.RoleId, x.ScreenKey }).IsUnique();
                e.HasOne(x => x.Role).WithMany(r => r.Permissions).HasForeignKey(x => x.RoleId);
                // مدير النظام: كل الشاشات بكل الصلاحيات
                e.HasData(ScreenKeys.All.Select((key, i) => new
                {
                    Id = i + 1,
                    RoleId = 1,
                    ScreenKey = key,
                    CanView = true, CanAdd = true, CanEdit = true, CanDelete = true, CanPrint = true, CanPost = true, CanViewCost = true
                }));
            });
        }
    }
}
