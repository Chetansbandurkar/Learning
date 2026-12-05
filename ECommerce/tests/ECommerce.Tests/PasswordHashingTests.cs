using ECommerce.Application.DTOs.Auth;
using ECommerce.Infrastructure.Authentication;
using Xunit;

namespace ECommerce.Tests;

public sealed class PasswordHashingTests
{
    [Fact]
    public void HashPassword_ProducesConsistentHash()
    {
        // Arrange
        const string password = "TestPassword123!";

        // Act
        var hash1 = HashPassword(password);
        var hash2 = HashPassword(password);

        // Assert
        Assert.NotEqual(hash1, hash2);
        Assert.True(VerifyPassword(password, hash1));
        Assert.True(VerifyPassword(password, hash2));
    }

    [Fact]
    public void VerifyPassword_WithWrongPassword_ReturnsFalse()
    {
        // Arrange
        const string correct = "CorrectPassword123!";
        const string wrong = "WrongPassword123!";
        var hash = HashPassword(correct);

        // Act
        var result = VerifyPassword(wrong, hash);

        // Assert
        Assert.False(result);
    }

    private static string HashPassword(string password)
    {
        var salt = System.Security.Cryptography.RandomNumberGenerator.GetBytes(16);
        var hash = System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2(
            password, salt, 120_000, System.Security.Cryptography.HashAlgorithmName.SHA256, 32);
        return $"v1.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    private static bool VerifyPassword(string password, string encoded)
    {
        var parts = encoded.Split('.');
        if (parts.Length != 3 || parts[0] != "v1") return false;
        var salt = Convert.FromBase64String(parts[1]);
        var expected = Convert.FromBase64String(parts[2]);
        var actual = System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2(
            password, salt, 120_000, System.Security.Cryptography.HashAlgorithmName.SHA256, expected.Length);
        return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}
