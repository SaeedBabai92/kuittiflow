using KuittiFlow.Api.Dtos;

namespace KuittiFlow.Api.Services;

public static class ReceiptEndpoint
{
    public const int MaxUploadBytes = 8 * 1024 * 1024;

    public static async Task<IResult> HandleAsync(
        HttpRequest request,
        IOcrService ocr,
        IReceiptParser parser,
        IReceiptValidationService validation,
        CancellationToken cancellationToken)
    {
        if (!request.HasFormContentType ||
            !request.ContentType!.StartsWith("multipart/form-data", StringComparison.OrdinalIgnoreCase))
            return Results.Problem("Use multipart/form-data with an image field.", statusCode: 415);

        IFormCollection form;
        try
        {
            form = await request.ReadFormAsync(cancellationToken);
        }
        catch (BadHttpRequestException ex)
        {
            return Results.Problem("Cannot read the upload.", statusCode: ex.StatusCode);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException)
        {
            return Results.Problem("Invalid multipart form.", statusCode: 400);
        }

        if (form.Files.Count != 1 || form.Files["image"] is not { Length: > 0 } file)
            return Results.Problem("Upload one non-empty image.", statusCode: 400);
        if (file.Length > MaxUploadBytes)
            return Results.Problem("The image must be at most 8 MiB.", statusCode: 413);

        await using var image = file.OpenReadStream();
        if (!ImageHeader.IsSupported(image, file.ContentType))
            return Results.Problem("Use a JPEG or PNG of at most 32 megapixels.", statusCode: 415);
        image.Position = 0;

        try
        {
            var text = await ocr.ExtractTextAsync(image, cancellationToken);
            var parsed = parser.Parse(text);
            var signals = validation.Validate(parsed);
            return Results.Ok(new ReceiptResponseDto(
                Guid.NewGuid(), parsed.StoreName, parsed.ReceiptDate, parsed.TotalAmount, "EUR",
                signals.NeedsReview ? "low" : "medium", parsed.Items, signals));
        }
        catch (OcrUnavailableException)
        {
            return Results.Problem("Check the Tesseract executable and language packs.", statusCode: 503);
        }
        catch (UnreadableImageException)
        {
            return Results.Problem("No readable text found. Try a clearer image.", statusCode: 422);
        }
        catch (TimeoutException)
        {
            return Results.Problem("OCR timed out. Try a smaller image.", statusCode: 504);
        }
    }
}
