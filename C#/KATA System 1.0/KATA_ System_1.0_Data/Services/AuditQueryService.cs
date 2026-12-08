using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace KATASystem_1_0_Data.Services
{
    public class AuditQueryService : IAuditQueryService
    {
        private const string Screen = "Settings.AuditLog";
        private readonly IDbContextFactory<DBContext> _factory;
        private readonly IPermissionService _perm;
        public AuditQueryService(IDbContextFactory<DBContext> factory, IPermissionService perm) { _factory = factory; _perm = perm; }

        private void RequireView()
        {
            if (!_perm.Can(Screen, PermissionAction.View)) throw new ValidationException("ليست لديك صلاحية عرض سجل العمليات.");
        }

        private static IQueryable<AuditLog> Filter(IQueryable<AuditLog> q, AuditQuery f)
        {
            if (f.From != null) { var from = f.From.Value.Date; q = q.Where(a => a.CreatedAt >= from); }
            if (f.To != null) { var to = f.To.Value.Date.AddDays(1); q = q.Where(a => a.CreatedAt < to); }
            if (f.UserId != null) q = q.Where(a => a.UserId == f.UserId);
            if (!string.IsNullOrWhiteSpace(f.Module)) { var m = f.Module.Trim() + "."; q = q.Where(a => a.ScreenKey != null && a.ScreenKey.StartsWith(m)); }
            if (f.Action != null) q = q.Where(a => a.Action == f.Action);
            var k = f.Keyword?.Trim();
            if (!string.IsNullOrEmpty(k))
                q = q.Where(a => (a.Notes != null && a.Notes.Contains(k)) || (a.EntityId != null && a.EntityId.Contains(k))
                    || (a.EntityName != null && a.EntityName.Contains(k)) || (a.NewValues != null && a.NewValues.Contains(k)) || (a.UserName != null && a.UserName.Contains(k)));
            return q;
        }

        private static AuditRow Map(AuditLog a) => new()
        {
            Id = a.Id, Timestamp = a.CreatedAt, UserId = a.UserId, UserName = a.UserName ?? string.Empty, ScreenKey = a.ScreenKey ?? string.Empty,
            Action = a.Action, EntityName = a.EntityName ?? string.Empty, EntityId = a.EntityId ?? string.Empty, Notes = a.Notes,
            NewValues = a.NewValues != null && a.NewValues.Length > 400 ? a.NewValues[..400] : a.NewValues
        };

        public async Task<AuditPage> QueryAsync(AuditQuery f, CancellationToken ct = default)
        {
            RequireView();
            await using var db = await _factory.CreateDbContextAsync(ct);
            var q = Filter(db.AuditLogs.AsNoTracking(), f);
            var page = Math.Max(1, f.Page); var size = Math.Clamp(f.PageSize, 10, 200);
            var res = new AuditPage { Total = await q.CountAsync(ct) };
            res.FailedLogins = await q.CountAsync(a => a.Action == AuditAction.LoginFailed, ct);
            res.SensitiveCount = await q.CountAsync(a => a.Action == AuditAction.Delete || a.Action == AuditAction.Post || a.Action == AuditAction.Backup || a.Action == AuditAction.Restore, ct);
            var rows = await q.OrderByDescending(a => a.Id).Skip((page - 1) * size).Take(size).ToListAsync(ct);
            res.Rows = rows.Select(Map).ToList();
            return res;
        }

        public async Task<List<AuditRow>> ExportAsync(AuditQuery f, int max, CancellationToken ct = default)
        {
            RequireView();
            await using var db = await _factory.CreateDbContextAsync(ct);
            var rows = await Filter(db.AuditLogs.AsNoTracking(), f).OrderByDescending(a => a.Id).Take(Math.Clamp(max, 1, 20000)).ToListAsync(ct);
            return rows.Select(Map).ToList();
        }

        public async Task<List<UserListItem>> GetUsersAsync(CancellationToken ct = default)
        {
            RequireView();
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.Users.AsNoTracking().OrderBy(u => u.FullName).Select(u => new UserListItem { Id = u.Id, UserName = u.UserName, FullName = u.FullName }).ToListAsync(ct);
        }
    }
}
