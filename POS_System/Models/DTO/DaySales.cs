namespace POS_System.Models.DTO
{
    // One bar of the "last 7 days" chart on the dashboard. Money without tax, in USD
    public class DaySales
    {
        public DateTime Date { get; set; }
        public decimal Total { get; set; }
    }
}
