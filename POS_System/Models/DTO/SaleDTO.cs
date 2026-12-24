namespace POS_System.Models.DTO
{
    // Sent by the POS screen. Prices are NOT sent: the server reads them from the database.
    public class SaleDTO
    {
        public int? CustomerID { get; set; }
        public string? Currency { get; set; }
        public string? PaymentMethod { get; set; }
        public decimal DiscountPercent { get; set; }
        public int UsePoints { get; set; }
        public decimal PaidUSD { get; set; }
        public decimal PaidKHR { get; set; }
        public decimal ExpectedTotal { get; set; } // total shown to the cashier
        public List<SaleDetailDTO> SaleDetails { get; set; } = new();
    }
}
