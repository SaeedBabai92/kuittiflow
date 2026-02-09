using System;
using System.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Json;
using KuittiFlow.Api.Dtos;
using KuittiFlow.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// JSON-konfiguraatio
builder.Services.Configure<JsonOptions>(options =>
{
    // oletukset riittävät
});

// CORS: KuittiFlow PWA + local dev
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

// ✅ OCR (oikea, offline) – suomi + englanti
builder.Services.AddScoped<IOcrService, TesseractOcrService>();

// ✅ Parseri omana palveluna
builder.Services.AddScoped<IReceiptParser, ReceiptParser>();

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
// RECEIPTS – Upload -> OCR -> Parser -> DTO + Signals
// =======================================================
app.MapPost("/api/receipts", async (
    HttpRequest request,
    IOcrService ocrService,
    IReceiptParser receiptParser
) =>
{
    if (!request.HasFormContentType)
        return Results.BadRequest("Expected multipart/form-data");

    var form = await request.ReadFormAsync();
    var file = form.Files.GetFile("image");

    if (file == null || file.Length == 0)
        return Results.BadRequest("Receipt image is required");

    // 1) OCR
    string ocrText;
    await using (var stream = file.OpenReadStream())
    {
        ocrText = await ocrService.ExtractTextAsync(stream);
    }

    // 2) Parseri
    var parsed = receiptParser.Parse(ocrText);

    // 3) Items DTO-muotoon
    var items = parsed.Items
        .Select(i => new ReceiptItemDto
        {
            Name = i.Name,
            Amount = i.Amount
        })
        .ToList();

    // 4) Signaalit (ammattilainen tapa: ei estä, vaan kertoo)
    var totalAmount = parsed.TotalAmount ?? 0.00m;
    var sumOfItems = items.Sum(i => i.Amount);

    var itemsMissing = items.Count == 0;

    // Toleranssi 0.02€ (pyöristykset)
    var totalMismatch = (!itemsMissing) && Math.Abs(sumOfItems - totalAmount) > 0.02m;

    var needsReview = itemsMissing || totalMismatch;

    // 5) Response DTO
    var response = new ReceiptResponseDto
    {
        ReceiptId = Guid.NewGuid(),
        StoreName = parsed.StoreName,
        ReceiptDate = parsed.ReceiptDate ?? DateTime.UtcNow.Date,
        TotalAmount = totalAmount,
        Currency = "EUR",
        Confidence = parsed.Confidence,
        Items = items,
        Signals = new ReceiptSignalsDto
        {
            NeedsReview = needsReview,
            ItemsMissing = itemsMissing,
            TotalMismatch = totalMismatch
        }

    };

    return Results.Ok(response);
});

app.Run();
