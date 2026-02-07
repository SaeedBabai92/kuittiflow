using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Json;
using KuittiFlow.Api.Dtos;
using KuittiFlow.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// JSON-konfiguraation ankkuri (laajennetaan myöhemmin)
builder.Services.Configure<JsonOptions>(options =>
{
    // oletusasetukset riittävät tässä vaiheessa
});

// CORS: sallitaan KuittiFlow PWA + local dev
builder.Services.AddCors(options =>
{
    options.AddPolicy("KuittiFlowCors", policy =>
    {
        policy
            .WithOrigins(
                "https://saeedbabai92.github.io",
                "http://localhost:3000",
                "http://localhost:5173"
            )
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

// ✅ OCR-palvelu (nyt stub, myöhemmin oikea OCR samalla rajapinnalla)
builder.Services.AddScoped<IOcrService, StubOcrService>();

var app = builder.Build();

app.UseCors("KuittiFlowCors");


// =======================================================
// HEALTH
// =======================================================
app.MapGet("/api/health", () =>
{
    return Results.Ok(new
    {
        status = "ok",
        service = "KuittiFlow.Api",
        utc = DateTime.UtcNow
    });
});


// =======================================================
// RECEIPTS – Upload (multipart) -> OCR text -> Parse -> Response DTO
// =======================================================
app.MapPost("/api/receipts", async (HttpRequest request, IOcrService ocrService) =>
{
    if (!request.HasFormContentType)
        return Results.BadRequest("Expected multipart/form-data");

    var form = await request.ReadFormAsync();
    var file = form.Files.GetFile("image");

    if (file == null || file.Length == 0)
        return Results.BadRequest("Receipt image is required");

    // 1) OCR vaihe (nyt stub, myöhemmin oikea OCR)
    string ocrText;
    await using (var stream = file.OpenReadStream())
    {
        ocrText = await ocrService.ExtractTextAsync(stream);
    }

    // 2) Parsitaan minimi: store + date + total
    var parsed = ReceiptParsing.Parse(ocrText);

    // 3) Palautetaan DTO
    var response = new ReceiptResponseDto
    {
        ReceiptId = Guid.NewGuid(),
        StoreName = parsed.StoreName,
        ReceiptDate = parsed.ReceiptDate ?? DateTime.UtcNow.Date,
        TotalAmount = parsed.TotalAmount ?? 0.00m,
        Currency = "EUR",
        Confidence = parsed.Confidence
    };

    return Results.Ok(response);
});

app.Run();


// =======================================================
// Pieni sisäinen parseri (foundation-vaiheeseen ok)
// Myöhemmin siirretään omaan tiedostoon / palveluun.
// =======================================================
internal static class ReceiptParsing
{
    internal sealed class ParsedReceipt
    {
        public string StoreName { get; set; } = "Unknown";
        public DateTime? ReceiptDate { get; set; }
        public decimal? TotalAmount { get; set; }
        public string Confidence { get; set; } = "low";
    }

    internal static ParsedReceipt Parse(string ocrText)
    {
        var result = new ParsedReceipt();

        if (string.IsNullOrWhiteSpace(ocrText))
            return result;

        // Normalisoidaan rivit
        var lines = ocrText
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();

        // 1) Kaupan nimi: ensimmäinen ei-tyhjä rivi (heuristiikka)
        if (lines.Count > 0)
            result.StoreName = lines[0];

        // 2) Päivämäärä: etsitään dd.MM.yyyy tai dd-MM-yyyy
        // (Kuitit vaihtelevat, tämä on foundation-tason heuristiikka)
        var dateMatch = Regex.Match(ocrText, @"\b(?<d>\d{2})[.\-\/](?<m>\d{2})[.\-\/](?<y>\d{4})\b");
        if (dateMatch.Success)
        {
            var dateStr = $"{dateMatch.Groups["d"].Value}.{dateMatch.Groups["m"].Value}.{dateMatch.Groups["y"].Value}";
            if (DateTime.TryParseExact(dateStr, "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                result.ReceiptDate = dt.Date;
        }

        // 3) Kokonaissumma: etsitään avainsanojen jälkeen viimeinen rahasumma
        // Tuetaan piste/ pilkku desimaalina.
        // Esim: "YHTEENSÄ 8.38", "TOTAL 12,50", "SUM 9,99"
        var total = TryFindTotalAmount(ocrText);
        if (total.HasValue)
            result.TotalAmount = total.Value;

        // Confidence: jos saatiin sekä date että total → medium, jos vain toinen → low
        if (result.TotalAmount.HasValue && result.ReceiptDate.HasValue)
            result.Confidence = "medium";
        else if (result.TotalAmount.HasValue || result.ReceiptDate.HasValue)
            result.Confidence = "low";
        else
            result.Confidence = "low";

        return result;
    }

    private static decimal? TryFindTotalAmount(string text)
    {
        // Etsitään rivejä, joissa on total-avainsana ja summa
        var patterns = new[]
        {
            @"(?i)\b(YHTEENSÄ|YHT\.?|TOTAL|SUMMA|SUM)\b.*?(?<amt>\d+[.,]\d{2})",
            @"(?i)\b(YHTEENSÄ|YHT\.?|TOTAL|SUMMA|SUM)\b.*?(?<amt>\d+)"
        };

        foreach (var p in patterns)
        {
            var m = Regex.Match(text, p);
            if (m.Success)
            {
                var raw = m.Groups["amt"].Value.Trim();

                // normalisoidaan desimaalierotin
                raw = raw.Replace(',', '.');

                if (decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
                    return value;
            }
        }

        // Fallback: jos ei löydy total-avainsanaa, otetaan viimeinen "xx,yy" tai "xx.yy"
        var allMoney = Regex.Matches(text, @"\b\d+[.,]\d{2}\b");
        if (allMoney.Count > 0)
        {
            var raw = allMoney[allMoney.Count - 1].Value.Replace(',', '.');
            if (decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
                return value;
        }

        return null;
    }
}
