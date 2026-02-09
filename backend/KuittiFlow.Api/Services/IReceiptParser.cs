using System.Collections.Generic;

namespace KuittiFlow.Api.Services
{
    public interface IReceiptParser
    {
        ParsedReceipt Parse(string ocrText);
    }

    // Parserin tulosobjekti, jota sekä Program.cs että validointi käyttävät
    public class ParsedReceipt
    {
        public string StoreName { get; set; } = "Unknown";
        public DateTime? ReceiptDate { get; set; }
        public decimal? TotalAmount { get; set; }
        public string Confidence { get; set; } = "low";

        public List<(string Name, decimal Amount)> Items { get; set; } = new();
    }
}
