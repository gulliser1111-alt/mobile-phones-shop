using Microsoft.Data.Sqlite;
using MobilePhones.App.Data;

namespace MobilePhones.Tests;

/// <summary>Помощники для тестов: чистая БД в памяти с тестовыми данными (п. 9).</summary>
public static class TestDb
{
    public static SqliteConnection Seeded()
    {
        var conn = Database.ConnectInMemory();
        Database.Seed(conn);
        return conn;
    }

    public static int ModelId(SqliteConnection conn, string name)
        => (int)Db.Long(conn, "SELECT id FROM phone_models WHERE name = ?",
                        null, name);

    public static int SellerId(SqliteConnection conn)
        => (int)Db.Long(conn, "SELECT id FROM users WHERE login = 'seller1'");

    public static int ManagerId(SqliteConnection conn)
        => (int)Db.Long(conn, "SELECT id FROM users WHERE login = 'manager1'");

    public static int SupplierId(SqliteConnection conn)
        => (int)Db.Long(conn, "SELECT id FROM suppliers LIMIT 1");
}
