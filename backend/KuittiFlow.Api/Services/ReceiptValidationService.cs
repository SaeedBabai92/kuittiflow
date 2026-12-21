using KuittiFlow.Api.Dtos;

namespace KuittiFlow.Api.Services;

public class ReceiptValidationService : IReceiptValidationService
{
    public ReceiptSignalsDto Validate(ParsedReceipt receipt)
    {
        // Allow a two-cent rounding difference without replacing the printed total.
        bool mismatch = receipt.TotalAmount is decimal total && receipt.Items.Count > 0
            && Math.Abs(total - receipt.Items.Sum(item => item.Amount)) > 0.02m;

        return new ReceiptSignalsDto(
            ItemsMissing: receipt.Items.Count == 0,
            TotalMismatch: mismatch,
            TotalMissing: receipt.TotalAmount is null,
            DateMissing: receipt.ReceiptDate is null,
            StoreMissing: string.IsNullOrWhiteSpace(receipt.StoreName));
    }
}
