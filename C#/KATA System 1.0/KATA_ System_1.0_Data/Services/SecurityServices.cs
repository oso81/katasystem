using System.Text.Json;
using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace KATASystem_1_0_Data.Services
{
    internal static class PasswordRules
    {
        /// <summary>يتحقق من كلمة المرور الجديدة حسب سياسة الأمان. يرمي ValidationException برسالة عربية.</summary>
        public static void Check(string password, SecurityPolicy p)
        {
            if (string.IsNullOrEmpty(password) || password.Length < p.MinPasswordLength)
                throw new ValidationException($"كلمة المرور يجب ألا تقل عن {p.MinPasswordLength} أحرف.");
            if (p.RequireAlphanumeric && !(password.Any(char.IsLetter) && password.Any(char.IsDigit)))
                throw new ValidationException("كلمة المرور يجب أن تحتوي على حروف وأرقام.");
        }
    }

    public class AuthService : IAuthService
    {
        private readonly IDbContextFactory<DBContext> _factory;
        private readonly ISettingsService _settings;
        private readonly IAuditService _audit;
        private readonly ICurrentUser _current;
        private readonly IPermissionService _perm;

        public AuthService(IDbContextFactory<DBContext> factory, ISettingsService settings, IAuditService audit,
                           ICurrentUser current, IPermissionService perm)
        { _factory = factory; _settings = settings; _audit = audit; _current = current; _perm = perm; }

        private static bool B(Dictionary<string, string> d, string k, bool def) => d.TryGetValue(k, out var v) && bool.TryParse(v, out var b) ? b : def;
        private static int I(Dictionary<string, string> d, string k, int def) => d.TryGetValue(k, out var v) && int.TryParse(v, out var i) ? i : def;

        public async Task<SecurityPolicy> GetPolicyAsync(CancellationToken ct = default)
        {
            var d = await _settings.GetGroupAsync(SecuritySettingKeys.Group, ct);
            return new SecurityPolicy
            {
                MinPasswordLength = I(d, SecuritySettingKeys.MinPasswordLength, 6),
                RequireAlphanumeric = B(d, SecuritySettingKeys.RequireAlphanumeric, false),
                RequirePeriodicChange = B(d, SecuritySettingKeys.RequirePeriodicChange, false),
                EnableLockout = B(d, SecuritySettingKeys.EnableLockout, true),
                MaxFailedAttempts = I(d, SecuritySettingKeys.MaxFailedAttempts, 5),
                LockoutMinutes = I(d, SecuritySettingKeys.LockoutMinutes, 15),
                EnableAutoLogout = B(d, SecuritySettingKeys.EnableAutoLogout, false),
                IdleLogoutMinutes = I(d, SecuritySettingKeys.IdleLogoutMinutes, 30),
                PreventConcurrentSessions = B(d, SecuritySettingKeys.PreventConcurrentSessions, false),
            };
        }

        public async Task SavePolicyAsync(SecurityPolicy p, CancellationToken ct = default)
        {
            if (!_perm.Can("Settings.UsersPermissions", PermissionAction.Edit)) throw new ValidationException("ليست لديك صلاحية تعديل إعدادات الأمان.");
            if (p.MinPasswordLength < 4 || p.MinPasswordLength > 64) throw new ValidationException("الحد الأدنى لطول كلمة المرور بين 4 و 64.");
            if (p.MaxFailedAttempts < 3 || p.MaxFailedAttempts > 20) throw new ValidationException("عدد المحاولات الفاشلة بين 3 و 20.");
            if (p.LockoutMinutes < 1 || p.LockoutMinutes > 1440) throw new ValidationException("مدة القفل بين 1 و 1440 دقيقة.");
            if (p.IdleLogoutMinutes < 1 || p.IdleLogoutMinutes > 600) throw new ValidationException("مدة الخمول بين 1 و 600 دقيقة.");
            await _settings.SaveGroupAsync(SecuritySettingKeys.Group, new Dictionary<string, string>
            {
                [SecuritySettingKeys.MinPasswordLength] = p.MinPasswordLength.ToString(),
                [SecuritySettingKeys.RequireAlphanumeric] = p.RequireAlphanumeric.ToString(),
                [SecuritySettingKeys.RequirePeriodicChange] = p.RequirePeriodicChange.ToString(),
                [SecuritySettingKeys.EnableLockout] = p.EnableLockout.ToString(),
                [SecuritySettingKeys.MaxFailedAttempts] = p.MaxFailedAttempts.ToString(),
                [SecuritySettingKeys.LockoutMinutes] = p.LockoutMinutes.ToString(),
                [SecuritySettingKeys.EnableAutoLogout] = p.EnableAutoLogout.ToString(),
                [SecuritySettingKeys.IdleLogoutMinutes] = p.IdleLogoutMinutes.ToString(),
                [SecuritySettingKeys.PreventConcurrentSessions] = p.PreventConcurrentSessions.ToString(),
            }, ct);
            await _audit.LogAsync(AuditAction.Update, "Settings.UsersPermissions", "SecurityPolicy", null, null, JsonSerializer.Serialize(p), force: true);
        }

        private static readonly string DummyHash = PasswordHasher.Hash("dummy-password-for-timing");
        private const string Generic = "اسم المستخدم أو كلمة المرور غير صحيحة.";

        public async Task<LoginResult> LoginAsync(string userName, string password, CancellationToken ct = default)
        {
            userName = (userName ?? string.Empty).Trim();
            if (userName.Length == 0 || string.IsNullOrEmpty(password))
                return new LoginResult { Error = "أدخل اسم المستخدم وكلمة المرور." };

            var policy = await GetPolicyAsync(ct);
            await using var db = await _factory.CreateDbContextAsync(ct);
            var user = await db.Users.FirstOrDefaultAsync(u => u.UserName == userName, ct);
            if (user == null)
            {
                PasswordHasher.Verify(password, DummyHash, out _);   // نفس زمن التحقق حتى لا يُكشف وجود الاسم من فارق الزمن
                await _audit.LogAsync(AuditAction.LoginFailed, null, nameof(User), null, notes: "مستخدم غير موجود: " + userName, force: true);
                return new LoginResult { Error = Generic };
            }

            if (user.LockedUntil.HasValue && user.LockedUntil.Value > DateTime.Now)
            {
                var mins = (int)Math.Ceiling((user.LockedUntil.Value - DateTime.Now).TotalMinutes);
                await _audit.LogAsync(AuditAction.LoginFailed, null, nameof(User), user.Id.ToString(), notes: "محاولة دخول والحساب مقفل", force: true);
                return new LoginResult { Error = $"الحساب مقفل مؤقتاً بسبب محاولات فاشلة. حاول بعد {mins} دقيقة." };
            }

            var ok = PasswordHasher.Verify(password, user.PasswordHash, out var rehash);
            if (!ok)
            {
                user.FailedLoginCount++;
                string? msg = null;
                if (policy.EnableLockout && user.FailedLoginCount >= policy.MaxFailedAttempts)
                {
                    user.LockedUntil = DateTime.Now.AddMinutes(policy.LockoutMinutes);
                    user.FailedLoginCount = 0;
                    msg = $"تم قفل الحساب {policy.LockoutMinutes} دقيقة بسبب المحاولات الفاشلة.";
                }
                await db.SaveChangesAsync(ct);
                await _audit.LogAsync(AuditAction.LoginFailed, null, nameof(User), user.Id.ToString(), notes: msg ?? "كلمة مرور خاطئة", force: true);
                return new LoginResult { Error = msg ?? Generic };
            }

            if (!user.IsActive)
            {
                await _audit.LogAsync(AuditAction.LoginFailed, null, nameof(User), user.Id.ToString(), notes: "حساب موقوف", force: true);
                return new LoginResult { Error = "هذا الحساب موقوف. راجع مدير النظام." };
            }

            user.FailedLoginCount = 0;
            user.LockedUntil = null;
            user.LastLoginAt = DateTime.Now;
            if (rehash) user.PasswordHash = PasswordHasher.Hash(password);   // رفع قوة التشفير تلقائياً
            var must = user.MustChangePassword;
            if (policy.RequirePeriodicChange && ((user.PasswordChangedAt ?? user.CreatedAt) < DateTime.Now.AddDays(-90))) must = true;
            await db.SaveChangesAsync(ct);

            _current.Set(user.Id, user.UserName);
            await _perm.LoadForUserAsync(user.Id, ct);
            await _audit.LogAsync(AuditAction.Login, null, nameof(User), user.Id.ToString(), force: true);
            return new LoginResult { Success = true, MustChangePassword = must, UserId = user.Id, UserName = user.UserName, FullName = user.FullName };
        }

        public async Task ChangeOwnPasswordAsync(int userId, string currentPassword, string newPassword, CancellationToken ct = default)
        {
            var policy = await GetPolicyAsync(ct);
            PasswordRules.Check(newPassword, policy);
            await using var db = await _factory.CreateDbContextAsync(ct);
            var user = await db.Users.FirstAsync(u => u.Id == userId, ct);
            if (!PasswordHasher.Verify(currentPassword ?? string.Empty, user.PasswordHash, out _))
                throw new ValidationException("كلمة المرور الحالية غير صحيحة.");
            if (PasswordHasher.Verify(newPassword, user.PasswordHash, out _))
                throw new ValidationException("كلمة المرور الجديدة يجب أن تختلف عن الحالية.");
            user.PasswordHash = PasswordHasher.Hash(newPassword);
            user.MustChangePassword = false;
            user.PasswordChangedAt = DateTime.Now;
            await db.SaveChangesAsync(ct);
            await _audit.LogAsync(AuditAction.Update, "Settings.UsersPermissions", nameof(User), userId.ToString(), notes: "تغيير كلمة المرور", force: true);
        }

        public async Task LogoutAsync()
        {
            var id = _current.Id;
            await _audit.LogAsync(AuditAction.Logout, null, nameof(User), id?.ToString(), force: true);
            _current.Clear();
            _perm.Clear();
        }
    }

    public class PermissionService : IPermissionService
    {
        private readonly IDbContextFactory<DBContext> _factory;
        private volatile Dictionary<string, PermissionRow> _map = new();
        public PermissionService(IDbContextFactory<DBContext> factory) => _factory = factory;

        public bool CanViewCost => _map.Values.Any(r => r.CanViewCost);

        public async Task LoadForUserAsync(int userId, CancellationToken ct = default)
        {
            await using var db = await _factory.CreateDbContextAsync(ct);
            var rows = await (from ur in db.UserRoles.AsNoTracking()
                              where ur.UserId == userId
                              join p in db.RolePermissions.AsNoTracking() on ur.RoleId equals p.RoleId
                              select p).ToListAsync(ct);
            // اتحاد الأدوار: إذا سمح أي دور بالإجراء فهو مسموح
            _map = rows.GroupBy(r => r.ScreenKey).ToDictionary(g => g.Key, g => new PermissionRow
            {
                ScreenKey = g.Key,
                CanView = g.Any(x => x.CanView), CanAdd = g.Any(x => x.CanAdd), CanEdit = g.Any(x => x.CanEdit),
                CanDelete = g.Any(x => x.CanDelete), CanPrint = g.Any(x => x.CanPrint), CanPost = g.Any(x => x.CanPost),
                CanViewCost = g.Any(x => x.CanViewCost)
            });
        }

        public void Clear() => _map = new();

        public bool Can(string screenKey, PermissionAction action)
        {
            if (!_map.TryGetValue(screenKey, out var r)) return false;
            return action switch
            {
                PermissionAction.View => r.CanView, PermissionAction.Add => r.CanAdd, PermissionAction.Edit => r.CanEdit,
                PermissionAction.Delete => r.CanDelete, PermissionAction.Print => r.CanPrint, PermissionAction.Post => r.CanPost,
                PermissionAction.ViewCost => r.CanViewCost, _ => false
            };
        }
    }

    public class UserService : IUserService
    {
        private const string Screen = "Settings.UsersPermissions";
        private readonly IDbContextFactory<DBContext> _factory;
        private readonly IAuthService _auth;
        private readonly IPermissionService _perm;
        private readonly IAuditService _audit;
        private readonly ICurrentUser _current;

        public UserService(IDbContextFactory<DBContext> factory, IAuthService auth, IPermissionService perm, IAuditService audit, ICurrentUser current)
        { _factory = factory; _auth = auth; _perm = perm; _audit = audit; _current = current; }

        // نعيد تحميل صلاحيات المستخدم الحالي من القاعدة قبل كل عملية حساسة (لا نعتمد على لقطة قديمة في الذاكرة)
        private async Task RequireAsync(PermissionAction a, CancellationToken ct)
        {
            if (_current.Id.HasValue)
            {
                await using var db = await _factory.CreateDbContextAsync(ct);
                var active = await db.Users.AsNoTracking().Where(u => u.Id == _current.Id).Select(u => u.IsActive).FirstOrDefaultAsync(ct);
                if (!active) { _perm.Clear(); throw new ValidationException("حسابك موقوف أو محذوف. أعد تسجيل الدخول."); }
                await _perm.LoadForUserAsync(_current.Id.Value, ct);
            }
            if (!_perm.Can(Screen, a)) throw new ValidationException("ليست لديك صلاحية لتنفيذ هذه العملية.");
        }

        /// <summary>قفل تطبيق قصير لمنع مديرين من إيقاف بعضهما في نفس اللحظة (Write Skew)</summary>
        private static Task AdminGuardLockAsync(DBContext db, CancellationToken ct) =>
            db.Database.ExecuteSqlRawAsync("DECLARE @r int; EXEC @r = sp_getapplock @Resource = N'KATA_AdminGuard', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 10000; IF @r < 0 THROW 50001, N'تعذر الحصول على قفل الإدارة، أعد المحاولة.', 1;", ct);

        public async Task<List<UserListItem>> GetUsersAsync(CancellationToken ct = default)
        {
            await RequireAsync(PermissionAction.View, ct);
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.Users.AsNoTracking().OrderBy(u => u.Id).Select(u => new UserListItem
            {
                Id = u.Id, UserName = u.UserName, FullName = u.FullName, Phone = u.Phone, LastLoginAt = u.LastLoginAt,
                IsActive = u.IsActive, MustChangePassword = u.MustChangePassword,
                RoleId = u.UserRoles.Select(r => (int?)r.RoleId).FirstOrDefault(),
                RoleName = u.UserRoles.Select(r => r.Role.Name).FirstOrDefault() ?? string.Empty
            }).ToListAsync(ct);
        }

        /// <summary>يجب أن يبقى مستخدم نشط واحد على الأقل بدور يملك تعديل المستخدمين والصلاحيات، وإلا يُقفل النظام على الجميع.</summary>
        private static async Task EnsureAdminRemainsAsync(DBContext db, CancellationToken ct)
        {
            var ok = await db.Users.AnyAsync(u => u.IsActive && u.UserRoles.Any(ur =>
                db.RolePermissions.Any(p => p.RoleId == ur.RoleId && p.ScreenKey == Screen && p.CanView && p.CanEdit)), ct);
            if (!ok) throw new ValidationException("لا يمكن تنفيذ العملية: يجب أن يبقى مستخدم نشط واحد على الأقل يملك صلاحية إدارة المستخدمين والصلاحيات.");
        }

        public async Task<int> SaveUserAsync(UserListItem u, string? newPassword, CancellationToken ct = default)
        {
            await RequireAsync(u.Id == 0 ? PermissionAction.Add : PermissionAction.Edit, ct);
            var name = (u.UserName ?? string.Empty).Trim();
            if (name.Length < 3) throw new ValidationException("اسم المستخدم لا يقل عن 3 أحرف.");
            if (name.Any(char.IsWhiteSpace)) throw new ValidationException("اسم المستخدم لا يحتوي على مسافات.");
            if (string.IsNullOrWhiteSpace(u.FullName)) throw new ValidationException("الاسم الكامل مطلوب.");
            if (u.RoleId == null) throw new ValidationException("اختر دوراً للمستخدم.");
            if (u.Id == 0)
            {
                if (string.IsNullOrEmpty(newPassword)) throw new ValidationException("كلمة المرور مطلوبة للمستخدم الجديد.");
                PasswordRules.Check(newPassword, await _auth.GetPolicyAsync(ct));
            }
            if (u.Id == _current.Id && !u.IsActive) throw new ValidationException("لا يمكنك إيقاف حسابك الحالي.");

            await using var db = await _factory.CreateDbContextAsync(ct);
            var strategy = db.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                db.ChangeTracker.Clear();
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                await AdminGuardLockAsync(db, ct);
                if (await db.Users.AnyAsync(x => x.UserName == name && x.Id != u.Id, ct))
                    throw new ValidationException("اسم المستخدم مستخدم من قبل.");
                if (!await db.Roles.AnyAsync(r => r.Id == u.RoleId, ct)) throw new ValidationException("الدور المختار غير موجود.");

                User entity;
                if (u.Id == 0)
                {
                    entity = new User { UserName = name, PasswordHash = PasswordHasher.Hash(newPassword!), CreatedAt = DateTime.Now, PasswordChangedAt = DateTime.Now };
                    db.Users.Add(entity);
                }
                else
                {
                    entity = await db.Users.Include(x => x.UserRoles).FirstOrDefaultAsync(x => x.Id == u.Id, ct)
                        ?? throw new ValidationException("المستخدم غير موجود.");
                    entity.UserName = name;
                }
                entity.FullName = u.FullName.Trim();
                entity.Phone = string.IsNullOrWhiteSpace(u.Phone) ? null : u.Phone.Trim();
                entity.IsActive = u.IsActive;
                entity.MustChangePassword = u.MustChangePassword;
                if (u.IsActive) { entity.LockedUntil = null; entity.FailedLoginCount = 0; }   // التفعيل يفك القفل

                db.UserRoles.RemoveRange(entity.UserRoles);
                entity.UserRoles = new List<UserRole> { new() { RoleId = u.RoleId!.Value } };
                await db.SaveChangesAsync(ct);
                await EnsureAdminRemainsAsync(db, ct);
                await tx.CommitAsync(ct);
                DataChangeHub.Publish(null);   // بعد تثبيت المعاملة فعلياً
                await _audit.LogAsync(u.Id == 0 ? AuditAction.Create : AuditAction.Update, Screen, nameof(User), entity.Id.ToString(),
                    notes: $"{entity.UserName} / دور {u.RoleId} / نشط={entity.IsActive}");
                return entity.Id;
            });
        }

        public async Task ResetPasswordAsync(int userId, string newPassword, CancellationToken ct = default)
        {
            await RequireAsync(PermissionAction.Edit, ct);
            PasswordRules.Check(newPassword, await _auth.GetPolicyAsync(ct));
            await using var db = await _factory.CreateDbContextAsync(ct);
            var user = await db.Users.FirstOrDefaultAsync(x => x.Id == userId, ct) ?? throw new ValidationException("المستخدم غير موجود.");
            user.PasswordHash = PasswordHasher.Hash(newPassword);
            user.MustChangePassword = userId != _current.Id;
            user.PasswordChangedAt = DateTime.Now;
            user.FailedLoginCount = 0; user.LockedUntil = null;
            await db.SaveChangesAsync(ct);
            await _audit.LogAsync(AuditAction.Update, Screen, nameof(User), userId.ToString(), notes: "إعادة تعيين كلمة المرور", force: true);
        }

        public async Task<List<Role>> GetRolesAsync(CancellationToken ct = default)
        {
            await RequireAsync(PermissionAction.View, ct);
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.Roles.AsNoTracking().OrderBy(r => r.Id).ToListAsync(ct);
        }

        public async Task<int> AddRoleAsync(string name, string? description, CancellationToken ct = default)
        {
            await RequireAsync(PermissionAction.Add, ct);
            name = (name ?? string.Empty).Trim();
            if (name.Length < 2) throw new ValidationException("اسم الدور لا يقل عن حرفين.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            if (await db.Roles.AnyAsync(r => r.Name == name, ct)) throw new ValidationException("يوجد دور بنفس الاسم.");
            var role = new Role { Name = name, Description = description };
            db.Roles.Add(role);
            await db.SaveChangesAsync(ct);
            await _audit.LogAsync(AuditAction.Create, Screen, nameof(Role), role.Id.ToString(), notes: name);
            return role.Id;
        }

        public async Task<List<PermissionRow>> GetPermissionsAsync(int roleId, CancellationToken ct = default)
        {
            await RequireAsync(PermissionAction.View, ct);
            await using var db = await _factory.CreateDbContextAsync(ct);
            var existing = await db.RolePermissions.AsNoTracking().Where(p => p.RoleId == roleId).ToDictionaryAsync(p => p.ScreenKey, ct);
            return ScreenKeys.All.Select(k => existing.TryGetValue(k, out var p)
                ? new PermissionRow { ScreenKey = k, CanView = p.CanView, CanAdd = p.CanAdd, CanEdit = p.CanEdit, CanDelete = p.CanDelete, CanPrint = p.CanPrint, CanPost = p.CanPost, CanViewCost = p.CanViewCost }
                : new PermissionRow { ScreenKey = k }).ToList();
        }

        public async Task SavePermissionsAsync(int roleId, IEnumerable<PermissionRow> rows, CancellationToken ct = default)
        {
            await RequireAsync(PermissionAction.Edit, ct);
            var list = rows.ToList();
            await using var db = await _factory.CreateDbContextAsync(ct);
            var strategy = db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                db.ChangeTracker.Clear();
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                await AdminGuardLockAsync(db, ct);
                if (!await db.Roles.AnyAsync(r => r.Id == roleId, ct)) throw new ValidationException("الدور غير موجود.");
                var existing = await db.RolePermissions.Where(p => p.RoleId == roleId).ToListAsync(ct);
                foreach (var r in list.Where(x => ScreenKeys.All.Contains(x.ScreenKey)))
                {
                    // إلغاء "عرض" يلغي بقية الإجراءات (لا معنى لإضافة شاشة غير مرئية)
                    var view = r.CanView;
                    var p = existing.FirstOrDefault(x => x.ScreenKey == r.ScreenKey);
                    if (p == null) { p = new RolePermission { RoleId = roleId, ScreenKey = r.ScreenKey }; db.RolePermissions.Add(p); }
                    p.CanView = view;
                    p.CanAdd = view && r.CanAdd; p.CanEdit = view && r.CanEdit; p.CanDelete = view && r.CanDelete;
                    p.CanPrint = view && r.CanPrint; p.CanPost = view && r.CanPost; p.CanViewCost = view && r.CanViewCost;
                }
                await db.SaveChangesAsync(ct);
                await EnsureAdminRemainsAsync(db, ct);
                await tx.CommitAsync(ct);
                DataChangeHub.Publish(null);   // بعد تثبيت المعاملة فعلياً
            });
            await _audit.LogAsync(AuditAction.Update, Screen, nameof(RolePermission), roleId.ToString(), notes: "تعديل صلاحيات الدور", force: true);
            // إذا تغيّر دور المستخدم الحالي، حدّث صلاحياته فوراً
            if (_current.Id.HasValue) await _perm.LoadForUserAsync(_current.Id.Value, ct);
        }
    }
}
