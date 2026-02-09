namespace KuittiFlow.Api.Dtos
{
    public class ReceiptSignalsDto
    {
        // Vaatiiko käyttäjän tarkistusta (yleissignaali)
        public bool NeedsReview { get; set; }

        // Ostorivejä puuttuu tai OCR ei tunnistanut niitä luotettavasti
        public bool ItemsMissing { get; set; }

        // Ostorivien summa ei täsmää kokonaissummaan
        public bool TotalMismatch { get; set; }
    }
}
