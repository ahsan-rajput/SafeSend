using System.ComponentModel.DataAnnotations;

namespace SafeSend.Models;

public class CreateShareLinkViewModel
{
    [Required, StringLength(80, MinimumLength = 2)]
    public string Label { get; set; } = string.Empty;

    [Required]
    public DateTime ExpiresAtLocal { get; set; }

    // ISO-8601 UTC time computed in the browser, so the expiry is correct even when the
    // server runs in a different time zone (for example UTC on Azure).
    public string? ExpiresAtUtc { get; set; }

    public bool OneTimeAccess { get; set; } = true;

    [Required(ErrorMessage = "Encrypted content is missing. Please try again.")]
    public string CipherText { get; set; } = string.Empty;

    [Required(ErrorMessage = "Encryption IV is missing. Please try again."), StringLength(32)]
    public string Iv { get; set; } = string.Empty;

    [Required(ErrorMessage = "Key check is missing. Please try again."), StringLength(64)]
    public string KeyCheck { get; set; } = string.Empty;

    // Remembered in session to pre-select the dropdown next time.
    public int? PresetHours { get; set; }
}
