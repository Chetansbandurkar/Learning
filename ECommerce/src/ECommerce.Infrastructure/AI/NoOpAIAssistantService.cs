using ECommerce.Application.DTOs.AI;
using ECommerce.Application.Interfaces;

namespace ECommerce.Infrastructure.AI;

public sealed class NoOpAIAssistantService : IAIAssistantService
{
    public Task<AssistantMessageResponse> GetResponseAsync(string userId, string message, CancellationToken cancellationToken = default) =>
        Task.FromResult(new AssistantMessageResponse
        {
            Response = "AI features are disabled. Enable in configuration to use AI assistant."
        });

    public Task RefreshProductEmbeddingsAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
