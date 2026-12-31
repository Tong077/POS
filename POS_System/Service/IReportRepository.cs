using POS_System.Models.DTO;

namespace POS_System.Service
{
    public interface IReportRepository
    {
        Task<SalesReport> GetAsync(DateTime from, DateTime to);   // both days are included
        Task<string> ToMessageAsync(SalesReport report);          // the text for Telegram
    }
}
