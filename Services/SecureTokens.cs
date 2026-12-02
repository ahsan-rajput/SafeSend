using System.Security.Cryptography;
using System.Text;

namespace SafeSend.Services;

public static class SecureTokens
{
    // URL-safe random token (no padding). 16 bytes = 128 bits.
    public static string Create(int byteCount = 16)
    {
        var bytes = RandomNumberGenerator.GetBytes(byteCount);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    public static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    public static bool FixedTimeEquals(string? a, string? b)
    {
        if (a is null || b is null) return false;
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));
    }

    public static bool IsBase64(string value, int? exactBytes, int maxBytes, out int decodedLength)
    {
        decodedLength = 0;
        if (string.IsNullOrWhiteSpace(value) || value.Length % 4 != 0) return false;
        var buffer = new byte[value.Length / 4 * 3];
        if (!Convert.TryFromBase64String(value, buffer, out decodedLength)) return false;
        if (exactBytes.HasValue && decodedLength != exactBytes.Value) return false;
        return decodedLength > 0 && decodedLength <= maxBytes;
    }
}
