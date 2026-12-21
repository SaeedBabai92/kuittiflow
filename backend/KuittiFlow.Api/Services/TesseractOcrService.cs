using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace KuittiFlow.Api.Services;

public sealed class OcrUnavailableException : Exception;
public sealed class UnreadableImageException : Exception;

public class TesseractOcrService(IConfiguration configuration) : IOcrService
{
    public async Task<string> ExtractTextAsync(Stream imageStream, CancellationToken cancellationToken)
    {
        // Only the operator can configure the executable and language packs.
        // Tesseract reads stdin and emits UTF-8 text on stdout. No user filenames
        // or receipt data are passed to a shell, written to disk or logged here.
        var start = new ProcessStartInfo
        {
            FileName = configuration["Ocr:Executable"] ?? "tesseract",
            ArgumentList = { "stdin", "stdout", "-l", configuration["Ocr:Languages"] ?? "fin+eng", "--psm", "6" },
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            CreateNoWindow = true
        };

        using var process = new Process { StartInfo = start };
        try
        {
            if (!process.Start())
                throw new OcrUnavailableException();
        }
        catch (Win32Exception)
        {
            throw new OcrUnavailableException();
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        using var stop = deadline.Token.Register(() =>
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { /* Already exited. */ }
            catch (Win32Exception) { /* The OS may have reaped the process. */ }
        });

        // Drain both streams while writing so a full pipe cannot deadlock the process.
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        try
        {
            try
            {
                using var input = process.StandardInput.BaseStream;
                await imageStream.CopyToAsync(input, deadline.Token);
            }
            catch (IOException) when (!deadline.IsCancellationRequested)
            {
                // An early exit closes the pipe, for example if language data is missing.
            }
            await process.WaitForExitAsync(deadline.Token);
        }
        catch (Exception ex) when (deadline.IsCancellationRequested && ex is IOException or OperationCanceledException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new TimeoutException();
        }

        var error = await stderr;
        var output = await stdout;
        cancellationToken.ThrowIfCancellationRequested();
        if (deadline.IsCancellationRequested)
            throw new TimeoutException();
        if (error.Contains("Failed loading language", StringComparison.OrdinalIgnoreCase)
            || error.Contains("Could not initialize tesseract", StringComparison.OrdinalIgnoreCase))
            throw new OcrUnavailableException();
        if (process.ExitCode != 0 || string.IsNullOrWhiteSpace(output))
            throw new UnreadableImageException();
        return output;
    }
}
