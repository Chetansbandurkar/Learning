using ECommerce.Application.DTOs.AI;
using ECommerce.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace ECommerce.API.Controllers;

[ApiController]
[Authorize]
[Route("api/ai")]
public sealed class AIAssistantController(IAIAssistantService assistantService) : ControllerBase
{
    [HttpPost("chat")]
    public async Task<ActionResult<AssistantMessageResponse>> Chat(
        AssistantMessageRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var response = await assistantService.GetResponseAsync(userId, request.Message, cancellationToken);
        return Ok(response);
    }
}
