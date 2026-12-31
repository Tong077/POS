using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using POS_System.Helpers;
using POS_System.Models;
using POS_System.Service;

namespace POS_System.Controllers
{
    [Authorize(Roles = "Admin")]
    public class SettingController : Controller
    {
        private readonly ISettingRepository _setting;
        private readonly IImageRepository _image;
        private readonly ITelegramRepository _telegram;
        private readonly IKhqrRepository _khqr;
        public SettingController(ISettingRepository setting, IImageRepository image, ITelegramRepository telegram, IKhqrRepository khqr)
        {
            _setting = setting;
            _image = image;
            _telegram = telegram;
            _khqr = khqr;
        }

        public IActionResult Index() => View("Index", _setting.Get());

        [HttpPost]
        public async Task<IActionResult> Save(PosSettings settings, IFormFile? logoFile, bool removeLogo, bool removeTelegram)
        {
            var old = _setting.Get();
            settings.Logo = old.Logo;

            // The token is never sent to the page. Empty = keep the old one
            if (removeTelegram) { settings.TelegramToken = null; settings.TelegramChatId = null; }
            else if (string.IsNullOrWhiteSpace(settings.TelegramToken)) settings.TelegramToken = old.TelegramToken;

            if (ModelState.IsValid && settings.KhqrOn)
            {
                var test = _khqr.Create(1, "USD", settings);
                if (test.Error != null) ModelState.AddModelError("KhqrAccount", "KHQR: " + test.Error);
            }
            if (!ModelState.IsValid) return View("Index", settings);

            if (logoFile is { Length: > 0 })
            {
                var (fileName, error) = await _image.UploadAsync(logoFile, ImageFolder.Shop);
                if (error != null)
                {
                    ModelState.AddModelError("Logo", error);
                    return View("Index", settings);
                }
                settings.Logo = fileName;
            }
            else if (removeLogo) settings.Logo = null;

            // The token is secret: the log only says that it changed
            var changes = ActivityHelper.Changes(typeof(PosSettings).GetProperties()
                .Where(p => p.CanWrite && p.Name is not (nameof(PosSettings.TelegramToken) or nameof(PosSettings.Logo)))
                .Select(p => (System.Text.RegularExpressions.Regex.Replace(p.Name, "(?<=[a-z])[A-Z]", m => " " + m.Value.ToLower()), p.GetValue(old), p.GetValue(settings))).ToArray())
                + (settings.TelegramToken != old.TelegramToken ? " Telegram token changed." : "") + (settings.Logo != old.Logo ? " Logo changed." : "");
            await _setting.SaveAsync(settings);
            this.Log("Shop settings saved." + (changes == "" ? " Nothing was different." : changes));
            if (settings.Logo != old.Logo) await _image.DeleteAsync(old.Logo, ImageFolder.Shop);
            this.ToastSuccess("Settings were saved.");
            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> TestTelegram()
        {
            var settings = _setting.Get();
            var error = settings.TelegramOn
                ? await _telegram.SendNowAsync(settings, $"✅ {settings.ShopName}: Telegram alerts are working.")
                : "Please save the token and chat ID first.";
            if (error == null) this.Log("Telegram test message sent.");
            if (error == null) this.ToastSuccess("Sent! Please check Telegram.");
            else this.ToastError(error);
            return RedirectToAction("Index");
        }
    }
}
