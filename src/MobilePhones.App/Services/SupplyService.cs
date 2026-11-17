using Microsoft.Data.Sqlite;
using MobilePhones.App.Data;
using MobilePhones.App.Domain;

namespace MobilePhones.App.Services;

public record SupplyItemInput(int ModelId, int Quantity, double PurchasePrice);

public record SupplyItemRow(int ModelId, string ModelName, int Quantity,
    double PurchasePrice);

public record SupplyRow(int Id, string SupplierName, string ManagerName,
    string CreatedAt, List<SupplyItemRow> Items)
{
    public double Total => Items.Sum(i => i.Quantity * i.PurchasePrice);
}

public record SupplyListRow(int Id, string SupplierName, string CreatedAt,
    double Total);

/// <summary>Оформление поставок от поставщиков с увеличением складских остатков.</summary>
public class SupplyService
{
    private readonly SqliteConnection _conn;

    public SupplyService(SqliteConnection conn) => _conn = conn;

    /// <summary>
    /// Оформляет поставку: сохраняет позиции и увеличивает остатки в одной транзакции.
    /// Поставлять можно только модели в статусе «Актуальна». Возвращает id поставки.
    /// </summary>
    public int CreateSupply(int supplierId, int managerId,
                            List<SupplyItemInput> items)
    {
        if (items.Count == 0)
            throw new DomainException(
                "Поставка должна содержать хотя бы одну позицию");
        var supplierExists = Db.Scalar(_conn,
            "SELECT id FROM suppliers WHERE id = ?", null, supplierId) is not null;
        if (!supplierExists)
            throw new NotFoundException($"Поставщик с id={supplierId} не найден");
        foreach (var item in items)
        {
            if (item.Quantity <= 0)
                throw new DomainException(
                    "Количество в позиции поставки должно быть целым числом больше нуля");
            if (item.PurchasePrice < 0)
                throw new DomainException(
                    "Цена закупки должна быть неотрицательным числом");
            var model = Db.QueryOne(_conn,
                "SELECT name, is_active, price FROM phone_models WHERE id = ?",
                r => new ModelInfo(r.GetString(0), (ModelStatus)r.GetInt32(1),
                                   r.GetDouble(2)),
                item.ModelId)
                ?? throw new NotFoundException(
                    $"Модель с id={item.ModelId} не найдена");
            if (model.Status != ModelStatus.Active)
                throw new DomainException(
                    $"Нельзя оформить поставку на модель «{model.Name}» "
                    + $"в статусе «{model.Status.Name()}» "
                    + "(поставлять можно только актуальные модели)");
        }

        using var tx = _conn.BeginTransaction();
        try
        {
            var supplyId = (int)Convert.ToInt64(Db.Cmd(_conn,
                "INSERT INTO supplies (supplier_id, manager_id) VALUES (?, ?); "
                + "SELECT last_insert_rowid();", tx, supplierId, managerId)
                .ExecuteScalar());
            foreach (var item in items)
            {
                Db.Exec(_conn, """
                    INSERT INTO supply_items
                    (supply_id, model_id, quantity, purchase_price)
                    VALUES (?, ?, ?, ?)
                    """, tx, supplyId, item.ModelId, item.Quantity,
                    item.PurchasePrice);
                Db.Exec(_conn, """
                    INSERT INTO stock (model_id, quantity) VALUES (?, ?)
                    ON CONFLICT(model_id)
                    DO UPDATE SET quantity = quantity + excluded.quantity
                    """, tx, item.ModelId, item.Quantity);
            }
            tx.Commit();
            return supplyId;
        }
        catch (SqliteException ex)
        {
            tx.Rollback();
            throw new DomainException($"Ошибка при оформлении поставки: {ex.Message}");
        }
    }

    public SupplyRow GetSupply(int supplyId)
    {
        var supply = Db.QueryOne(_conn, """
            SELECT s.id, p.name, u.name, s.created_at
            FROM supplies s
            JOIN suppliers p ON p.id = s.supplier_id
            JOIN users u ON u.id = s.manager_id
            WHERE s.id = ?
            """, r => new SupplyHeader(r.GetInt32(0), r.GetString(1),
                                       r.GetString(2), r.GetString(3)),
            supplyId)
            ?? throw new NotFoundException($"Поставка с id={supplyId} не найдена");
        var items = Db.Query(_conn, """
            SELECT i.model_id, m.name, i.quantity, i.purchase_price
            FROM supply_items i JOIN phone_models m ON m.id = i.model_id
            WHERE i.supply_id = ?
            """, r => new SupplyItemRow(r.GetInt32(0), r.GetString(1),
                                        r.GetInt32(2), r.GetDouble(3)), supplyId);
        return new SupplyRow(supply.Id, supply.Supplier, supply.Manager,
                             supply.CreatedAt, items);
    }

    public List<SupplyListRow> ListSupplies()
        => Db.Query(_conn, """
            SELECT s.id, p.name, s.created_at,
                   COALESCE((SELECT SUM(quantity * purchase_price)
                             FROM supply_items WHERE supply_id = s.id), 0)
            FROM supplies s JOIN suppliers p ON p.id = s.supplier_id
            ORDER BY s.created_at DESC, s.id DESC
            """, r => new SupplyListRow(r.GetInt32(0), r.GetString(1),
                                        r.GetString(2), r.GetDouble(3)));
}
