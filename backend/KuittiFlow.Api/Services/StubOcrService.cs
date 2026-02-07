namespace KuittiFlow.Api.Services
{
    public class StubOcrService : IOcrService
    {
        public async Task<string> ExtractTextAsync(Stream imageStream)
        {
            await Task.Delay(300);

            // EI kovakoodattua kauppaa/summaa
            // Palautetaan "raakateksti", jota parsitaan
            return """
            LIDL SUOMI KY
            07.02.2026
            Jauheliha 5.99
            Maito 1.29
            Banaani 1.10
            YHTEENSÄ 8.38 EUR
            """;
        }
    }
}
