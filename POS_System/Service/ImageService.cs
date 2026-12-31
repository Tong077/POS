using Microsoft.EntityFrameworkCore;
using POS_System.Data;
using POS_System.Models;
using POS_System.Models.DTO;

namespace POS_System.Service
{
    public class ImageService : IImageRepository
    {
        private const long MaxSize = 5 * 1024 * 1024;
        private static readonly string[] Extensions = { ".jpg", ".jpeg", ".png", ".gif", ".webp" };

        private readonly EntityConntext _context;
        private readonly string _root;
        private readonly ISettingRepository _setting;

        public ImageService(EntityConntext context, IWebHostEnvironment environment, ISettingRepository setting)
        {
            _context = context;
            _root = Path.Combine(environment.WebRootPath, "images");
            _setting = setting;
        }

        // Product pictures are directly in wwwroot/images, like before
        private string FolderPath(string folder) => folder switch
        {
            ImageFolder.Products => _root,
            ImageFolder.Users => Path.Combine(_root, "users"),
            ImageFolder.Shop => Path.Combine(_root, "shop"),
            _ => throw new ArgumentException("Unknown image folder.", nameof(folder))
        };

        // GetFileName blocks "../" paths
        private string FilePath(string fileName, string folder) => Path.Combine(FolderPath(folder), Path.GetFileName(fileName));

        public async Task<(string? FileName, string? Error)> UploadAsync(IFormFile file, string folder)
        {
            if (file.Length > MaxSize) return (null, "Image must be smaller than 5MB.");

            var header = new byte[12];
            int read;
            using (var input = file.OpenReadStream())
                read = await input.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false);

            // Check the real content, not only the file name
            var extension = read < header.Length ? null : DetectExtension(header);
            if (extension == null) return (null, "Only JPG, PNG, GIF or WEBP images are allowed.");

            Directory.CreateDirectory(FolderPath(folder));
            var fileName = $"{Guid.NewGuid()}{extension}";
            using var stream = new FileStream(FilePath(fileName, folder), FileMode.CreateNew);
            await file.CopyToAsync(stream);
            return (fileName, null);
        }

        public string? GetUrl(string? fileName, string folder)
        {
            if (string.IsNullOrWhiteSpace(fileName)) return null;
            var name = Uri.EscapeDataString(Path.GetFileName(fileName));
            return folder == ImageFolder.Products ? $"/images/{name}" : $"/images/{folder}/{name}";
        }

        public bool Exists(string? fileName, string folder) =>
            !string.IsNullOrWhiteSpace(fileName) && IsImage(fileName) && File.Exists(FilePath(fileName, folder));

        public async Task<List<ImageInfo>> GetAllAsync(string? folder = null)
        {
            var result = new List<ImageInfo>();
            foreach (var name in ImageFolder.All.Where(f => folder == null || f == folder))
            {
                var path = new DirectoryInfo(FolderPath(name));
                if (!path.Exists) continue;

                var owners = await GetOwnersAsync(name);
                result.AddRange(path.EnumerateFiles().Where(f => IsImage(f.Name)).Select(f => new ImageInfo
                {
                    Folder = name,
                    FileName = f.Name,
                    Url = GetUrl(f.Name, name)!,
                    Size = f.Length,
                    AddedAt = f.CreationTime,
                    UsedBy = owners.GetValueOrDefault(f.Name)
                }));
            }
            return result.OrderByDescending(i => i.AddedAt).ToList();
        }

        public async Task<bool> DeleteAsync(string? fileName, string folder)
        {
            if (!Exists(fileName, folder)) return false;
            if ((await GetOwnersAsync(folder)).ContainsKey(Path.GetFileName(fileName!))) return false;
            try
            {
                File.Delete(FilePath(fileName!, folder));
                return true;
            }
            catch (IOException)
            {
                return false; // the file is open somewhere, it can be deleted later on the Pictures page
            }
        }

        // file name -> who uses it
        private async Task<Dictionary<string, string>> GetOwnersAsync(string folder)
        {
            var rows = new List<(string? File, string? Owner)>();
            if (folder == ImageFolder.Products)
            {
                rows.AddRange((await _context.products.Where(p => p.Image != null && p.Image != "").Select(p => new { p.Image, p.ProductName }).ToListAsync())
                    .Select(p => (p.Image, p.ProductName)));
                rows.AddRange((await _context.ProductImages.Join(_context.products, i => i.ProductId, p => p.ProductId, (i, p) => new { i.FileName, p.ProductName }).ToListAsync())
                    .Select(i => ((string?)i.FileName, i.ProductName)));
            }
            else if (folder == ImageFolder.Users)
                rows.AddRange((await _context.Users.OfType<ApplicationUser>().Where(u => u.ImagePath != null && u.ImagePath != "").Select(u => new { u.ImagePath, u.DisplayUsername }).ToListAsync())
                    .Select(u => (u.ImagePath, u.DisplayUsername)));
            else if (!string.IsNullOrEmpty(_setting.Get().Logo))
                rows.Add((_setting.Get().Logo, "Shop logo"));

            return rows.GroupBy(r => Path.GetFileName(r.File!), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => string.Join(", ", g.Select(x => x.Owner ?? "?").Distinct()), StringComparer.OrdinalIgnoreCase);
        }

        private static bool IsImage(string fileName) => Extensions.Contains(Path.GetExtension(fileName).ToLowerInvariant());

        private static string? DetectExtension(byte[] h)
        {
            if (h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF) return ".jpg";
            if (h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47) return ".png";
            if (h[0] == 'G' && h[1] == 'I' && h[2] == 'F' && h[3] == '8') return ".gif";
            if (h[0] == 'R' && h[1] == 'I' && h[2] == 'F' && h[3] == 'F' &&
                h[8] == 'W' && h[9] == 'E' && h[10] == 'B' && h[11] == 'P') return ".webp";
            return null;
        }
    }
}
