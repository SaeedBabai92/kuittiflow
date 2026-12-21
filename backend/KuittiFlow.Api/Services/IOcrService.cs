namespace KuittiFlow.Api.Services;

public interface IOcrService
{
    Task<string> ExtractTextAsync(Stream imageStream, CancellationToken cancellationToken);
}
