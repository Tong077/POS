using Microsoft.EntityFrameworkCore;
using POS_System.Data;
using POS_System.Models;

namespace POS_System.Service
{
    // Sends the report of the day to Telegram at the time from Shop Settings.
    // Was the computer off at that time? Then it is sent when the system starts again, also the next morning.
    public class DailyReportService : BackgroundService
    {
        private const string LastSent = "DailyReportLastSent"; // a row in the Settings table
        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<DailyReportService> _logger;
        public DailyReportService(IServiceScopeFactory scopes, ILogger<DailyReportService> logger)
        {
            _scopes = scopes;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await Task.Yield();
            while (!stoppingToken.IsCancellationRequested)
            {
                var wait = TimeSpan.FromMinutes(1);
                try
                {
                    if (!await CheckAsync(DateTime.Now, stoppingToken)) wait = TimeSpan.FromMinutes(10); // no internet: try again later
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning(ex, "The daily report was not sent.");
                    wait = TimeSpan.FromMinutes(10);
                }
                try { await Task.Delay(wait, stoppingToken); } catch (OperationCanceledException) { return; }
            }
        }

        // false = Telegram did not accept it
        private async Task<bool> CheckAsync(DateTime now, CancellationToken stoppingToken)
        {
            using var scope = _scopes.CreateScope();
            var settings = scope.ServiceProvider.GetRequiredService<ISettingRepository>().Get();
            if (!settings.TelegramOn || !settings.DailyReport || !TimeSpan.TryParse(settings.DailyReportTime, out var time)) return true;

            var context = scope.ServiceProvider.GetRequiredService<EntityConntext>();
            var row = await context.Settings.FirstOrDefaultAsync(s => s.Name == LastSent, stoppingToken);
            var day = now.TimeOfDay >= time ? now.Date : now.Date.AddDays(-1);
            if (row?.Value != null && string.CompareOrdinal(row.Value, day.ToString("yyyy-MM-dd")) >= 0) return true;

            // The first time: start with today, not with an old day
            if (row != null || day == now.Date)
            {
                var reports = scope.ServiceProvider.GetRequiredService<IReportRepository>();
                var report = await reports.GetAsync(day, day);
                if (report.SaleCount > 0 || report.RefundCount > 0 || day == now.Date)
                {
                    var error = await scope.ServiceProvider.GetRequiredService<ITelegramRepository>().SendNowAsync(settings, await reports.ToMessageAsync(report));
                    if (error != null)
                    {
                        _logger.LogWarning("The daily report was not sent: {Error}", error);
                        return false;
                    }
                }
            }
            if (row == null) context.Settings.Add(row = new Setting { Name = LastSent });
            row.Value = day.ToString("yyyy-MM-dd");
            await context.SaveChangesAsync(stoppingToken);
            return true;
        }
    }
}
