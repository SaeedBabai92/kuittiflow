using KuittiFlow.Api.Dtos;

namespace KuittiFlow.Api.Services;

public interface IReceiptParser
{
    ParsedReceipt Parse(string ocrText);
}

public record ParsedReceipt(
    string? StoreName,
    DateOnly? ReceiptDate,
    decimal? TotalAmount,
    IReadOnlyList<ReceiptItemDto> Items);
