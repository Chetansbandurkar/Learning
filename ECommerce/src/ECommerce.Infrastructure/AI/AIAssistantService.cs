using ECommerce.Application.DTOs.AI;
using ECommerce.Application.Interfaces;
using ECommerce.Domain.Entities;
using ECommerce.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ECommerce.Infrastructure.AI;

public sealed class AIAssistantService(
    IAIEmbeddingProvider embeddingProvider,
    IProductRepository productRepository,
    IOrderService orderService,
    AppDbContext context,
    IOptions<AIOptions> options) : IAIAssistantService
{
    private readonly AIOptions _options = options.Value;
    private readonly AppDbContext _context = context;

    public async Task<AssistantMessageResponse> GetResponseAsync(string userId, string message, CancellationToken cancellationToken = default)
    {
        var messageEmbedding = await embeddingProvider.GenerateEmbeddingAsync(message, cancellationToken);
        var similarProducts = await FindSimilarProductsAsync(messageEmbedding, cancellationToken);

        var ragContext = BuildRAGContext(message, similarProducts);
        var response = ConstructResponse(message, ragContext, similarProducts);

        return response;
    }

    public async Task RefreshProductEmbeddingsAsync(CancellationToken cancellationToken = default)
    {
        var products = await productRepository.Query()
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        foreach (var product in products)
        {
            var text = $"{product.Name}. {product.Description}. Price: ${product.Price}";
            var embedding = await embeddingProvider.GenerateEmbeddingAsync(text, cancellationToken);

            var existing = await _context.ProductEmbeddings
                .FirstOrDefaultAsync(e => e.ProductId == product.Id, cancellationToken);

            if (existing is not null)
            {
                existing.EmbeddingVector = embedding;
                existing.UpdatedAt = DateTime.UtcNow;
            }
            else
            {
                _context.ProductEmbeddings.Add(new ProductEmbedding
                {
                    Id = Guid.NewGuid(),
                    ProductId = product.Id,
                    EmbeddingVector = embedding,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                });
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<Product>> FindSimilarProductsAsync(float[] queryEmbedding, CancellationToken cancellationToken)
    {
        var embeddings = await _context.ProductEmbeddings
            .Include(e => e.Product)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var scored = embeddings
            .Where(e => e.EmbeddingVector != null)
            .Select(e => new { e.Product, Similarity = CosineSimilarity(queryEmbedding, e.EmbeddingVector!) })
            .Where(x => x.Similarity >= _options.SimilarityThreshold)
            .OrderByDescending(x => x.Similarity)
            .Take(_options.MaxContextProducts)
            .Select(x => x.Product)
            .ToList();

        return scored;
    }

    private string BuildRAGContext(string message, IReadOnlyList<Product> products)
    {
        if (!products.Any())
            return "No relevant product information found in the knowledge base.";

        var context = "Relevant products matching the user query:\n\n";
        foreach (var product in products)
        {
            context += $"- {product.Name} (${product.Price}, Stock: {product.StockQuantity}): {product.Description}\n";
        }
        return context;
    }

    private AssistantMessageResponse ConstructResponse(string message, string context, IReadOnlyList<Product> sourceProducts)
    {
        var response = $"Based on our product catalog: {context}\n\nTo help you better, please ask about specific products or categories.";
        var sources = sourceProducts.Select(p => p.Name).ToList();
        var tools = new List<string> { "SearchProducts" };

        return new AssistantMessageResponse
        {
            Response = response,
            Sources = sources,
            ToolsCalled = tools
        };
    }

    private static float CosineSimilarity(float[] vectorA, float[] vectorB)
    {
        if (vectorA.Length != vectorB.Length)
            return 0;

        float dot = 0, magA = 0, magB = 0;
        for (int i = 0; i < vectorA.Length; i++)
        {
            dot += vectorA[i] * vectorB[i];
            magA += vectorA[i] * vectorA[i];
            magB += vectorB[i] * vectorB[i];
        }

        var denominator = (float)Math.Sqrt(magA) * (float)Math.Sqrt(magB);
        return denominator == 0 ? 0 : dot / denominator;
    }
}
