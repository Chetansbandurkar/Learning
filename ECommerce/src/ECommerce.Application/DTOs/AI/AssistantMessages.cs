using System.ComponentModel.DataAnnotations;

namespace ECommerce.Application.DTOs.AI;

public sealed class AssistantMessageRequest
{
    [Required, StringLength(2000)]
    public string Message { get; set; } = string.Empty;
}

public sealed class AssistantMessageResponse
{
    public string Response { get; set; } = string.Empty;
    public IReadOnlyList<string> Sources { get; set; } = [];
    public IReadOnlyList<string> ToolsCalled { get; set; } = [];
}
