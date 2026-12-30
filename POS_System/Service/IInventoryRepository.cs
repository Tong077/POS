using X.PagedList;
using POS_System.Models;
using POS_System.Models.DTO;

namespace POS_System.Service
{
    public interface IInventoryRepository
    {
        Task<IEnumerable<Inventory>> GetAll();
        Task<(bool Success, string? Error)> IncreaseStock(List<(int ProductId, decimal Quantity, decimal CostPrice, string Currency, DateTime TransactionDate)> inventoryItems);
        Task<bool> DecreaseStock(int productId, decimal quantity, string note);
        Task RestoreStock(int productId, decimal quantity, string note);
        Task<decimal> GetStockQuantity(int productId);
        Task<bool> IsLowStock(int productId, decimal threshold);
        Task<(bool Success, string? Error)> UpdateInventoryAsync(int productId, decimal newStockQuantity, decimal newCostPrice, string newCurrency, byte[]? rowVersion, string? note);
        Task<Inventory?> GetInventoryByIdAsync(int productId);
        Task<bool> Checkstock(int productId, decimal quantity);
        Task<IPagedList<StockMovement>> GetMovementsAsync(int? productId, string? type, string search, int page, int pageSize);
        Task<List<ReorderSuggestion>> GetReorderSuggestionsAsync();
    }
}
