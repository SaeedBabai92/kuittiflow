using System.Diagnostics;
using System.Text;

namespace KuittiFlow.Api.Services
{
    public class TesseractOcrService : IOcrService
    {
        private const string TesseractExePath = @"C:\Program Files\Tesseract-OCR\tesseract.exe";

        public async Task<string> ExtractTextAsync(Stream imageStream)
        {
            // Tallennetaan kuva väliaikaisesti
            var tempImagePath = Path.GetTempFileName() + ".png";
            var tempOutputBase = Path.GetTempFileName();

            await using (var fs = File.Create(tempImagePath))
            {
                await imageStream.CopyToAsync(fs);
            }

            var psi = new ProcessStartInfo
            {
                FileName = TesseractExePath,
                Arguments = $"\"{tempImagePath}\" \"{tempOutputBase}\" -l fin+eng",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(psi);
            if (process == null)
                throw new InvalidOperationException("Failed to start Tesseract process");

            await process.WaitForExitAsync();

            var outputTextFile = tempOutputBase + ".txt";
            var text = File.Exists(outputTextFile)
                ? await File.ReadAllTextAsync(outputTextFile, Encoding.UTF8)
                : string.Empty;

            // Siivous
            TryDelete(tempImagePath);
            TryDelete(outputTextFile);

            Console.WriteLine("===== OCR RAW START =====");
            Console.WriteLine(text);
            Console.WriteLine("===== OCR RAW END =====");

            return text;
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch
            {
                // ei kaadeta prosessia siivouksen takia
            }
        }
    }
}
