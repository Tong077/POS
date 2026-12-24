using System.Globalization;
using System.Reflection;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using POS_System.Data;
using POS_System.Models;

namespace POS_System.Service
{
    public class SettingService : ISettingRepository
    {
        private const string CacheKey = "pos-settings";
        private static readonly PropertyInfo[] Fields = typeof(PosSettings).GetProperties().Where(p => p.CanWrite).ToArray();

        private readonly EntityConntext _context;
        private readonly IConfiguration _configuration;
        private readonly IMemoryCache _cache;
        private readonly ILogger<SettingService> _logger;
        public SettingService(EntityConntext context, IConfiguration configuration, IMemoryCache cache, ILogger<SettingService> logger)
        {
            _context = context;
            _configuration = configuration;
            _cache = cache;
            _logger = logger;
        }

        public PosSettings Get()
        {
            if (_cache.TryGetValue(CacheKey, out PosSettings? saved)) return saved!;

            var settings = _configuration.GetSection("Pos").Get<PosSettings>() ?? new PosSettings();
            try
            {
                var rows = _context.Settings.AsNoTracking().ToDictionary(s => s.Name, s => s.Value);
                foreach (var field in Fields)
                {
                    if (!rows.TryGetValue(field.Name, out var value)) continue;
                    if (field.PropertyType == typeof(string)) field.SetValue(settings, value);
                    else if (value != null) field.SetValue(settings, Convert.ChangeType(value, field.PropertyType, CultureInfo.InvariantCulture));
                }
                _cache.Set(CacheKey, settings);
            }
            catch (SqlException ex)
            {
                // The database is not updated yet: the login page must still open
                _logger.LogError(ex, "Could not read the settings. Run: dotnet ef database update");
            }
            return settings;
        }

        public async Task SaveAsync(PosSettings settings)
        {
            var rows = await _context.Settings.ToDictionaryAsync(s => s.Name);
            foreach (var field in Fields)
            {
                var value = Convert.ToString(field.GetValue(settings), CultureInfo.InvariantCulture);
                value = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
                if (rows.TryGetValue(field.Name, out var row)) row.Value = value;
                else _context.Settings.Add(new Setting { Name = field.Name, Value = value });
            }
            await _context.SaveChangesAsync();
            _cache.Remove(CacheKey);
        }
    }
}
