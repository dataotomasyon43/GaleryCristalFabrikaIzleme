using System.Security.Cryptography;

namespace FactoryMonitor.Infrastructure.Security;

/// <summary>PBKDF2-SHA256, "tekrar.tuz.özet" biçiminde saklanır.</summary>
public static class PasswordHash
{
    private const int Iterations = 100_000;

    public static string Create(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        return $"{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(Derive(password, salt, Iterations))}";
    }

    public static bool Verify(string password, string stored)
    {
        var p = stored.Split('.');
        try
        {
            return p.Length == 3 && int.TryParse(p[0], out var n) && n > 0
                && CryptographicOperations.FixedTimeEquals(Derive(password, Convert.FromBase64String(p[1]), n), Convert.FromBase64String(p[2]));
        }
        catch (FormatException) { return false; }
    }

    private static byte[] Derive(string password, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, 32);
}
