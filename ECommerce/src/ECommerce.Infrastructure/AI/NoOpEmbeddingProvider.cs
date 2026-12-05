using ECommerce.Application.Interfaces;

namespace ECommerce.Infrastructure.AI;

public sealed class NoOpEmbeddingProvider : IAIEmbeddingProvider
{
    private readonly int _dimension;

    public NoOpEmbeddingProvider(int dimension = 1536)
    {
        _dimension = dimension;
    }

    public Task<float[]> GenerateEmbeddingAsync(string text, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new float[_dimension]);
    }
}
