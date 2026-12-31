namespace POS_System.Helpers
{
    // khrPerUsd is always "how many riel for 1 dollar", e.g. 4100
    public static class MoneyHelper
    {
        public static bool IsValidCurrency(string? currency) => currency == "USD" || currency == "KHR";

        public static decimal Convert(decimal amount, string? from, string? to, decimal khrPerUsd)
        {
            if (from == to) return amount;
            return to == "KHR" ? amount * khrPerUsd : amount / khrPerUsd;
        }

        // USD keeps 2 decimals, riel has no decimals
        public static decimal Round(decimal amount, string? currency) =>
            Math.Round(amount, currency == "KHR" ? 0 : 2, MidpointRounding.AwayFromZero);

        public static string Format(decimal? amount, string? currency) =>
            currency == "KHR" ? $"{amount ?? 0:N0} ៛" : amount < 0 ? $"-${-amount:N2}" : $"${amount ?? 0:N2}";
    }
}
