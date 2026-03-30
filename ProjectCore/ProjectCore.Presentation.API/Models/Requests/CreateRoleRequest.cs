using System.ComponentModel.DataAnnotations;

namespace ProjectCore.Presentation.API.Models.Requests;

public sealed class CreateRoleRequest
{
    [Required]
    public string RoleName { get; set; } = string.Empty;

    public string? Description { get; set; }
}
