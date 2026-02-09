using KuittiFlow.Api.Dtos;

namespace KuittiFlow.Api.Services
{
    public class ReceiptValidationService : IReceiptValidationService
    {
        public ReceiptSignalsDto Validate(
     decimal totalAmount,
     IEnumerable<ReceiptItemDto>? items,
     DateTime? receiptDate
 )

        {
            var signals = new ReceiptSignalsDto();

            // 1) Puuttuuko ostorivejä
            signals.ItemsMissing = items == null || !items.Any();

            // 2) Täsmääkö ostorivien summa kokonaissummaan
            if (items != null && items.Any())
            {
                var itemsSum = items.Sum(i => i.Amount);

                // sallitaan pieni OCR / pyöristysheitto
                signals.TotalMismatch = Math.Abs(itemsSum - totalAmount) > 0.02m;
            }
            else
            {
                signals.ItemsMissing = true;
            }


            // 3) Tarvitseeko käyttäjän tarkistaa
            signals.NeedsReview =
                signals.ItemsMissing ||
                signals.TotalMismatch;

            return signals;
        }
    }
}
