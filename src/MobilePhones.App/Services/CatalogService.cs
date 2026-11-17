using Microsoft.Data.Sqlite;
using MobilePhones.App.Data;
using MobilePhones.App.Domain;

namespace MobilePhones.App.Services;

public record ModelRow(int Id, string Manufacturer, string Name,
    int? ReleaseYear, string? Os, double? ScreenDiagonal, int? RamGb,
    int? StorageGb, int? BatteryMah, double Price, ModelStatus Status, int Stock)
{
    public string StatusName => Status.Name();
}

public record ManufacturerRow(int Id, string Name, string? Country, string? Website);

public record SupplierRow(int Id, string Name, string? Phone, string? Email);

/// <summary>
/// Справочники: модели телефонов, производители, поставщики.
/// Бизнес-правила (зафиксированы в README):
///   * продавать можно модели «Актуальна» и «Снята с производства» при остатке > 0;
///   * поставлять можно только модели «Актуальна»;
///   * вывести из ассортимента снятую модель можно только при остатке = 0.
/// </summary>
public class CatalogService
{
    private readonly SqliteConnection _conn;

    private static readonly (string Column, string Title)[] RequiredForApproval =
    {
        ("release_year", "год выпуска"), ("os", "ОС"),
        ("screen_diagonal", "диагональ экрана"), ("ram_gb", "ОЗУ"),
        ("storage_gb", "память"), ("battery_mah", "емкость АКБ"),
    };

    public CatalogService(SqliteConnection conn) => _conn = conn;

    // ---------------- Модели телефонов ----------------

    /// <summary>Добавляет модель в статусе «Создана». Возвращает id модели.</summary>
    public int AddModel(string manufacturerName, string name, double price,
        int? releaseYear = null, string? os = null, double? screenDiagonal = null,
        int? ramGb = null, int? storageGb = null, int? batteryMah = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Название модели не может быть пустым");
        if (price < 0)
            throw new DomainException("Цена должна быть неотрицательным числом");
        var mfrId = Db.Scalar(_conn,
            "SELECT id FROM manufacturers WHERE name = ?", null, manufacturerName);
        if (mfrId is null)
            throw new NotFoundException(
                $"Производитель «{manufacturerName}» не найден");
        try
        {
            return (int)Db.Long(_conn, """
                INSERT INTO phone_models
                (manufacturer_id, name, release_year, os, screen_diagonal,
                 ram_gb, storage_gb, battery_mah, price, is_active)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, 0);
                SELECT last_insert_rowid();
                """, null, mfrId, name.Trim(), releaseYear, os, screenDiagonal,
                ramGb, storageGb, batteryMah, price);
        }
        catch (SqliteException)
        {
            throw new DomainException(
                $"Модель «{name}» производителя «{manufacturerName}» уже существует");
        }
    }

    private static ModelRow MapModel(SqliteDataReader r) => new(
        r.GetInt32(0), r.GetString(1), r.GetString(2),
        r.IsDBNull(3) ? null : r.GetInt32(3),
        r.IsDBNull(4) ? null : r.GetString(4),
        r.IsDBNull(5) ? null : r.GetDouble(5),
        r.IsDBNull(6) ? null : r.GetInt32(6),
        r.IsDBNull(7) ? null : r.GetInt32(7),
        r.IsDBNull(8) ? null : r.GetInt32(8),
        r.GetDouble(9), (ModelStatus)r.GetInt32(10), r.GetInt32(11));

    private const string ModelSelect = """
        SELECT m.id, f.name, m.name, m.release_year, m.os, m.screen_diagonal,
               m.ram_gb, m.storage_gb, m.battery_mah, m.price, m.is_active,
               COALESCE(s.quantity, 0)
        FROM phone_models m
        JOIN manufacturers f ON f.id = m.manufacturer_id
        LEFT JOIN stock s ON s.model_id = m.id
        """;

    public ModelRow GetModel(int modelId)
        => Db.QueryOne(_conn, ModelSelect + " WHERE m.id = ?", MapModel, modelId)
           ?? throw new NotFoundException($"Модель с id={modelId} не найдена");

