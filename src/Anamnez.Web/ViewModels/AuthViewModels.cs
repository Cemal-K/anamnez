using System.ComponentModel.DataAnnotations;
using Anamnez.Web.Domain.Constants;

namespace Anamnez.Web.ViewModels;

public sealed class LoginViewModel
{
    [Required(ErrorMessage = "E-posta adresi zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz."), Display(Name = "E-posta Adresi")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şifre zorunludur.")]
    [DataType(DataType.Password), Display(Name = "Şifre")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Beni Hatırla")]
    public bool RememberMe { get; set; }
    public string? ReturnUrl { get; set; }
}

public sealed class RegisterViewModel
{
    [Required(ErrorMessage = "Ad soyad alanı zorunludur.")]
    [RegularExpression(PetCatalog.PersonNamePattern, ErrorMessage = "Lütfen ad ve soyadınızı yalnızca harflerle girin.")]
    [MaxLength(120, ErrorMessage = "En fazla {1} karakter girebilirsiniz."), Display(Name = "Ad Soyad")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "E-posta adresi zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz."), Display(Name = "E-posta Adresi")]
    public string Email { get; set; } = string.Empty;

    [RegularExpression(PetCatalog.PhonePattern, ErrorMessage = "Geçerli bir telefon girin (örnek: 0532 111 22 33).")]
    [MaxLength(30, ErrorMessage = "En fazla {1} karakter girebilirsiniz."), Display(Name = "Telefon Numarası")]
    public string? PhoneNumber { get; set; }

    [Required(ErrorMessage = "Şifre zorunludur.")]
    [MinLength(4, ErrorMessage = "Şifre en az 4 karakter olmalıdır.")]
    [DataType(DataType.Password), Display(Name = "Şifre")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şifre tekrarı zorunludur.")]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Şifreler birbiriyle eşleşmiyor."), Display(Name = "Şifre Tekrarı")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public sealed class ProfileViewModel
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    public IReadOnlyList<string> Roles { get; set; } = Array.Empty<string>();
    public string? McpTokenHint { get; set; }

    public DateTime? McpTokenCreatedAtUtc { get; set; }
    public string? NewlyGeneratedToken { get; set; }

    public string McpEndpointUrl { get; set; } = string.Empty;
}
