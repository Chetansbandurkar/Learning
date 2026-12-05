using ECommerce.Application.DTOs.AI;

namespace ECommerce.Application.Interfaces;

public interface IAIAssistantService
{
    Task<AssistantMessageResponse> GetResponseAsync(string userId, string message, CancellationToken cancellationToken = default);
    Task RefreshProductEmbeddingsAsync(CancellationToken cancellationToken = default);
}
