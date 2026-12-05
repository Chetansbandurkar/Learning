namespace ECommerce.Application.Interfaces;

public interface IAIEmbeddingProvider
{
    Task<float[]> GenerateEmbeddingAsync(string text, CancellationToken cancellationToken = default);
}
