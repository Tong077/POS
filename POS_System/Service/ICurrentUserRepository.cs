using POS_System.Models;

namespace POS_System.Service
{
    // The person who is logged in. In every view it is called Me:  @if (await Me.CanAsync("Create")) { ... }
    // This only decides what to show. The controllers are still protected by [Authorize(Policy = "...")]
    public interface ICurrentUserRepository
    {
        string? Id { get; }
        bool IsAdmin { get; }
        Task<ApplicationUser?> GetAsync();
        Task<bool> CanAsync(string permission);   // View, Create, Update, Delete
    }
}
