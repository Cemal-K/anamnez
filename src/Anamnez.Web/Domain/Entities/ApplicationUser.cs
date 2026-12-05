using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace Anamnez.Web.Domain.Entities;

public class ApplicationUser : IdentityUser
{
    [Required]
    [MaxLength(120)]
    public string FullName { get; set; } = string.Empty;

    [MaxLength(64)]
    public string? McpTokenHash { get; set; }

    [MaxLength(20)]
    public string? McpTokenHint { get; set; }

    public DateTime? McpTokenCreatedAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Veterinarian? VeterinarianProfile { get; set; }

    public ICollection<Pet> Pets { get; set; } = new List<Pet>();
}