    /// <summary>Редактирует характеристики модели (null — поле не меняется).</summary>
    public void EditModel(int modelId, string? name = null, int? releaseYear = null,
        string? os = null, double? screenDiagonal = null, int? ramGb = null,
        int? storageGb = null, int? batteryMah = null, double? price = null)
    {
        GetModel(modelId);
        if (price < 0)
            throw new DomainException("Цена должна быть неотрицательным числом");
        var updates = new List<string>();
        var values = new List<object?>();
        void Set(string column, object? value)
        {
            if (value is null) return;
            updates.Add($"{column} = ?");
            values.Add(value);
        }
        Set("name", name); Set("release_year", releaseYear); Set("os", os);
        Set("screen_diagonal", screenDiagonal); Set("ram_gb", ramGb);
        Set("storage_gb", storageGb); Set("battery_mah", batteryMah);
        Set("price", price);
        if (updates.Count == 0) return;
        values.Add(modelId);
        Db.Exec(_conn,
            $"UPDATE phone_models SET {string.Join(", ", updates)} WHERE id = ?",
            null, values.ToArray());
    }

    // ---------------- Жизненный цикл ----------------

    /// <summary>Создана -> Актуальна (только при заполненных обязательных характеристиках).</summary>
    public void ApproveModel(int modelId)
    {
        var model = GetModel(modelId);
        if (model.Status != ModelStatus.Created)
            throw new DomainException(
                "Утвердить можно только модель в статусе «Создана»");
        object?[] raw = { model.ReleaseYear, model.Os, model.ScreenDiagonal,
                          model.RamGb, model.StorageGb, model.BatteryMah };
        var missing = RequiredForApproval
            .Zip(raw, (c, v) => (c, v))
            .Where(x => x.v is null)
            .Select(x => x.c.Title)
            .ToList();
        if (missing.Count > 0)
            throw new DomainException(
                "Нельзя утвердить модель: не заполнены характеристики: "
                + string.Join(", ", missing));
        Db.Exec(_conn, "UPDATE phone_models SET is_active = 1 WHERE id = ?",
                null, modelId);
    }

    /// <summary>Актуальна -> Снята с производства.</summary>
    public void DiscontinueModel(int modelId)
    {
        var model = GetModel(modelId);
        if (model.Status != ModelStatus.Active)
            throw new DomainException(
                "Снять с производства можно только модель в статусе «Актуальна»");
        Db.Exec(_conn, "UPDATE phone_models SET is_active = 2 WHERE id = ?",
                null, modelId);
    }

    /// <summary>
    /// Переход в конечное состояние.
    /// «Создана -> [конечное]»: карточка удаляется физически (истории быть не может).
    /// «Снята с производства -> [конечное]» [остаток = 0]: модель переводится в
    /// статус «Выведена из ассортимента», история продаж и поставок сохраняется.
    /// </summary>
    public void RemoveModel(int modelId)
    {
        var model = GetModel(modelId);
        if (model.Status == ModelStatus.Created)
        {
            Db.Exec(_conn, "DELETE FROM stock WHERE model_id = ?", null, modelId);
            Db.Exec(_conn, "DELETE FROM phone_models WHERE id = ?", null, modelId);
            return;
        }
        if (model.Status != ModelStatus.Discontinued)
            throw new DomainException(
                "Вывести из ассортимента можно только модель "
                + "в статусе «Снята с производства»");
        if (model.Stock > 0)
            throw new DomainException(
                $"Нельзя вывести модель из ассортимента: остаток на складе "
                + $"{model.Stock} шт. (требуется 0)");
        Db.Exec(_conn, "UPDATE phone_models SET is_active = 3 WHERE id = ?",
                null, modelId);
        Db.Exec(_conn, "DELETE FROM stock WHERE model_id = ?", null, modelId);
    }

    // ---------------- Просмотр и поиск ----------------

    /// <summary>Модельный ряд (без выведенных из ассортимента).</summary>
    public List<ModelRow> ListModels(bool includeInactive = true)
    {
        var models = Db.Query(_conn, ModelSelect + """
             WHERE m.is_active != 3
             ORDER BY f.name, m.name
            """, MapModel);
        return includeInactive
            ? models
            : models.Where(m => m.Status != ModelStatus.Created).ToList();
    }

