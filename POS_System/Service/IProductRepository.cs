using POS_System.Models;

namespace POS_System.Service
{
    public interface IProductRepository
    {
        Task<Product?> GetById(int ProductId);
        Task<IEnumerable<Product>> GetAll();
        // The extra pictures of these products: product id -> file names
        Task<Dictionary<int, List<string>>> GetMoreImagesAsync(IEnumerable<int> productIds);
        Task<bool> NameExists(string name, int exceptProductId);
        Task<bool> BarcodeExists(string barcode, int exceptProductId);
        Task<bool> Create(Product product);
        Task<bool> update(Product product);
        Task<bool> delete(Product product);

    }
}
