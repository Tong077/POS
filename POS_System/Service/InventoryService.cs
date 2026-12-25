using X.PagedList;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using POS_System.Data;
using POS_System.Helpers;
using POS_System.Models;
using POS_System.Models.DTO;

namespace POS_System.Service
{
    public class InventoryService : IInventoryRepository
    {
        private readonly EntityConntext entityConntext;
        private readonly ICurrencyRepository _currency;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ILogger<InventoryService> _logger;
        private readonly PosSettings _settings;

        public InventoryService(EntityConntext entityConntext, ICurrencyRepository currency, IHttpContextAccessor httpContextAccessor,
            ILogger<InventoryService> logger, ISettingRepository settings)
        {
            this.entityConntext = entityConntext;
            _currency = currency;
            _httpContextAccessor = httpContextAccessor;
            _logger = logger;
            _settings = settings.Get();
        }

        private string? CurrentUserId => _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);

        private void AddMovement(int productId, string type, decimal quantity, decimal stockAfter, string? note)
        {
            entityConntext.StockMovements.Add(new StockMovement
            {
                ProductId = productId,
                Type = type,
                Quantity = quantity,
                StockAfter = stockAfter,
                Note = note,
                UserId = CurrentUserId
            });
        }

        public async Task<bool> Checkstock(int productId, decimal quantity)
        {
            return quantity >= 0 && await GetStockQuantity(productId) >= quantity;
        }

        // The check and the change happen in one SQL command, so two cashiers can never sell the same last item.
        // Call this inside a transaction.
        public async Task<bool> DecreaseStock(int productId, decimal quantity, string note)
        {
            if (quantity <= 0) return false;

            var changed = await entityConntext.inventories
                .Where(i => i.ProductId == productId && i.StockQuantity >= quantity)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(i => i.StockQuantity, i => i.StockQuantity - quantity)
                    .SetProperty(i => i.TotalCost, i => (i.StockQuantity - quantity) * i.CostPrice)
                    .SetProperty(i => i.LastUpdated, DateTime.Now));
            if (changed == 0) return false;

