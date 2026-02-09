using System.Globalization;
using System.Text.RegularExpressions;

namespace KuittiFlow.Api.Services
{
    public class ReceiptParser : IReceiptParser
    {
        public ParsedReceipt Parse(string ocrText)
        {
            var result = new ParsedReceipt();

            if (string.IsNullOrWhiteSpace(ocrText))
                return result;

            var lines = ocrText
                .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                .Select(l => l.Trim())
                .Where(l => !string.IsNullOrWhiteSpace(l))
                .ToList();

            // 1) Kaupan nimi = ensimmäinen järkevä rivi
            result.StoreName = lines.FirstOrDefault() ?? "Unknown";

            // 2) Päivämäärä (päivä riittää)
            var dateMatch = Regex.Match(
                ocrText,
                @"\b(?<d>\d{1,2})[.\-\/](?<m>\d{1,2})[.\-\/](?<y>\d{4})\b"
            );

            if (dateMatch.Success)
            {
                var dateStr =
                    $"{dateMatch.Groups["d"].Value}.{dateMatch.Groups["m"].Value}.{dateMatch.Groups["y"].Value}";

                if (DateTime.TryParseExact(
                        dateStr,
                        "d.M.yyyy",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out var dt))
                {
                    result.ReceiptDate = dt.Date;
                }
            }

            // 3) Kokonaissumma (YHTEENSÄ)
            result.TotalAmount = TryFindTotalAmount(ocrText);

            // 4) Ostosrivit: vain ennen YHTEENSÄ
            foreach (var line in lines)
            {
                // Lopetetaan kun tullaan YHTEENSÄ-kohtaan
                if (Regex.IsMatch(line, @"(?i)\bYHTEENSÄ\b"))
                    break;

                // Hyväksytään vain: NIMI + HINTA
                // esim: "KANANMUNIA 30 KPL   5,95"
                var match = Regex.Match(
                    line,
                    @"^(?<name>[A-ZÅÄÖ0-9\s\-]+)\s+(?<price>\d+[.,]\d{2})$"
                );

                if (!match.Success)
                    continue;

                var name = match.Groups["name"].Value.Trim();
                var priceRaw = match.Groups["price"].Value.Replace(',', '.');

                if (!decimal.TryParse(
                        priceRaw,
                        NumberStyles.Number,
                        CultureInfo.InvariantCulture,
                        out var price))
                    continue;

                result.Items.Add((name, price));
            }

            // Confidence: rehellinen ja yksinkertainen
            if (result.Items.Count > 0 && result.TotalAmount.HasValue)
                result.Confidence = "medium";
            else
                result.Confidence = "low";

            return result;
        }

        private static decimal? TryFindTotalAmount(string text)
        {
            var match = Regex.Match(
                text,
                @"(?i)\bYHTEENSÄ\b.*?(?<amt>\d+[.,]\d{2})"
            );

            if (match.Success)
            {
                var raw = match.Groups["amt"].Value.Replace(',', '.');

                if (decimal.TryParse(
                        raw,
                        NumberStyles.Number,
                        CultureInfo.InvariantCulture,
                        out var value))
                    return value;
            }

            return null;
        }
    }
}
