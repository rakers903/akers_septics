using System.Security.Cryptography;

namespace AkersSeptics.Core.Staffing;

/// <summary>
/// PBKDF2 password hashing for <see cref="StaffUser.PasswordHash"/>. No
/// third-party package is added for this (bcrypt/argon2 are not already
/// referenced anywhere in the solution) — <see cref="Rfc2898DeriveBytes"/>
/// is part of the BCL and sufficient for a small internal staff login, not
/// a customer-facing account system.
/// </summary>
public static class PasswordHasher
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Iterations = 210_000;

    /// <summary>Format: <c>{iterations}.{base64(salt)}.{base64(hash)}</c>, self-describing so <see cref="Verify"/> keeps working if <see cref="Iterations"/> changes later.</summary>
    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);
        return $"{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string password, string encoded)
    {
        var parts = encoded.Split('.');
        if (parts.Length != 3 || !int.TryParse(parts[0], out var iterations))
        {
            return false;
        }

        var salt = Convert.FromBase64String(parts[1]);
        var expectedHash = Convert.FromBase64String(parts[2]);
        var actualHash = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expectedHash.Length);

        return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
    }
}
