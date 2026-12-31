using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace POS_System.Models
{
    public class Product
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int ProductId { get; set; }
        public string? ProductName { get; set; }
        public string? Description { get; set; }

        [MaxLength(64)]
        public string? Barcode { get; set; }
        public bool IsActive { get; set; } = true; // false = hidden from the POS screen
        public string? Image { get; set; }
        public string? Currency { get; set; }

        [Range(0, double.MaxValue, ErrorMessage = "Price must be a positive number.")]
        public decimal? Price { get; set; }

        [ForeignKey("Category")]
        public int? CategoryId { get; set; }

        [ForeignKey("Supplier")]
        public int? SupplierId { get; set; }

        // Real stock lives in Inventory. This is only filled from Inventory for showing in lists.
        public decimal? StockQuantity { get; set; }

        public Category? Category { get; set; }
        public Supplier? Supplier { get; set; }

        public Inventory? Inventory { get; set; }

        // More pictures, without the main one (Image)
        public List<ProductImage>? Images { get; set; }


      
        public ICollection<SaleDetail>? SaleDetails { get; set; }
      
    }

}