    /// <summary>Поиск моделей по названию, производителю, характеристикам и цене.</summary>
    public List<ModelRow> SearchModels(string? name = null,
        string? manufacturer = null, double? minPrice = null,
        double? maxPrice = null, string? os = null, int? minRamGb = null)
    {
        var sql = ModelSelect + " WHERE m.is_active != 3";
        var values = new List<object?>();
        void Filter(string condition, object? value)
        {
            if (value is null or "") return;
            sql += condition;
            values.Add(value);
        }
        Filter(" AND LOWER(m.name) LIKE ?",
               name is null ? null : $"%{name.ToLower()}%");
        Filter(" AND LOWER(f.name) LIKE ?",
               manufacturer is null ? null : $"%{manufacturer.ToLower()}%");
        Filter(" AND m.price >= ?", minPrice);
        Filter(" AND m.price <= ?", maxPrice);
        Filter(" AND LOWER(m.os) = ?", os?.ToLower());
        Filter(" AND m.ram_gb >= ?", minRamGb);
        sql += " ORDER BY m.price";
        return Db.Query(_conn, sql, MapModel, values.ToArray());
    }

    // ---------------- Производители ----------------

    public int AddManufacturer(string name, string? country = null, string? website = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Название производителя не может быть пустым");
        try
        {
            return (int)Db.Long(_conn, """
                INSERT INTO manufacturers (name, country, website) VALUES (?, ?, ?);
                SELECT last_insert_rowid();
                """, null, name.Trim(), country, website);
        }
        catch (SqliteException)
        {
            throw new DomainException($"Производитель «{name}» уже существует");
        }
    }

    public void EditManufacturer(int id, string? name = null,
        string? country = null, string? website = null)
    {
        var updates = new List<string>();
        var values = new List<object?>();
        if (name is not null) { updates.Add("name = ?"); values.Add(name); }
        if (country is not null) { updates.Add("country = ?"); values.Add(country); }
        if (website is not null) { updates.Add("website = ?"); values.Add(website); }
        if (updates.Count == 0) return;
        values.Add(id);
        var affected = Db.Exec(_conn,
            $"UPDATE manufacturers SET {string.Join(", ", updates)} WHERE id = ?",
            null, values.ToArray());
        if (affected == 0)
            throw new NotFoundException($"Производитель с id={id} не найден");
    }

    public void DeleteManufacturer(int id)
    {
        var used = Db.Long(_conn,
            "SELECT COUNT(*) FROM phone_models WHERE manufacturer_id = ?", null, id);
        if (used > 0)
            throw new DomainException(
                "Нельзя удалить производителя: у него есть модели в справочнике");
        if (Db.Exec(_conn, "DELETE FROM manufacturers WHERE id = ?", null, id) == 0)
            throw new NotFoundException($"Производитель с id={id} не найден");
    }

    public List<ManufacturerRow> ListManufacturers()
        => Db.Query(_conn, "SELECT id, name, country, website FROM manufacturers ORDER BY name",
            r => new ManufacturerRow(r.GetInt32(0), r.GetString(1),
                r.IsDBNull(2) ? null : r.GetString(2),
                r.IsDBNull(3) ? null : r.GetString(3)));

    // ---------------- Поставщики ----------------

    public int AddSupplier(string name, string? phone = null, string? email = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Название поставщика не может быть пустым");
        try
        {
            return (int)Db.Long(_conn, """
                INSERT INTO suppliers (name, phone, email) VALUES (?, ?, ?);
                SELECT last_insert_rowid();
                """, null, name.Trim(), phone, email);
        }
        catch (SqliteException)
        {
            throw new DomainException($"Поставщик «{name}» уже существует");
        }
    }

    public void EditSupplier(int id, string? name = null,
        string? phone = null, string? email = null)
    {
        var updates = new List<string>();
        var values = new List<object?>();
        if (name is not null) { updates.Add("name = ?"); values.Add(name); }
        if (phone is not null) { updates.Add("phone = ?"); values.Add(phone); }
        if (email is not null) { updates.Add("email = ?"); values.Add(email); }
        if (updates.Count == 0) return;
        values.Add(id);
        var affected = Db.Exec(_conn,
            $"UPDATE suppliers SET {string.Join(", ", updates)} WHERE id = ?",
            null, values.ToArray());
        if (affected == 0)
            throw new NotFoundException($"Поставщик с id={id} не найден");
    }

    public List<SupplierRow> ListSuppliers()
        => Db.Query(_conn, "SELECT id, name, phone, email FROM suppliers ORDER BY name",
            r => new SupplierRow(r.GetInt32(0), r.GetString(1),
                r.IsDBNull(2) ? null : r.GetString(2),
                r.IsDBNull(3) ? null : r.GetString(3)));
}
