using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Hacek.Api.Features.Game.Domain;

/// <summary>Room codes, host/teacher tokens, session ids. Tokens are stored only as SHA-256 hashes and
/// compared in constant time.</summary>
public static class RoomTokens
{
    /// <summary>openapi.yaml Code pattern ^[A-HJ-NP-Z2-9]{6}$ (no I, O, 0, 1).</summary>
    public const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public const int CodeLength = 6;

    public static string NewCode() => RandomNumberGenerator.GetString(CodeAlphabet, CodeLength);

    public static bool IsValidCode(string? code) =>
        code is { Length: CodeLength } && code.All(c => CodeAlphabet.Contains(c, StringComparison.Ordinal));

    /// <summary>128-bit random, base64url without padding (22 chars).</summary>
    public static string NewToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(16));

    public static string Hash(string token) =>
        Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    /// <summary>Constant-time comparison of a presented token against a stored <see cref="Hash"/>.</summary>
    public static bool Matches(string? token, string storedHash)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 64 || string.IsNullOrEmpty(storedHash))
            return false;
        var presented = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        byte[] expected;
        try
        {
            expected = Base64Url.DecodeFromChars(storedHash);
        }
        catch (FormatException)
        {
            return false;
        }
        return CryptographicOperations.FixedTimeEquals(presented, expected);
    }

    /// <summary>Client session ids are UUIDs ("D" format).</summary>
    public static bool IsValidSessionId(string? sessionId) =>
        sessionId is { Length: 36 } && Guid.TryParseExact(sessionId, "D", out _);

    public static ulong NewSeed() => BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(8));
}
