using System.ComponentModel.DataAnnotations;

namespace POS_System.Models
{
    // One refund of a sale. A sale can have more than one: first 1 item, later another
    public class SaleRefund
    {
        [Key]
        public int SaleRefundId { get; set; }
        public int SaleId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        [MaxLength(450)]
        public string? UserId { get; set; }
        public int? CashShiftId { get; set; }

        [MaxLength(3)]
        public string Currency { get; set; } = "USD"; // the currency of the sale
        public decimal ExchangeRate { get; set; }
        public decimal Amount { get; set; }     // value of the items, with tax
        public decimal DebtAmount { get; set; } // part that made the debt of the customer smaller
        public decimal CashAmount { get; set; } // cash that left the drawer
        public int Points { get; set; }         // points given back (+) or taken back (-)

        [MaxLength(500)]
        public string? Items { get; set; }
        [MaxLength(200)]
        public string? Reason { get; set; }

        public Sale? Sale { get; set; }
    }
}
