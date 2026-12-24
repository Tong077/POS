using System.ComponentModel.DataAnnotations;

namespace POS_System.Models
{
    // One row for every stock change, so you can see who changed what and why
    public class StockMovement
    {
        [Key]
        public int StockMovementId { get; set; }
        public int ProductId { get; set; }
        [MaxLength(20)]
        public string Type { get; set; } = StockMovementType.Adjustment;
        public decimal Quantity { get; set; }   // + stock in, - stock out
        public decimal StockAfter { get; set; }
        [MaxLength(200)]
        public string? Note { get; set; }
        public string? UserId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public Product? Product { get; set; }
    }

    public static class StockMovementType
    {
        public const string StockIn = "Stock in";
        public const string Sale = "Sale";
        public const string Refund = "Refund";
        public const string Adjustment = "Adjustment";
    }
}
