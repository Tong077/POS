namespace POS_System.Models.DTO
{
    // All chart money is shown in USD, using the exchange rate saved on each sale
    public class DashboardDTO
    {
        public int SaleCount { get; set; }
        public decimal ProductsSold { get; set; }
        public decimal RevenueUSD { get; set; }
        public decimal RevenueKHR { get; set; }
        public decimal ProfitUSD { get; set; }
        public decimal ProfitKHR { get; set; }
        public decimal TotalRevenueInUsd { get; set; }
        public decimal TotalProfitInUsd { get; set; }
        public List<decimal> DailySales { get; set; } = new();
        public List<int> HourlySales { get; set; } = new();
        public List<ProductPerformance> TopProducts { get; set; } = new();
        public List<string> SlowProducts { get; set; } = new();
    }

    public class ProductPerformance
    {
        public string ProductName { get; set; } = "";
        public decimal Quantity { get; set; }
        public decimal RevenueInUsd { get; set; }
        public decimal ProfitInUsd { get; set; }
    }

    public class ReorderSuggestion
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = "";
        public string? Image { get; set; }
        public string? SupplierName { get; set; }
        public decimal StockQuantity { get; set; }
        public decimal SoldPerDay { get; set; }
        public decimal? DaysLeft { get; set; }
        public decimal SuggestedQuantity { get; set; }
    }
}
