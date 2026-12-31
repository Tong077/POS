using Dapper;
using Microsoft.EntityFrameworkCore;
using POS_System.Data;
using POS_System.Models;

namespace POS_System.Service
{
    public class ProductService : IProductRepository
    {
        private readonly DapperConnection dapper;
        private readonly EntityConntext entityConntext;
        public ProductService(DapperConnection dapper, EntityConntext entityConntext)
        {
            this.dapper = dapper;
            this.entityConntext = entityConntext;
        }
        public async Task<bool> Create(Product product)
        {
            entityConntext.products.Add(product);
            return await entityConntext.SaveChangesAsync() > 0;
        }

        public async Task<bool> delete(Product product)
        {
            // A sold product must stay in the history
            if (await entityConntext.saleDetails.AnyAsync(d => d.ProductID == product.ProductId)) return false;

            using var transaction = await entityConntext.Database.BeginTransactionAsync();
            await entityConntext.StockMovements.Where(m => m.ProductId == product.ProductId).ExecuteDeleteAsync();
            await entityConntext.inventories.Where(i => i.ProductId == product.ProductId).ExecuteDeleteAsync();
            var deleted = await entityConntext.products.Where(p => p.ProductId == product.ProductId).ExecuteDeleteAsync();
            await transaction.CommitAsync();
            return deleted > 0;
        }

        public async Task<IEnumerable<Product>> GetAll()
        {
            var sql = @"
                        SELECT 
                                p.ProductId,
                                p.ProductName,
                                p.Description,
                                p.Image,
                                p.Price,
                                p.Currency,
                                p.Barcode,
                                p.IsActive,
                                ISNULL(i.StockQuantity, 0) AS StockQuantity,
                                c.CategoryId,
                                c.CategoryName,
                                s.SupplierId,
                                s.SupplierName
                        FROM 
                            Products p
                        LEFT JOIN 
                            Categories c ON p.CategoryId = c.CategoryId
                        LEFT JOIN 
                            Suppliers s ON p.SupplierId = s.SupplierId
                        LEFT JOIN
                            Inventories i ON i.ProductId = p.ProductId
                        ORDER BY p.ProductName;
                    ";

           var products = await dapper.Connection.QueryAsync<Product, Category,Supplier, Product>(sql,
                (product, Category, Supplier) =>
                {
                    product.Category = Category;
                    product.Supplier = Supplier;
                    return product;
                },
                splitOn : "CategoryID,SupplierId");
            return products;
        }

        public async Task<Product?> GetById(int productId)
        {
            return await entityConntext.products
                .Include(x => x.Category) 
                .Include(x => x.Supplier)
                .Include(x => x.Images!.OrderBy(i => i.SortOrder))
                .FirstOrDefaultAsync(x => x.ProductId == productId);
        }

        public async Task<Dictionary<int, List<string>>> GetMoreImagesAsync(IEnumerable<int> productIds)
        {
            var ids = productIds.ToList();
            var images = await entityConntext.ProductImages.AsNoTracking()
                .Where(i => ids.Contains(i.ProductId))
                .OrderBy(i => i.SortOrder)
                .ToListAsync();
            return images.GroupBy(i => i.ProductId).ToDictionary(g => g.Key, g => g.Select(i => i.FileName).ToList());
        }

        public async Task<bool> BarcodeExists(string barcode, int exceptProductId)
        {
            return await entityConntext.products.AnyAsync(p => p.Barcode == barcode && p.ProductId != exceptProductId);
        }

        public async Task<bool> NameExists(string name, int exceptProductId)
        {
            var same = entityConntext.products.Where(p => p.ProductName == name);
            // An old record that keeps its own name can still be edited
            if (await same.AnyAsync(p => p.ProductId == exceptProductId)) return false;
            return await same.AnyAsync();
        }

        public async Task<bool> update(Product product)
        {
            entityConntext.products.Update(product);
            return await entityConntext.SaveChangesAsync() > 0;
        }
    }
}
