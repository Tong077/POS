using POS_System.Models.DTO;

namespace POS_System.Service
{
    // Finds pages, products, customers, suppliers and sales in one place
    public interface ISearchRepository
    {
        Task<List<SearchResult>> SearchAsync(string text);   // empty text = the most used pages
    }
}
