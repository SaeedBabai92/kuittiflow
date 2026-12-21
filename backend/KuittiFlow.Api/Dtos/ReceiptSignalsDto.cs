namespace KuittiFlow.Api.Dtos;

public record ReceiptSignalsDto(
    bool ItemsMissing, bool TotalMismatch, bool TotalMissing, bool DateMissing, bool StoreMissing)
{
    public bool NeedsReview => ItemsMissing || TotalMismatch || TotalMissing || DateMissing || StoreMissing;
}
