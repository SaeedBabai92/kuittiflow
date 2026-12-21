namespace KuittiFlow.Api.Dtos;

public record ReceiptResponseDto(
    Guid ReceiptId,
    string? StoreName,
    DateOnly? ReceiptDate,
    decimal? TotalAmount,
    string Currency,
    string Confidence,
    IReadOnlyList<ReceiptItemDto> Items,
    ReceiptSignalsDto Signals);
