using POS_System.Models;
using POS_System.Models.DTO;

namespace POS_System.Service
{
    public interface IPosRepository
    {
        Task<(bool Success, string? ErrorMessage, int SaleId)> CreateSaleAsync(SaleDTO dto);
        Task<(bool Success, string? ErrorMessage, decimal Total)> CheckSaleAsync(SaleDTO dto);
        Task<(bool Success, string? ErrorMessage)> RefundSaleAsync(int saleId, string? reason);
        Task<Sale?> GetSaleWithDetailsAsync(int id);
        Task<(List<Sale> Sales, int Total)> GetSalesPageAsync(int page, int pageSize);
        Task<DashboardDTO> GetDashboardAsync(int month, int year);
        Task<(int Count, decimal RevenueInUsd)> GetTodayAsync();
    }
}
