using Microsoft.Data.Sqlite;
using MobilePhones.App.Services;

namespace MobilePhones.App.Data;

/// <summary>Подключение к БД SQLite: схема и тестовые данные (seed).</summary>
public static class Database
{
    public const string Schema = """
        CREATE TABLE users (
          id INTEGER PRIMARY KEY AUTOINCREMENT,
          name TEXT NOT NULL,
          login TEXT NOT NULL UNIQUE,
          password_hash TEXT NOT NULL,
          role TEXT NOT NULL CHECK (role IN ('seller','manager'))
        );

        CREATE TABLE manufacturers (
          id INTEGER PRIMARY KEY AUTOINCREMENT,
          name TEXT NOT NULL UNIQUE,
          country TEXT,
          website TEXT
        );

        CREATE TABLE suppliers (
          id INTEGER PRIMARY KEY AUTOINCREMENT,
          name TEXT NOT NULL UNIQUE,
          phone TEXT,
          email TEXT
        );

        CREATE TABLE phone_models (
          id INTEGER PRIMARY KEY AUTOINCREMENT,
          manufacturer_id INTEGER NOT NULL REFERENCES manufacturers(id),
          name TEXT NOT NULL,
          release_year INTEGER,
          os TEXT,
          screen_diagonal REAL,
          ram_gb INTEGER,
          storage_gb INTEGER,
          battery_mah INTEGER,
          price REAL NOT NULL CHECK (price >= 0),
          is_active INTEGER NOT NULL DEFAULT 0,  -- 0=Создана, 1=Актуальна, 2=Снята с производства
          UNIQUE (manufacturer_id, name)
        );

        CREATE TABLE stock (
          model_id INTEGER PRIMARY KEY REFERENCES phone_models(id),
          quantity INTEGER NOT NULL DEFAULT 0 CHECK (quantity >= 0)
        );

        CREATE TABLE supplies (
          id INTEGER PRIMARY KEY AUTOINCREMENT,
          supplier_id INTEGER NOT NULL REFERENCES suppliers(id),
          manager_id INTEGER NOT NULL REFERENCES users(id),
          created_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
        );

        CREATE TABLE supply_items (
          id INTEGER PRIMARY KEY AUTOINCREMENT,
          supply_id INTEGER NOT NULL REFERENCES supplies(id) ON DELETE CASCADE,
          model_id INTEGER NOT NULL REFERENCES phone_models(id),
          quantity INTEGER NOT NULL CHECK (quantity > 0),
          purchase_price REAL NOT NULL CHECK (purchase_price >= 0)
        );

        CREATE TABLE sales (
          id INTEGER PRIMARY KEY AUTOINCREMENT,
          seller_id INTEGER NOT NULL REFERENCES users(id),
          created_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
          status TEXT NOT NULL DEFAULT 'completed' CHECK (status IN ('completed','cancelled'))
        );

        CREATE TABLE sale_items (
          id INTEGER PRIMARY KEY AUTOINCREMENT,
          sale_id INTEGER NOT NULL REFERENCES sales(id) ON DELETE CASCADE,
          model_id INTEGER NOT NULL REFERENCES phone_models(id),
          quantity INTEGER NOT NULL CHECK (quantity > 0),
          sale_price REAL NOT NULL CHECK (sale_price >= 0)
        );
        """;

    /// <summary>Открывает подключение к файловой БД, при необходимости создает схему.</summary>
    public static SqliteConnection Connect(string path)
    {
        var conn = new SqliteConnection($"Data Source={path}");
        conn.Open();
        Initialize(conn);
        return conn;
    }

    /// <summary>Чистая БД в памяти (уникальное имя — для параллельных тестов).</summary>
    public static SqliteConnection ConnectInMemory()
    {
        var conn = new SqliteConnection(
            $"Data Source=file:{Guid.NewGuid():N}?mode=memory&cache=shared");
        conn.Open();
        Initialize(conn);
        return conn;
    }

    private static void Initialize(SqliteConnection conn)
    {
        Db.Exec(conn, "PRAGMA foreign_keys = ON");
        var hasUsers = Db.Long(conn,
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'users'") == 1;
        if (!hasUsers)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = Schema;
            cmd.ExecuteNonQuery();
        }
    }

    /// <summary>Заполняет БД тестовыми данными (п. 9 данных к этапу 3).</summary>
    public static void Seed(SqliteConnection conn)
    {
        Db.Exec(conn,
            "INSERT INTO users (name, login, password_hash, role) VALUES (?, ?, ?, ?)",
            null, "Иванов И.И.", "seller1", AuthService.HashPassword("seller1", "seller123"), "seller");
        Db.Exec(conn,
            "INSERT INTO users (name, login, password_hash, role) VALUES (?, ?, ?, ?)",
            null, "Петрова А.С.", "manager1", AuthService.HashPassword("manager1", "manager123"), "manager");

        foreach (var (name, country, website) in new[]
        {
            ("Samsung", "Корея", "https://www.samsung.com"),
            ("Apple", "США", "https://www.apple.com"),
            ("Xiaomi", "Китай", "https://www.mi.com"),
        })
            Db.Exec(conn,
                "INSERT INTO manufacturers (name, country, website) VALUES (?, ?, ?)",
                null, name, country, website);

        foreach (var (name, phone, email) in new[]
        {
            ("ООО «ТехноСнаб»", "+7 (900) 111-22-33", "sales@tehnosnab.ru"),
            ("ООО «МобилТрейд»", "+7 (900) 444-55-66", "info@mobiltrade.ru"),
        })
            Db.Exec(conn,
                "INSERT INTO suppliers (name, phone, email) VALUES (?, ?, ?)",
                null, name, phone, email);

        var catalog = new CatalogService(conn);
        var models = new[]
        {
            ("Samsung", "Galaxy S24", 2024, "Android", 6.2, 8, 256, 4000, 79990.0),
            ("Apple", "iPhone 15", 2023, "iOS", 6.1, 6, 128, 3349, 89990.0),
            ("Xiaomi", "Redmi Note 13", 2024, "Android", 6.67, 8, 256, 5000, 24990.0),
        };
        var modelIds = new List<int>();
        foreach (var (mfr, name, year, os, diag, ram, storage, batt, price) in models)
        {
            var id = catalog.AddModel(mfr, name, price, year, os, diag, ram, storage, batt);
            catalog.ApproveModel(id);
            modelIds.Add(id);
        }

        var managerId = (int)Db.Long(conn,
            "SELECT id FROM users WHERE login = 'manager1'");
        var supplierId = (int)Db.Long(conn,
            "SELECT id FROM suppliers WHERE name LIKE 'ООО «ТехноСнаб»%'");
        var supplies = new SupplyService(conn);
        supplies.CreateSupply(supplierId, managerId, new List<SupplyItemInput>
        {
            new(modelIds[0], 10, 60000),
            new(modelIds[1], 5, 70000),
            new(modelIds[2], 15, 18000),
        });
    }
}
