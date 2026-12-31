using X.PagedList;
using POS_System.Models;

namespace POS_System.Service
{
    public interface IActivityRepository
    {
        // Never throws: a problem with the log must not stop a sale
        Task AddAsync(ActivityLog log);
        Task<IPagedList<ActivityLog>> GetPageAsync(string? area, string? userId, DateTime? day, string search, int page, int pageSize);
        Task<List<(string Id, string Name)>> GetPeopleAsync();
    }
}
