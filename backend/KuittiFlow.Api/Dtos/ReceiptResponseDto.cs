namespace KuittiFlow.Api.Dtos
{
    public class ReceiptResponseDto
    {
        public Guid ReceiptId { get; set; }

        public string StoreName { get; set; } = string.Empty;

        // Päivämäärä on tärkeä, kellonaika ei
        public DateTime ReceiptDate { get; set; }

        public decimal TotalAmount { get; set; }

        public string Currency { get; set; } = "EUR";

        // low / medium / high
        public string Confidence { get; set; } = "low";

        // Ostorivit
        public List<ReceiptItemDto> Items { get; set; } = new();

        // ✅ TÄHÄN lisätään signaalit
        public ReceiptSignalsDto Signals { get; set; } = new();
    }
}
