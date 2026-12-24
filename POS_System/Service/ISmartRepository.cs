using POS_System.Models.DTO;

namespace POS_System.Service
{
    // Reads the sales and gives simple advice
    public interface ISmartRepository
    {
        Task<List<SmartTip>> GetTipsAsync();
        Task<SalesForecast?> GetForecastAsync();             // null = not enough sales yet
        Task<List<ProductPair>> GetPairsAsync();
        Task<List<SetupStep>> GetSetupStepsAsync(bool isAdmin);
    }
}
