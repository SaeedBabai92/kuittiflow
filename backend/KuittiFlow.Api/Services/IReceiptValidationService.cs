using KuittiFlow.Api.Dtos;

namespace KuittiFlow.Api.Services;

public interface IReceiptValidationService
{
    ReceiptSignalsDto Validate(ParsedReceipt receipt);
}
