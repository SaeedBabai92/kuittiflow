namespace KuittiFlow.Api.Dtos
{
    public class ReceiptResponseDto
    {
        public Guid ReceiptId { get; set; }
        public string StoreName { get; set; } = string.Empty;
        public DateTime ReceiptDate { get; set; }
        public decimal TotalAmount { get; set; }
        public string Currency { get; set; } = "EUR";
        public string Confidence { get; set; } = "mock";
    }
}
