using System.ComponentModel.DataAnnotations;

namespace POS_System.Models
{
    // Money from a customer for an old debt. What they still owe is in Sale.Debt
    public class CustomerPayment
    {
        [Key]
        public int CustomerPaymentId { get; set; }
        public int CustomerId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        [MaxLength(450)]
        public string? UserId { get; set; }
        [MaxLength(256)]
        public string? CashierName { get; set; }
        public int? CashShiftId { get; set; }

        public decimal Amount { get; set; }
        [MaxLength(3)]
        public string Currency { get; set; } = "USD";
        public decimal ExchangeRate { get; set; }
        [MaxLength(20)]
        public string PaymentMethod { get; set; } = "Cash";
        [MaxLength(200)]
        public string? Note { get; set; }

        public Customer? Customer { get; set; }
    }
}
