using System.ComponentModel.DataAnnotations;

namespace ECommerce.Application.DTOs.Auth;

public sealed class AssignRoleRequest
{
    [Required, RegularExpression("Admin|Customer")]
    public string Role { get; set; } = "Customer";
}
