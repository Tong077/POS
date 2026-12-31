using POS_System.Models.DTO;

namespace POS_System.Service
{
    public interface IDebtRepository
    {
        Task<Dictionary<int, decimal>> GetAllInUsdAsync(); // customer id -> what they owe
        Task<CustomerDebt?> GetAsync(int customerId);
        Task<string?> PayAsync(int customerId, decimal amount, string? currency, string? method, string? note, decimal known); // gives back the mistake, or null
    }
}
