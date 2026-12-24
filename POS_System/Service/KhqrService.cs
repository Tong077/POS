using kh.gov.nbc.bakong_khqr;
using kh.gov.nbc.bakong_khqr.model;
using POS_System.Models;
using QRCoder;

namespace POS_System.Service
{
    // Makes the KHQR code with the package of the National Bank of Cambodia. It works without internet.
    // It does NOT check that the money arrived: the cashier must look at the bank app.
    public class KhqrService : IKhqrRepository
    {
        public const int ValidMinutes = 10;

        public (string? Svg, string? Code, string? Error) Create(decimal amount, string currency, PosSettings settings)
        {
            if (!settings.KhqrOn) return (null, null, "Please add your Bakong account in Shop Settings.");
            if (amount <= 0) return (null, null, "The amount must be more than zero.");

            var response = BakongKHQR.GenerateIndividual(new IndividualInfo
            {
                BakongAccountID = settings.KhqrAccount,
                Currency = currency == "KHR" ? KHQRCurrency.KHR : KHQRCurrency.USD,
                Amount = (double)amount,
                MerchantName = string.IsNullOrEmpty(settings.KhqrName) ? Shorten(settings.ShopName, 25) : settings.KhqrName,
                MerchantCity = string.IsNullOrEmpty(settings.KhqrCity) ? "Phnom Penh" : settings.KhqrCity,
                ExpirationTimestamp = DateTimeOffset.UtcNow.AddMinutes(ValidMinutes).ToUnixTimeMilliseconds()
            });
            if (response.Status.Code != 0 || response.Data == null) return (null, null, response.Status.Message ?? "The KHQR code could not be made.");

            using var data = QRCodeGenerator.GenerateQrCode(response.Data.QR, QRCodeGenerator.ECCLevel.M);
            var svg = new SvgQRCode(data).GetGraphic(8);
            return (svg, response.Data.QR, null);
        }

        private static string Shorten(string text, int length) => text.Length <= length ? text : text[..length];
    }
}
