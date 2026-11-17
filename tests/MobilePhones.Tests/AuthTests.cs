using MobilePhones.App.Data;
using MobilePhones.App.Domain;
using MobilePhones.App.Services;

namespace MobilePhones.Tests;

/// <summary>Модульные тесты: авторизация (п. 10.1 плана тестов).</summary>
public class AuthTests
{
    [Fact]
    public void Login_Success_ReturnsUserAndRole()
    {
        using var conn = TestDb.Seeded();
        var user = new AuthService(conn).Login("seller1", "seller123");
        Assert.Equal("seller1", user.Login);
        Assert.Equal("seller", user.Role);
        Assert.Equal("Иванов И.И.", user.Name);
    }

    [Fact]
    public void Login_ManagerRole()
    {
        using var conn = TestDb.Seeded();
        var user = new AuthService(conn).Login("manager1", "manager123");
        Assert.Equal("manager", user.Role);
    }

    [Fact]
    public void Login_WrongPassword_Throws()
    {
        using var conn = TestDb.Seeded();
        Assert.Throws<AuthException>(
            () => new AuthService(conn).Login("seller1", "wrong-password"));
    }

    [Fact]
    public void Login_UnknownLogin_Throws()
    {
        using var conn = TestDb.Seeded();
        Assert.Throws<AuthException>(
            () => new AuthService(conn).Login("nobody", "seller123"));
    }

    [Fact]
    public void Password_StoredOnlyAsHash()
    {
        using var conn = TestDb.Seeded();
        var hash = (string)Db.Scalar(conn,
            "SELECT password_hash FROM users WHERE login = 'seller1'")!;
        Assert.NotEqual("seller123", hash);
        Assert.Equal(64, hash.Length); // SHA-256 hex
    }
}
