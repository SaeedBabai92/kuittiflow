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

            // 1) Kaupan nimi – pidetään toistaiseksi yksinkertaisena
            result.StoreName = lines.FirstOrDefault() ?? "Unknown";

            // 2) Päivämäärä (vain päivä)
            // (Jos tämä edelleen heittää päivää, korjataan seuraavassa lukitussa vaiheessa erikseen.)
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

            // 3) Kokonaissumma – korjattu logiikka (toimii jo)
            result.TotalAmount = ExtractTotalAmount(lines);

            // 4) Ostorivit – REGEX v1 (löysempi, mutta suodatetaan roskat)
            // Otetaan vain rivit ennen YHTEENSÄ.
            foreach (var line in lines)
            {
                if (Regex.IsMatch(line, @"(?i)\bYHTEENSÄ\b"))
                    break;

                // Ehto: rivin lopussa hinta, sitä ennen nimi
                // Esim: "KANANMUNIA 30 KPL   5,95"
                var match = Regex.Match(line, @"^(?<name>.+?)\s+(?<price>\d+[.,]\d{2})$");
                if (!match.Success)
                    continue;

                var name = match.Groups["name"].Value.Trim();
                if (name.Length < 3)
                    continue;

                // Ohitetaan rivit, jotka ovat käytännössä pelkkää numeroa
                if (Regex.IsMatch(name, @"^\d+$"))
                    continue;

                // (Valinnainen) Ohitetaan selviä ei-tuoterivejä
                // Tällä vältetään osa "ALV", "KORTTI", "DEBIT" -riveistä jos ne sattuvat täsmäämään.
                var upperName = name.ToUpperInvariant();
                if (upperName.Contains("ALV") || upperName.Contains("VERO") || upperName.Contains("DEBIT") || upperName.Contains("EUR"))
                    continue;

                var priceRaw = match.Groups["price"].Value.Replace(',', '.');

                if (!decimal.TryParse(
                        priceRaw,
                        NumberStyles.Number,
                        CultureInfo.InvariantCulture,
                        out var price))
                    continue;

                result.Items.Add((name, price));
            }

            // Confidence – pidetään rehellisenä ja yksinkertaisena
            if (result.TotalAmount.HasValue)
                result.Confidence = result.Items.Count > 0 ? "medium" : "low";
            else
                result.Confidence = "low";

            return result;
        }

        private static decimal? ExtractTotalAmount(List<string> lines)
        {
            decimal bestAmount = 0;
            int bestScore = 0;

            foreach (var line in lines)
            {
                var match = Regex.Match(line, @"(\d+[.,]\d{2})");
                if (!match.Success)
                    continue;

                var raw = match.Value.Replace(',', '.');

                if (!decimal.TryParse(
                        raw,
                        NumberStyles.Number,
                        CultureInfo.InvariantCulture,
                        out var amount))
                    continue;

                int score = 0;
                var upper = line.ToUpperInvariant();

                if (upper.Contains("YHTEENS")) score += 100;
                if (upper.Contains("SUMMA")) score += 80;
                if (upper.Contains("TOTAL")) score += 80;
                if (upper.Contains("DEBIT")) score += 70;
                if (upper.Contains("EUR")) score += 30;

                if (upper.Contains("ALV")) score -= 100;
                if (upper.Contains("VERO")) score -= 100;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestAmount = amount;
                }
            }

            return bestScore > 0 ? bestAmount : null;
        }
    }
}
