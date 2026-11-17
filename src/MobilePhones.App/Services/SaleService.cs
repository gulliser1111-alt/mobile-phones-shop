using Microsoft.Data.Sqlite;
using MobilePhones.App.Data;
using MobilePhones.App.Domain;

namespace MobilePhones.App.Services;

public record SaleItemRow(int ModelId, string ModelName, int Quantity, double SalePrice);

public record SaleRow(int Id, string SellerName, string CreatedAt, string Status,
    List<SaleItemRow> Items)
{
    public double Total => Items.Sum(i => i.Quantity * i.SalePrice);
}

public record SaleListRow(int Id, string SellerName, string CreatedAt,
    string Status, double Total);

/// <summary>Оформление и отмена продаж с пересчетом складских остатков.</summary>
public class SaleService
{
    private readonly SqliteConnection _conn;

    public SaleService(SqliteConnection conn) => _conn = conn;

    public int GetStock(int modelId)
    {
        var value = Db.Scalar(_conn,
            "SELECT quantity FROM stock WHERE model_id = ?", null, modelId);
        return value is null ? 0 : Convert.ToInt32(value);
    }

    /// <summary>
    /// Оформляет продажу: списывает остаток и сохраняет продажу в одной транзакции.
    /// Возвращает id продажи.
    /// </summary>
    public int CreateSale(int sellerId, int modelId, int quantity)
    {
        if (quantity <= 0)
            throw new DomainException(
                "Количество должно быть целым числом больше нуля");
        var model = Db.QueryOne(_conn,
            "SELECT name, is_active, price FROM phone_models WHERE id = ?",
            r => new ModelInfo(r.GetString(0), (ModelStatus)r.GetInt32(1),
                               r.GetDouble(2)),
            modelId)
            ?? throw new NotFoundException($"Модель с id={modelId} не найдена");
        if (model.Status is not (ModelStatus.Active or ModelStatus.Discontinued))
            throw new DomainException(
                $"Модель «{model.Name}» недоступна для продажи "
                + $"(статус «{model.Status.Name()}»)");
        var stock = GetStock(modelId);
        if (quantity > stock)
            throw new DomainException(
                $"Недостаточно товара на складе: запрошено {quantity} шт., "
                + $"доступно {stock} шт.");

        using var tx = _conn.BeginTransaction();
        try
        {
            var saleId = (int)Convert.ToInt64(Db.Cmd(_conn,
                "INSERT INTO sales (seller_id, status) VALUES (?, 'completed'); "
                + "SELECT last_insert_rowid();", tx, sellerId).ExecuteScalar());
            Db.Exec(_conn,
                "INSERT INTO sale_items (sale_id, model_id, quantity, sale_price) "
                + "VALUES (?, ?, ?, ?)",
                tx, saleId, modelId, quantity, model.Price);
            Db.Exec(_conn,
                "UPDATE stock SET quantity = quantity - ? WHERE model_id = ?",
                tx, quantity, modelId);
            tx.Commit();
            return saleId;
        }
        catch (SqliteException ex)
        {
            tx.Rollback();
            throw new DomainException($"Ошибка при оформлении продажи: {ex.Message}");
        }
    }

    /// <summary>Отменяет продажу: возвращает остаток, статус -> 'cancelled' (одна транзакция).</summary>
    public void CancelSale(int saleId)
    {
        var status = (string?)Db.Scalar(_conn,
            "SELECT status FROM sales WHERE id = ?", null, saleId)
            ?? throw new NotFoundException($"Продажа с id={saleId} не найдена");
        if (status == "cancelled")
            throw new DomainException(
                "Продажа уже отменена, повторная отмена невозможна");
        var items = Db.Query(_conn,
            "SELECT model_id, quantity FROM sale_items WHERE sale_id = ?",
            r => (ModelId: r.GetInt32(0), Quantity: r.GetInt32(1)), saleId);

        using var tx = _conn.BeginTransaction();
        try
        {
            foreach (var item in items)
                Db.Exec(_conn, """
                    INSERT INTO stock (model_id, quantity) VALUES (?, ?)
                    ON CONFLICT(model_id)
                    DO UPDATE SET quantity = quantity + excluded.quantity
                    """, tx, item.ModelId, item.Quantity);
            Db.Exec(_conn, "UPDATE sales SET status = 'cancelled' WHERE id = ?",
                    tx, saleId);
            tx.Commit();
        }
        catch (SqliteException ex)
        {
            tx.Rollback();
            throw new DomainException($"Ошибка при отмене продажи: {ex.Message}");
        }
    }

    public SaleRow GetSale(int saleId)
    {
        var sale = Db.QueryOne(_conn, """
            SELECT s.id, u.name, s.created_at, s.status
            FROM sales s JOIN users u ON u.id = s.seller_id
            WHERE s.id = ?
            """, r => new SaleHeader(r.GetInt32(0), r.GetString(1),
                                     r.GetString(2), r.GetString(3)), saleId)
            ?? throw new NotFoundException($"Продажа с id={saleId} не найдена");
        var items = Db.Query(_conn, """
            SELECT i.model_id, m.name, i.quantity, i.sale_price
            FROM sale_items i JOIN phone_models m ON m.id = i.model_id
            WHERE i.sale_id = ?
            """, r => new SaleItemRow(r.GetInt32(0), r.GetString(1),
                                      r.GetInt32(2), r.GetDouble(3)), saleId);
        return new SaleRow(sale.Id, sale.Seller, sale.CreatedAt, sale.Status, items);
    }

    public List<SaleListRow> ListSales(int? sellerId = null)
    {
        var sql = """
            SELECT s.id, u.name, s.created_at, s.status,
                   COALESCE((SELECT SUM(quantity * sale_price)
                             FROM sale_items WHERE sale_id = s.id), 0)
            FROM sales s JOIN users u ON u.id = s.seller_id
            """;
        var values = new List<object?>();
        if (sellerId is not null)
        {
            sql += " WHERE s.seller_id = ?";
            values.Add(sellerId);
        }
        sql += " ORDER BY s.created_at DESC, s.id DESC";
        return Db.Query(_conn, sql,
            r => new SaleListRow(r.GetInt32(0), r.GetString(1), r.GetString(2),
                                 r.GetString(3), r.GetDouble(4)),
            values.ToArray());
    }
}
