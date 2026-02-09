using KuittiFlow.Api.Dtos;

namespace KuittiFlow.Api.Services
{
    public interface IReceiptValidationService
    {
        ReceiptSignalsDto Validate(
          decimal totalAmount,
          IEnumerable<ReceiptItemDto>? items,
          DateTime? receiptDate
      );
    }
}
