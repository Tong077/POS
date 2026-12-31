namespace POS_System.Models.DTO
{
    // Sent by the refund window on the Sales page
    public class RefundDTO
    {
        public int Id { get; set; }
        public string? Reason { get; set; }
        public decimal Known { get; set; } // items already refunded when the window was opened: stops a double refund
        public List<RefundItem> Items { get; set; } = new();
    }

    public class RefundItem
    {
        public int Id { get; set; } // SaleDetailID
        public decimal Quantity { get; set; }
    }

    // The debt of one customer
    public class CustomerDebt
    {
        public Customer Customer { get; set; } = null!;
        public List<Sale> Sales { get; set; } = new(); // not paid yet, the oldest first
        public List<CustomerPayment> Payments { get; set; } = new();
        public decimal Rate { get; set; }
        public decimal InUsd { get; set; }
        public decimal InKhr { get; set; }
        public decimal Known => Sales.Sum(s => s.Debt);
    }
}
