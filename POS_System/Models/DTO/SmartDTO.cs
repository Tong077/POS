namespace POS_System.Models.DTO
{
    // One short advice on the dashboard
    public class SmartTip
    {
        public string Level { get; set; } = "info";   // bad, warn, good, info
        public string Icon { get; set; } = "icon-bulb";
        public string Text { get; set; } = "";
        public string? LinkText { get; set; }
        public string? Url { get; set; }
    }

    // One step of the "Get started" list
    public class SetupStep
    {
        public string Text { get; set; } = "";
        public string Url { get; set; } = "";
        public bool Done { get; set; }
    }

    // A guess from the last 28 days, in USD
    public class SalesForecast
    {
        public decimal Tomorrow { get; set; }
        public decimal Next7Days { get; set; }
        public decimal ThisMonth { get; set; }   // sales so far + the guess for the days left
    }

    // Products that customers often buy in the same sale
    public class ProductPair
    {
        public int ProductId { get; set; }
        public int OtherProductId { get; set; }
        public int Times { get; set; }
    }

    public class ImageInfo
    {
        public string Folder { get; set; } = "";
        public string FileName { get; set; } = "";
        public string Url { get; set; } = "";
        public long Size { get; set; }
        public DateTime AddedAt { get; set; }
        public string? UsedBy { get; set; }           // null = nobody uses it
    }
}
