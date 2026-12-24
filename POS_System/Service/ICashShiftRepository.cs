using POS_System.Models;

namespace POS_System.Service
{
    public interface ICashShiftRepository
    {
        Task<CashShift?> GetOpenShiftAsync(string userId);
        Task<List<CashShift>> GetAllAsync(string? userId);
        Task<(bool Success, string? Error)> OpenAsync(string userId, string? cashierName, decimal openingUsd, decimal openingKhr);
        Task<(bool Success, string? Error, CashShift? Shift)> CloseAsync(string userId, decimal countedUsd, decimal countedKhr, string? note);
    }
}
