using POS_System.Models.DTO;

namespace POS_System.Service
{
    // The only place that saves, reads and deletes pictures
    public interface IImageRepository
    {
        Task<(string? FileName, string? Error)> UploadAsync(IFormFile file, string folder);
        string? GetUrl(string? fileName, string folder);
        bool Exists(string? fileName, string folder);
        Task<List<ImageInfo>> GetAllAsync(string? folder = null);

        // Deletes the file only when no product, user or shop logo uses it
        Task<bool> DeleteAsync(string? fileName, string folder);
    }

    // Folders inside wwwroot/images
    public static class ImageFolder
    {
        public const string Products = "products";    // old files stay in wwwroot/images
        public const string Users = "users";
        public const string Shop = "shop";
        public static readonly string[] All = { Products, Users, Shop };
    }
}
