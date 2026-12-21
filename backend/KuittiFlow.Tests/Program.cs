using System.Net.Http.Headers;
using KuittiFlow.Api.Dtos;
using KuittiFlow.Api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Configuration;

var parser = new ReceiptParser();
var validation = new ReceiptValidationService();
int passed = 0;

void Check(string name, bool condition)
{
    if (!condition)
        throw new InvalidOperationException($"FAILED: {name}");
    Console.WriteLine($"PASS  {name}");
    passed++;
}

const string sample = """
    Lähikauppa
    07.02.2026
    Maito 1,29
    Kahvi 4, 20
    Alennus -1,00
    YHTEENSÄ: 4,49 €
    ALV 0,38
    VISA 4,49
    """;

var fi = parser.Parse(sample);
Check("Finnish merchant and date", fi.StoreName == "Lähikauppa" && fi.ReceiptDate == new DateOnly(2026, 2, 7));
Check("Discounts and spaced decimal digits", fi.Items.Count == 3 && fi.Items[1].Amount == 4.20m
    && fi.Items[2].Amount == -1m);
Check("Payments and tax are excluded", fi.TotalAmount == 4.49m && !validation.Validate(fi).NeedsReview);

var en = parser.Parse("Grocery\r\n1/2/2026\r\nAPPLE 2.30\r\nSUBTOTAL 2.30\r\nVAT 0.30\r\nTOTAL:2.30 EUR");
Check("English total and slash date", en.TotalAmount == 2.30m && en.Items.Count == 1
    && en.ReceiptDate == new DateOnly(2026, 2, 1));
Check("Invalid date and no store", validation.Validate(parser.Parse("31-02-2025\nMaito 2,00\nSumma 2,00"))
    is { DateMissing: true, StoreMissing: true, NeedsReview: true });
Check("Never infer a total from an item", parser.Parse("Kauppa\nItem 4,99\nCASH 4,99").TotalAmount is null);
Check("Conflicting totals", parser.Parse("TOTAL 2.00\nMAKSETTAVA 3,00").TotalAmount is null);
Check("Repeated matching totals", parser.Parse("TOTAL 2.00\nYHTEENSA 2,00").TotalAmount == 2m);
Check("Ambiguous digits are not prices", parser.Parse("Test\nKahvi 5595\nTOTAL 5595").Items.Count == 0);
Check("Thousands cannot be silently truncated", parser.Parse("TOTAL 1 200,00").TotalAmount is null);
Check("Missing text", validation.Validate(parser.Parse("")) is { TotalMissing: true, ItemsMissing: true, NeedsReview: true });
Check("Two cents of rounding", !validation.Validate(fi with { TotalAmount = 4.51m }).TotalMismatch);
Check("Larger mismatch needs review", validation.Validate(fi with { TotalAmount = 4.52m }) is
    { TotalMismatch: true, NeedsReview: true });

// These partial image headers exercise validation. A fake OCR service isolates the HTTP contract.
byte[] png = [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82, 0, 0, 0, 12, 0, 0, 0, 8];
byte[] jpg = [255, 216, 255, 224, 0, 4, 0, 0, 255, 194, 0, 11, 8, 0, 8, 0, 12, 1, 1, 0, 0, 255, 217, 0];

async Task<IResult> Upload(byte[] bytes, string media = "image/png", string name = "image",
    IOcrService? ocr = null, int copies = 1)
{
    using var multipart = new MultipartFormDataContent();
    for (int i = 0; i < copies; i++)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(media);
        multipart.Add(file, name, "../../ignored.png");
    }

    var request = new DefaultHttpContext().Request;
    request.ContentType = multipart.Headers.ContentType!.ToString();
    request.Body = await multipart.ReadAsStreamAsync();
    request.HttpContext.Features.Set<IFormFeature>(new FormFeature(request, new FormOptions
    {
        MemoryBufferThreshold = ReceiptEndpoint.MaxUploadBytes + 1
    }));
    return await ReceiptEndpoint.HandleAsync(request, ocr ?? new FakeOcr(sample), parser, validation, default);
}

static int? Status(IResult result) => ((IStatusCodeHttpResult)result).StatusCode;

var ok = await Upload(png);
Check("PNG upload and receipt response", Status(ok) == 200
    && ((IValueHttpResult)ok).Value is ReceiptResponseDto
        { TotalAmount: 4.49m, Currency: "EUR", Confidence: "medium", Signals.NeedsReview: false });
Check("Progressive JPEG with metadata", Status(await Upload(jpg, "image/jpeg")) == 200);
Check("Wrong field", Status(await Upload(png, name: "file")) == 400);
Check("Multiple files", Status(await Upload(png, copies: 2)) == 400);
Check("Empty file", Status(await Upload([])) == 400);
Check("Size limit", Status(await Upload(new byte[ReceiptEndpoint.MaxUploadBytes + 1])) == 413);
Check("Mismatched media type", Status(await Upload(png, "image/jpeg")) == 415);
Check("Unknown image bytes", Status(await Upload(new byte[80])) == 415);
Check("JPEG invalid segment length", Status(await Upload([.. jpg[..4], 255, 255, .. jpg[6..]], "image/jpeg")) == 415);
Check("Oversized dimensions", Status(await Upload([.. png[..16], 0, 0, 64, 0, 0, 0, 64, 0])) == 415);
Check("Unreadable image", Status(await Upload(png, ocr: new FakeOcr("", new UnreadableImageException()))) == 422);
Check("Timeout", Status(await Upload(png, ocr: new FakeOcr("", new TimeoutException()))) == 504);
var unavailable = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
{
    ["Ocr:Executable"] = Path.Combine(AppContext.BaseDirectory, "missing-tesseract")
}).Build();
Check("Missing Tesseract", Status(await Upload(png, ocr: new TesseractOcrService(unavailable))) == 503);

if (args is ["--ocr-sample", var path])
{
    var config = new ConfigurationBuilder().AddEnvironmentVariables().Build();
    var receipt = await Upload(await File.ReadAllBytesAsync(path), ocr: new TesseractOcrService(config));
    Check("Real Tesseract PNG", Status(receipt) == 200 &&
        ((IValueHttpResult)receipt).Value is ReceiptResponseDto { TotalAmount: 3.39m, Items.Count: 2 });
}

Console.WriteLine($"{passed} checks passed.");

sealed class FakeOcr(string text, Exception? error = null) : IOcrService
{
    public Task<string> ExtractTextAsync(Stream imageStream, CancellationToken cancellationToken)
    {
        if (imageStream.Position != 0)
            throw new InvalidOperationException("The decoder must receive the entire file.");
        return error is null ? Task.FromResult(text) : Task.FromException<string>(error);
    }
}
