using System.ComponentModel.DataAnnotations;

namespace POS_System.Models
{
    // The extra pictures of a product. The main picture is Product.Image
    public class ProductImage
    {
        public const int MaxPictures = 8; // the main picture + 7 more

        [Key]
        public int ProductImageId { get; set; }
        public int ProductId { get; set; }
        [MaxLength(260)]
        public string FileName { get; set; } = "";
        public int SortOrder { get; set; }
    }
}
