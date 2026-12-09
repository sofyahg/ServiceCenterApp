using System.Security.Cryptography;

namespace ServiceCenterApp.Models;
/// <summary>Параметры хеша пароля, которые разрешено хранить в базе.</summary>
public sealed record PasswordDigest(byte[] Hash, byte[] Salt, int Iterations);
/// <summary>PBKDF2-HMAC-SHA256 со случайной солью и сравнением без раннего выхода.</summary>
public static class PasswordHasher
{
    public const int DefaultIterations = 600000;
    /// <summary>Проверяет новый пароль.</summary><param name = "password">Новый пароль.</param>
    public static void Validate(string password)
    {
        if (password.Length < 10 || password.Length > 128 || !password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            throw new ArgumentException("Пароль: 10–128 символов, хотя бы одна буква и одна цифра.");
    }

    /// <summary>Создаёт хеш; исходный пароль не сохраняется.</summary><param name = "password">Новый пароль.</param>
    public static PasswordDigest Hash(string password)
    {
        Validate(password);
        byte[] salt = RandomNumberGenerator.GetBytes(32);
        return new(Rfc2898DeriveBytes.Pbkdf2(password, salt, DefaultIterations, HashAlgorithmName.SHA256, 32), salt, DefaultIterations);
    }

    /// <summary>Проверяет пароль.</summary><param name = "password">Введённый пароль.</param><param name = "digest">Сохранённые параметры.</param>
    public static bool Verify(string password, PasswordDigest digest)
    {
        if (password.Length > 128 || digest.Iterations is < 100000 or > 2000000 || digest.Salt.Length < 16 || digest.Hash.Length != 32)
            return false;
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, digest.Salt, digest.Iterations, HashAlgorithmName.SHA256, 32);
        return CryptographicOperations.FixedTimeEquals(hash, digest.Hash);
    }

    /// <summary>Нормализует логин без привязки к регистру.</summary><param name = "login">Логин.</param>
    public static string NormalizeLogin(string login)
    {
        login = login.Trim().ToLowerInvariant();
        if (login.Length is < 3 or > 60 || login.Any(c => !(c is >= 'a' and <= 'z' or >= '0' and <= '9' or '.' or '_' or '-')))
            throw new ArgumentException("Логин: 3–60 латинских букв, цифры, точка, дефис или подчёркивание.");
        return login;
    }
}
