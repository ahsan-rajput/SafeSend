namespace SafeSend.Models;

// A secure share. The server only ever stores the AES-GCM ciphertext and IV produced in the
// sender's browser. The decryption key lives in the URL fragment (#...) and never reaches the server.
public class ShareLink
{
    public int Id { get; set; }
    public string OwnerId { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public bool IsRevoked { get; set; }

    // Deliverable 4: real share data.
    public string? PublicId { get; set; }          // unguessable id used in /s/{PublicId}
    public string? CipherText { get; set; }        // base64 AES-GCM ciphertext (null once viewed/expired/revoked)
    public string? Iv { get; set; }                // base64 12-byte AES-GCM IV
    public string? KeyCheck { get; set; }          // base64 SHA-256 of the key, lets the server reject a broken link without burning the view
    public string? ManageTokenHash { get; set; }   // SHA-256 of the sender's watch token (anonymous live notifications)
    public bool OneTimeView { get; set; }
    public int ViewCount { get; set; }
    public DateTime? FirstViewedAtUtc { get; set; }
    public bool IsConsumed { get; set; }

    public const string AnonymousOwner = "anonymous";

    public bool IsAvailable(DateTime nowUtc) =>
        !IsRevoked && !IsConsumed && CipherText is not null && ExpiresAtUtc > nowUtc;

    public string StatusAt(DateTime nowUtc) =>
        IsRevoked ? "Revoked" : IsConsumed ? "Viewed" : ExpiresAtUtc <= nowUtc ? "Expired" : "Active";
}
