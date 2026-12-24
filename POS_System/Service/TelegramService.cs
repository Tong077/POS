using System.Threading.Channels;
using POS_System.Models;

namespace POS_System.Service
{
    public class TelegramService : BackgroundService, ITelegramRepository
    {
        // Not from IHttpClientFactory, because that writes the address (with the secret token) to the log
        private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(10) };

        private readonly Channel<(PosSettings Settings, string Text)> _queue =
            Channel.CreateBounded<(PosSettings, string)>(new BoundedChannelOptions(100) { FullMode = BoundedChannelFullMode.DropOldest });
        private readonly ILogger<TelegramService> _logger;
        public TelegramService(ILogger<TelegramService> logger)
        {
            _logger = logger;
        }

        public void Send(PosSettings settings, string text)
        {
            if (settings.TelegramOn) _queue.Writer.TryWrite((settings, text));
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await foreach (var (settings, text) in _queue.Reader.ReadAllAsync(stoppingToken))
            {
                var error = await SendNowAsync(settings, text);
                if (error != null) _logger.LogWarning("Telegram alert was not sent: {Error}", error);
            }
        }

        public async Task<string?> SendNowAsync(PosSettings settings, string text)
        {
            try
            {
                using var response = await Client.PostAsJsonAsync($"https://api.telegram.org/bot{settings.TelegramToken}/sendMessage",
                    new { chat_id = settings.TelegramChatId, text });
                return (int)response.StatusCode switch
                {
                    200 => null,
                    400 or 403 => "Telegram cannot find this chat. Open your bot in Telegram, press Start, and check the chat ID.",
                    401 or 404 => "The Telegram token is wrong.",
                    _ => $"Telegram answered with error {(int)response.StatusCode}. Please try again later."
                };
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                return "Could not reach Telegram. Please check the internet.";
            }
        }
    }
}
