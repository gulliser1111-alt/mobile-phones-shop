using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using MobilePhones.App.Data;
using MobilePhones.App.Domain;

namespace MobilePhones.App.Services;

public record AuthUser(int Id, string Name, string Login, string Role);

/// <summary>Авторизация пользователей (продавец / менеджер).</summary>
public class AuthService
{
    private readonly SqliteConnection _conn;

    public AuthService(SqliteConnection conn) => _conn = conn;

    /// <summary>SHA-256 от связки «логин:пароль» (логин играет роль соли).</summary>
    public static string HashPassword(string login, string password)
        => Convert.ToHexString(
               SHA256.HashData(Encoding.UTF8.GetBytes($"{login}:{password}")))
           .ToLowerInvariant();

    /// <summary>Возвращает данные пользователя и его роль или бросает AuthException.</summary>
    public AuthUser Login(string login, string password)
    {
        var user = Db.QueryOne(_conn,
            "SELECT id, name, login, password_hash, role FROM users WHERE login = ?",
            r => new AuthUser(r.GetInt32(0), r.GetString(1), r.GetString(2),
                              r.GetString(4)),
            login);
        if (user is null)
            throw new AuthException("Ошибка авторизации: пользователь не найден");
        var storedHash = (string?)Db.Scalar(_conn,
            "SELECT password_hash FROM users WHERE login = ?", null, login);
        if (storedHash != HashPassword(login, password))
            throw new AuthException("Ошибка авторизации: неверный логин или пароль");
        return user;
    }
}
