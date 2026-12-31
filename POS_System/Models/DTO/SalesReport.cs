namespace POS_System.Models.DTO
{
    // The Sales report page and the daily Telegram message. All money is in USD and without tax.
    // Refunded items are not counted, the same as on the Home page
    public class SalesReport
    {
        public DateTime From { get; set; }
        public DateTime To { get; set; }       // the last day, included
        public int SaleCount { get; set; }
        public decimal ItemCount { get; set; }
        public decimal Sales { get; set; }
        public decimal Profit { get; set; }
        public decimal Tax { get; set; }
        public decimal SalesBefore { get; set; } // the same number of days, just before From
        public int RefundCount { get; set; }
        public decimal Refunds { get; set; }
        public decimal Expenses { get; set; }
        public decimal Left => Profit - Expenses;
        public decimal DebtPaid { get; set; }    // old debts that customers paid in these days
        public decimal DebtNow { get; set; }     // all debts today
        public int DebtCustomers { get; set; }
        public List<ReportLine> ExpenseTypes { get; set; } = new();
        public List<ReportLine> Times { get; set; } = new();    // hours of one day, days, or months
        public List<ReportLine> Payments { get; set; } = new();
        public List<ReportLine> Cashiers { get; set; } = new();
        public List<ReportLine> Products { get; set; } = new();
        public decimal Average => SaleCount == 0 ? 0 : Sales / SaleCount;
    }

    public class ReportLine
    {
        public string Name { get; set; } = "";
        public decimal Count { get; set; }     // sales, or items for a product
        public decimal Sales { get; set; }
        public decimal Profit { get; set; }
    }

    // A small window that adds something without leaving the page
    public class QuickName
    {
        public string? Name { get; set; }
        public string? Phone { get; set; }
    }

    public class QuickProduct
    {
        public string? Name { get; set; }
        public string? Barcode { get; set; }
        public decimal? Price { get; set; }
        public string? Currency { get; set; }
        public int? CategoryId { get; set; }
        public decimal? Quantity { get; set; } // empty = no stock yet
        public decimal? Cost { get; set; }
    }
}
