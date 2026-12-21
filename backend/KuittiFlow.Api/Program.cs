using KuittiFlow.Api.Services;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
var localOrigins = new[]
{
    "http://localhost:3000", "http://127.0.0.1:3000",
    "http://localhost:5173", "http://127.0.0.1:5173",
    "http://localhost:5254", "http://127.0.0.1:5254"
};

// The service is intended to run beside the local browser demo.
builder.WebHost.ConfigureKestrel(server =>
    server.Limits.MaxRequestBodySize = ReceiptEndpoint.MaxUploadBytes + 64 * 1024);
builder.Services.Configure<FormOptions>(options =>
{
    options.ValueCountLimit = 4;
    options.MemoryBufferThreshold = ReceiptEndpoint.MaxUploadBytes;
});

builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(localOrigins).WithMethods("GET", "POST").WithHeaders("Content-Type")));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddConcurrencyLimiter("ocr", limit =>
    {
        limit.PermitLimit = 2;
        limit.QueueLimit = 0;
    });
});

builder.Services.AddScoped<IOcrService, TesseractOcrService>();
builder.Services.AddScoped<IReceiptParser, ReceiptParser>();
builder.Services.AddScoped<IReceiptValidationService, ReceiptValidationService>();

var app = builder.Build();
// A simple multipart request can reach the server without a CORS preflight.
app.Use(async (context, next) =>
{
    var origin = context.Request.Headers.Origin.ToString();
    if (origin.Length > 0 && !localOrigins.Contains(origin, StringComparer.OrdinalIgnoreCase))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }
    context.Response.Headers.CacheControl = "no-store";
    await next();
});
app.UseCors();
app.UseRateLimiter();

app.MapGet("/api/health", () =>
    Results.Ok(new { status = "ok", service = "KuittiFlow.Api", utc = DateTime.UtcNow }));
app.MapPost("/api/receipts", ReceiptEndpoint.HandleAsync).RequireRateLimiting("ocr");

app.Run();