            AddMovement(productId, StockMovementType.Sale, -quantity, await GetStockQuantity(productId), note);
            return true;
        }

        public async Task RestoreStock(int productId, decimal quantity, string note)
        {
            var changed = await entityConntext.inventories
                .Where(i => i.ProductId == productId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(i => i.StockQuantity, i => i.StockQuantity + quantity)
                    .SetProperty(i => i.TotalCost, i => (i.StockQuantity + quantity) * i.CostPrice)
                    .SetProperty(i => i.LastUpdated, DateTime.Now));
            if (changed == 0) throw new InvalidOperationException("Product not found in inventory.");

            AddMovement(productId, StockMovementType.Refund, quantity, await GetStockQuantity(productId), note);
        }

        public async Task<IEnumerable<Inventory>> GetAll()
        {
            return await entityConntext.inventories
                .Include(x => x.Product)
                .OrderBy(x => x.Product!.ProductName)
                .ToListAsync();
        }

        public async Task<Inventory?> GetInventoryByIdAsync(int productId)
        {
            return await entityConntext.inventories
                .Include(x => x.Product)
                .FirstOrDefaultAsync(x => x.ProductId == productId);
        }

        public async Task<decimal> GetStockQuantity(int productId)
        {
            return await entityConntext.inventories
                .Where(x => x.ProductId == productId)
                .Select(x => x.StockQuantity)
                .FirstOrDefaultAsync();
        }

        public async Task<(bool Success, string? Error)> IncreaseStock(List<(int ProductId, decimal Quantity, decimal CostPrice, string Currency, DateTime TransactionDate)> inventoryItems)
        {
            using var transaction = await entityConntext.Database.BeginTransactionAsync();
            try
            {
                foreach (var (productId, quantity, costPrice, currency, transactionDate) in inventoryItems)
                {
                    if (quantity <= 0) throw new InvalidOperationException("Quantity must be greater than zero.");
                    if (costPrice < 0) throw new InvalidOperationException("Cost price cannot be negative.");

                    var inventory = await entityConntext.inventories.FirstOrDefaultAsync(x => x.ProductId == productId);
                    if (inventory == null)
                    {
                        inventory = new Inventory { ProductId = productId, Currency = currency, CostPrice = costPrice };
                        entityConntext.inventories.Add(inventory);
                    }

                    inventory.Currency ??= currency;
                    var newCost = costPrice;
                    if (currency != inventory.Currency)
                        newCost = costPrice * await _currency.GetExchangeRateAsync(currency, inventory.Currency, transactionDate);

                    // Weighted average cost
                    var oldTotal = inventory.StockQuantity * (inventory.CostPrice ?? 0);
                    inventory.StockQuantity += quantity;
                    inventory.CostPrice = Math.Round((oldTotal + quantity * newCost) / inventory.StockQuantity, 4);
                    inventory.TotalCost = Math.Round(inventory.StockQuantity * inventory.CostPrice.Value, 2);
                    inventory.LastUpdated = transactionDate;

                    AddMovement(productId, StockMovementType.StockIn, quantity, inventory.StockQuantity, $"Cost {MoneyHelper.Format(costPrice, currency)} each");
                    await entityConntext.SaveChangesAsync();
                }

                await transaction.CommitAsync();
                return (true, null);
            }
            catch (InvalidOperationException ex)
            {
                await transaction.RollbackAsync();
                return (false, ex.Message);
            }
            catch (DbUpdateException ex)
            {
                await transaction.RollbackAsync();
                _logger.LogWarning(ex, "Could not add stock");
                return (false, "Stock was changed by someone else. Please try again.");
            }
        }

        public async Task<bool> IsLowStock(int productId, decimal threshold)
        {
            return await GetStockQuantity(productId) <= threshold;
        }

        // Correct the stock after counting. To add bought items use IncreaseStock.
        public async Task<(bool Success, string? Error)> UpdateInventoryAsync(int productId, decimal newStockQuantity, decimal newCostPrice, string newCurrency, byte[]? rowVersion, string? note)
        {
            if (newStockQuantity < 0) return (false, "Stock quantity cannot be negative.");
            if (newCostPrice < 0) return (false, "Cost price cannot be negative.");
            if (!MoneyHelper.IsValidCurrency(newCurrency)) return (false, "Currency must be USD or KHR.");

            var inventory = await entityConntext.inventories.FirstOrDefaultAsync(x => x.ProductId == productId);
            if (inventory == null) return (false, "Product not found in inventory.");
            if (rowVersion != null)
                entityConntext.Entry(inventory).Property(x => x.RowVersion).OriginalValue = rowVersion;

            var difference = newStockQuantity - inventory.StockQuantity;
            inventory.StockQuantity = newStockQuantity;
            inventory.CostPrice = Math.Round(newCostPrice, 4);
            inventory.Currency = newCurrency;
            inventory.TotalCost = Math.Round(newStockQuantity * newCostPrice, 2);
            inventory.LastUpdated = DateTime.Now;
            if (difference != 0)
                AddMovement(productId, StockMovementType.Adjustment, difference, newStockQuantity, string.IsNullOrWhiteSpace(note) ? "Stock count" : note.Trim());

            try
            {
                await entityConntext.SaveChangesAsync();
                return (true, null);
            }
            catch (DbUpdateConcurrencyException)
            {
                return (false, "Stock changed while you were editing (maybe a sale). Please open the page again.");
            }
        }

        public async Task<IPagedList<StockMovement>> GetMovementsAsync(int? productId, string search, int page, int pageSize)
        {
            return await entityConntext.StockMovements
                .AsNoTracking()
                .Include(m => m.Product)
                .Where(m => productId == null || m.ProductId == productId)
                .Where(m => search == "" || m.Product!.ProductName!.Contains(search) || m.Type.Contains(search) || m.Note!.Contains(search))
                .OrderByDescending(m => m.StockMovementId)
                .ToPageAsync(page, pageSize);
        }

        // Looks at the last 30 days of sales to guess when each product will run out
        public async Task<List<ReorderSuggestion>> GetReorderSuggestionsAsync()
        {
            var now = DateTime.Now;
            var from = now.AddDays(-30);

            var sold = await entityConntext.saleDetails
                .Where(d => d.ProductID != null && d.Sale!.Status == SaleStatus.Completed && d.Sale.SaleDate >= from)
                .GroupBy(d => d.ProductID!.Value)
                .Select(g => new { ProductId = g.Key, Quantity = g.Sum(x => x.Quantity ?? 0), First = g.Min(x => x.Sale!.SaleDate) })
                .ToDictionaryAsync(x => x.ProductId);

            var products = await entityConntext.products
                .Where(p => p.IsActive)
                .Select(p => new
                {
                    p.ProductId, p.ProductName, p.Image,
                    SupplierName = p.Supplier != null ? p.Supplier.SupplierName : null,
                    Stock = p.Inventory != null ? p.Inventory.StockQuantity : 0
                })
                .ToListAsync();

            var result = new List<ReorderSuggestion>();
            foreach (var p in products)
            {
                decimal perDay = 0;
                if (sold.TryGetValue(p.ProductId, out var s))
                {
                    // Use at least 7 days so one busy day does not give a crazy number
                    var days = Math.Clamp((decimal)Math.Ceiling((now - s.First).TotalDays), 7, 30);
                    perDay = s.Quantity / days;
                }

                decimal? daysLeft = perDay > 0 ? Math.Floor(p.Stock / perDay) : null;
                if (p.Stock > _settings.LowStockLevel && (daysLeft == null || daysLeft > _settings.ReorderWhenDaysLeft)) continue;

                var target = Math.Max(perDay * _settings.ReorderCoverDays, _settings.LowStockLevel * 2);
                result.Add(new ReorderSuggestion
                {
                    ProductId = p.ProductId,
                    ProductName = p.ProductName ?? "Unknown product",
                    Image = p.Image,
                    SupplierName = p.SupplierName,
                    StockQuantity = p.Stock,
                    SoldPerDay = Math.Round(perDay, 1),
                    DaysLeft = daysLeft,
                    SuggestedQuantity = Math.Max(1, Math.Ceiling(target - p.Stock))
                });
            }
            return result.OrderBy(r => r.StockQuantity > 0).ThenBy(r => r.DaysLeft ?? 999).ThenBy(r => r.StockQuantity).ToList();
        }
    }
}
