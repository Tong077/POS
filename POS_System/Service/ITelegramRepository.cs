using POS_System.Models;

namespace POS_System.Service
{
    public interface ITelegramRepository
    {
        // Sends in the background, so selling never waits for the internet
        void Send(PosSettings settings, string text);
        // Sends now. Gives back an error message, or null when it worked
        Task<string?> SendNowAsync(PosSettings settings, string text);
    }
}
