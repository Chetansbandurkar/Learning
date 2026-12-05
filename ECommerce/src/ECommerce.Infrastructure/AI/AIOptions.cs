namespace ECommerce.Infrastructure.AI;

public sealed class AIOptions
{
    public const string SectionName = "AI";
    public bool Enabled { get; set; } = false;
    public string Provider { get; set; } = "openai";
    public string ApiKey { get; set; } = string.Empty;
    public string EmbeddingModel { get; set; } = "text-embedding-3-small";
    public string ChatModel { get; set; } = "gpt-4o-mini";
    public int EmbeddingDimension { get; set; } = 1536;
    public float SimilarityThreshold { get; set; } = 0.7f;
    public int MaxContextProducts { get; set; } = 5;
}
