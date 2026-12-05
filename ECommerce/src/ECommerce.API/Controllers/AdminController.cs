using ECommerce.Application.DTOs.Auth;
using ECommerce.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.API.Controllers;

[ApiController]
[Authorize(Policy = "AdminOnly")]
[Route("api/admin")]
public sealed class AdminController(IAuthService authService) : ControllerBase
{
    [HttpPut("users/{userId:guid}/role")]
    public async Task<IActionResult> AssignRole(Guid userId, AssignRoleRequest request, CancellationToken cancellationToken)
    {
        await authService.AssignRoleAsync(userId, request.Role, cancellationToken);
        return NoContent();
    }
}
