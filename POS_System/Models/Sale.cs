using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace POS_System.Models
{
    // Sales Models
    public class Sale
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int SaleID { get; set; }
        public DateTime SaleDate { get; set; } = DateTime.Now;
        public decimal? TotalAmount { get; set; }
        public string? Currency { get; set; }

        public decimal SubTotal { get; set; }
        public decimal DiscountPercent { get; set; }
        public decimal DiscountAmount { get; set; }
        public int PointsUsed { get; set; }
        public decimal PointsDiscount { get; set; } // money value of PointsUsed
        public int PointsEarned { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal ExchangeRate { get; set; }   // riel for 1 USD when the sale was made

        [MaxLength(20)]
        public string PaymentMethod { get; set; } = "Cash";
        public decimal PaidUSD { get; set; }
        public decimal PaidKHR { get; set; }
        public decimal ChangeAmount { get; set; }   // in the sale currency

        [MaxLength(20)]
        public string Status { get; set; } = SaleStatus.Completed;
        public DateTime? RefundedAt { get; set; }
        public string? RefundedByUserId { get; set; }
        [MaxLength(200)]
        public string? RefundReason { get; set; }

        public int? CashShiftId { get; set; }
        public int? RefundShiftId { get; set; }

        [ForeignKey("Customer")]
        public int? CustomerID { get; set; }
        [ForeignKey("ApplicationUser")]
        public string? UserId { get; set; }
       

        public  Customer? Customer { get; set; }
        public  ICollection<SaleDetail>? SaleDetails { get; set; }
        public ApplicationUser? ApplicationUser { get; set; }

    }

    public static class SaleStatus
    {
        public const string Completed = "Completed";
        public const string Refunded = "Refunded";
    }

}
