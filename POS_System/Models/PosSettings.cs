using System.ComponentModel.DataAnnotations;

namespace POS_System.Models
{
    // First values come from the "Pos" section in appsettings.json.
    // What Admin saves on the Shop Settings page is kept in the database and wins.
    public class PosSettings
    {
        [Required(ErrorMessage = "Please enter the shop name."), StringLength(60)]
        public string ShopName { get; set; } = "POS System";
        [StringLength(200)]
        public string? Address { get; set; }
        [StringLength(40)]
        public string? Phone { get; set; }
        [StringLength(200)]
        public string? ReceiptFooter { get; set; } = "Thank you! Please come again.";
        public string? Logo { get; set; }   // file name in wwwroot/images/shop

        [Range(0, 100, ErrorMessage = "Tax must be between 0 and 100.")]
        public decimal TaxPercent { get; set; } = 0;

        [Range(0, 1000000)]
        public decimal LowStockLevel { get; set; } = 5;
        [Range(1, 90, ErrorMessage = "Warning days must be between 1 and 90.")]
        public int ReorderWhenDaysLeft { get; set; } = 7;
        [Range(1, 180, ErrorMessage = "Order days must be between 1 and 180.")]
        public int ReorderCoverDays { get; set; } = 14;

        // Customer points. 0 points per dollar = off
        [Range(0, 1000, ErrorMessage = "Points must be between 0 and 1000.")]
        public decimal PointsPerUsd { get; set; } = 0;
        [Range(0.0001, 1000, ErrorMessage = "The value of 1 point must be more than 0.")]
        public decimal PointValueUsd { get; set; } = 0.01m;

        // KHQR. Empty account = the POS only records that KHQR was used
        [RegularExpression(@"^[^@\s]+@[^@\s]+$", ErrorMessage = "The Bakong account looks like name@bank."), StringLength(32)]
        public string? KhqrAccount { get; set; }
        [StringLength(25, ErrorMessage = "The KHQR name can have 25 letters.")]
        public string? KhqrName { get; set; }
        [StringLength(15, ErrorMessage = "The city can have 15 letters.")]
        public string? KhqrCity { get; set; } = "Phnom Penh";

        // Telegram alerts. Empty = off
        [RegularExpression(@"^\d+:[A-Za-z0-9_\-]+$", ErrorMessage = "The Telegram token is not correct. Copy it again from @BotFather.")]
        public string? TelegramToken { get; set; }
        [RegularExpression(@"^(-?\d+|@\w+)$", ErrorMessage = "The Telegram chat ID is a number, for example 123456789.")]
        public string? TelegramChatId { get; set; }

        // The report of the day, sent to Telegram every evening
        public bool DailyReport { get; set; } = true;
        [Required(ErrorMessage = "Please choose a time."), RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$", ErrorMessage = "Please choose a time, for example 21:00.")]
        public string DailyReportTime { get; set; } = "21:00";

        public bool PointsOn => PointsPerUsd > 0;
        public bool KhqrOn => !string.IsNullOrEmpty(KhqrAccount);
        public bool TelegramOn => !string.IsNullOrEmpty(TelegramToken) && !string.IsNullOrEmpty(TelegramChatId);
    }
}
