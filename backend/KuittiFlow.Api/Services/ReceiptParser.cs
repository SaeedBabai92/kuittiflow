using System.Globalization;
using System.Text.RegularExpressions;
using KuittiFlow.Api.Dtos;

namespace KuittiFlow.Api.Services;

public class ReceiptParser : IReceiptParser
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
        | RegexOptions.NonBacktracking;

    private static readonly Regex Date = new(@"\b\d{1,2}[./-]\d{1,2}[./-]\d{4}\b", Options);
    private static readonly Regex Total = new(@"^(?:YHTEENS[ÄA]|SUMMA|TOTAL|MAKSETTAVA)\b", Options);
    private static readonly Regex Metadata = new(
        @"^(?:ALV|VERO|VAT|TAX|KORTTI|DEBIT|CREDIT|VISA|MASTERCARD|CASH|K[ÄA]TEINEN|VAIHTORAHA|SUBTOTAL|V[ÄA]LISUMMA|EUR)\b", Options);
    private static readonly Regex Price = new(
        @"(?:^|[\s:])(?<price>-?\d{1,7}[.,] *\d{2})\s*(?:EUR|€)?$", Options);

    public ParsedReceipt Parse(string ocrText)
    {
        string? store = null;
        DateOnly? date = null;
        var items = new List<ReceiptItemDto>();
        var totals = new HashSet<decimal>();
        bool beforeTotal = true;
        bool firstLine = true;

        foreach (var line in ocrText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var dateMatch = Date.Match(line);
            if (date is null && dateMatch.Success)
            {
                var value = dateMatch.Value.Replace('/', '.').Replace('-', '.');
                if (DateOnly.TryParseExact(value, "d.M.yyyy", CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out var parsed))
                    date = parsed;
            }

            var price = Price.Match(line);
            bool total = Total.IsMatch(line);
            if (firstLine && !dateMatch.Success && !price.Success && !total &&
                !Metadata.IsMatch(line) && line.Any(char.IsLetter) && line.Length <= 120)
                store = line;
            firstLine = false;

            if (total)
                beforeTotal = false;

            if (!price.Success || !decimal.TryParse(price.Groups["price"].Value.Replace(" ", "").Replace(',', '.'),
                    NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out var amount))
                continue;

            var name = line[..price.Index].Trim();
            // Do not mistake the tail of a grouped thousands amount for the whole price.
            if (Regex.IsMatch(name, @"(?:^|\s)\d{1,3}$") && price.Groups["price"].Value.Replace(" ", "").Length == 6)
                continue;

            if (total)
            {
                // A tax breakdown or a payment is not an authoritative receipt total.
                var label = Total.Replace(name, "").Trim(' ', ':', '\t');
                if (label.Length == 0 || label.Equals("EUR", StringComparison.OrdinalIgnoreCase) || label == "€")
                    totals.Add(amount);
            }
            else if (beforeTotal && !dateMatch.Success && !Metadata.IsMatch(name)
                && name.Any(char.IsLetter) && name.Length <= 160)
            {
                items.Add(new ReceiptItemDto(name, amount));
            }
        }

        // A missing or ambiguous total must be confirmed by hand.
        return new ParsedReceipt(store, date, totals.Count == 1 ? totals.Single() : null, items);
    }
}
