using Microsoft.EntityFrameworkCore;
using POS_System.Data;
using POS_System.Helpers;
using POS_System.Models;
using X.PagedList;

namespace POS_System.Service
{
    public class ActivityService : IActivityRepository
    {
        private readonly EntityConntext _context;
        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<ActivityService> _logger;
        public ActivityService(EntityConntext context, IServiceScopeFactory scopes, ILogger<ActivityService> logger)
        {
            _context = context;
            _scopes = scopes;
            _logger = logger;
        }

        public async Task AddAsync(ActivityLog log)
        {
            try
            {
                // Its own connection, so it never saves something that the page did not want to save
                using var scope = _scopes.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<EntityConntext>();
                if (log.UserId != null && log.UserName == null)
                    log.UserName = await context.Users.OfType<ApplicationUser>().Where(u => u.Id == log.UserId)
                        .Select(u => u.DisplayUsername ?? u.Email).FirstOrDefaultAsync();
                log.CreatedAt = DateTime.Now;
                if (log.Text.Length > 600) log.Text = log.Text[..597] + "...";
                context.ActivityLogs.Add(log);
                await context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "The activity was not written to the log: {Text}", log.Text);
            }
        }

        // area = "important" shows only the important lines
        public async Task<IPagedList<ActivityLog>> GetPageAsync(string? area, string? userId, DateTime? day, string search, int page, int pageSize)
        {
            var query = _context.ActivityLogs.AsNoTracking();
            if (area == "important") query = query.Where(a => a.Important);
            else if (!string.IsNullOrEmpty(area)) query = query.Where(a => a.Area == area);
            if (!string.IsNullOrEmpty(userId)) query = query.Where(a => a.UserId == userId);
            if (day != null)
            {
                var from = day.Value.Date;
                var to = from.AddDays(1);
                query = query.Where(a => a.CreatedAt >= from && a.CreatedAt < to);
            }
            if (search != "") query = query.Where(a => a.Text.Contains(search) || a.UserName!.Contains(search));
            return await query.OrderByDescending(a => a.ActivityLogId).ToPageAsync(page, pageSize);
        }

        public async Task<List<(string Id, string Name)>> GetPeopleAsync()
        {
            var people = await _context.ActivityLogs.Where(a => a.UserId != null)
                .GroupBy(a => a.UserId!).Select(g => new { Id = g.Key, Name = g.Max(a => a.UserName) }).ToListAsync();
            return people.Select(p => (p.Id, p.Name ?? "?")).OrderBy(p => p.Item2).ToList();
        }
    }
}
