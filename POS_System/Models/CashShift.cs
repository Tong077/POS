using System.ComponentModel.DataAnnotations;

namespace POS_System.Models
{
    // A cashier opens a shift with cash in the drawer and counts it when closing
    public class CashShift
    {
        [Key]
        public int CashShiftId { get; set; }
        [MaxLength(450)]
        public string UserId { get; set; } = "";
        [MaxLength(256)]
        public string? CashierName { get; set; }
        public DateTime OpenedAt { get; set; } = DateTime.Now;
        public DateTime? ClosedAt { get; set; }

        public decimal OpeningUSD { get; set; }
        public decimal OpeningKHR { get; set; }
        public decimal ExpectedUSD { get; set; }
        public decimal ExpectedKHR { get; set; }
        public decimal? CountedUSD { get; set; }
        public decimal? CountedKHR { get; set; }
        [MaxLength(300)]
        public string? Note { get; set; }
    }
}
