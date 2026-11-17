using MobilePhones.App.Data;
using MobilePhones.App.Domain;
using MobilePhones.App.Services;

namespace MobilePhones.App;

/// <summary>
/// Приемочный сценарий (п. 10 данных к этапу 3) — демонстрация работоспособности.
/// Выполняется на чистой БД в памяти с тестовыми данными из п. 9.
/// </summary>
public static class Demo
{
    private static void Step(string title)
    {
        Console.WriteLine("\n" + new string('=', 66));
        Console.WriteLine($"  {title}");
        Console.WriteLine(new string('=', 66));
    }

    public static void Run()
    {
        using var conn = Database.ConnectInMemory();
        Database.Seed(conn);
        var auth = new AuthService(conn);
        var catalog = new CatalogService(conn);
        var sales = new SaleService(conn);
        var supplies = new SupplyService(conn);
        var reports = new ReportService(conn);

        Step("Шаг 1. Вход как manager1 -> добавление и утверждение новой модели");
        var manager = auth.Login("manager1", "manager123");
        Console.WriteLine($"Авторизован: {manager.Name} (роль: {manager.Role})");
        var newId = catalog.AddModel("Samsung", "Galaxy A55", 39990,
            2024, "Android", 6.6, 8, 128, 5000);
        Console.WriteLine($"Добавлена модель Galaxy A55 (id={newId}), "
                          + $"статус: {catalog.GetModel(newId).StatusName}");
        catalog.ApproveModel(newId);
        Console.WriteLine(
            $"Модель утверждена, статус: {catalog.GetModel(newId).StatusName}");

        Step("Шаг 2. Оформление поставки от поставщика (2 позиции)");
        var supplierId = (int)Db.Long(conn,
            "SELECT id FROM suppliers WHERE name LIKE 'ООО «ТехноСнаб»%'");
        var galaxy = (int)Db.Long(conn,
            "SELECT id FROM phone_models WHERE name = 'Galaxy S24'");
        Console.WriteLine($"Остатки до поставки: Galaxy S24 = {sales.GetStock(galaxy)}, "
                          + $"Galaxy A55 = {sales.GetStock(newId)}");
        var supplyId = supplies.CreateSupply(supplierId, manager.Id,
            new List<SupplyItemInput>
            {
                new(galaxy, 5, 60000),
                new(newId, 20, 30000),
            });
        Console.WriteLine($"Поставка №{supplyId} оформлена.");
        Console.WriteLine($"Остатки после поставки: Galaxy S24 = {sales.GetStock(galaxy)}, "
                          + $"Galaxy A55 = {sales.GetStock(newId)}");

        Step("Шаг 3. Вход как seller1 -> поиск по фильтру -> продажа 2 шт.");
        var seller = auth.Login("seller1", "seller123");
        Console.WriteLine($"Авторизован: {seller.Name} (роль: {seller.Role})");
        var found = catalog.SearchModels("a55", "Samsung", 30000, 50000);
        foreach (var m in found)
            Console.WriteLine($"Найдена: {m.Manufacturer} {m.Name}, "
                              + $"{m.Price:F0} руб., остаток {m.Stock} шт.");
        var saleId = sales.CreateSale(seller.Id, newId, 2);
        Console.WriteLine($"Продажа №{saleId} оформлена (2 шт.). "
                          + $"Остаток Galaxy A55: {sales.GetStock(newId)} шт.");

        Step("Шаг 4. Попытка продать больше остатка -> ошибка");
        try
        {
            sales.CreateSale(seller.Id, newId, 100);
        }
        catch (DomainException ex)
        {
            Console.WriteLine($"Ошибка (ожидаемая): {ex.Message}");
        }
        Console.WriteLine($"Остаток не изменился: {sales.GetStock(newId)} шт.");

        Step("Шаг 5. Отмена продажи -> остаток восстановлен");
        sales.CancelSale(saleId);
        var sale = sales.GetSale(saleId);
        Console.WriteLine($"Продажа №{saleId}: статус = {sale.Status}, "
                          + $"остаток Galaxy A55: {sales.GetStock(newId)} шт.");

        Step("Шаг 6. Снятие модели с производства -> запрет новой поставки");
        catalog.DiscontinueModel(newId);
        Console.WriteLine($"Galaxy A55: статус = {catalog.GetModel(newId).StatusName}");
        try
        {
            supplies.CreateSupply(supplierId, manager.Id,
                new List<SupplyItemInput> { new(newId, 10, 30000) });
        }
        catch (DomainException ex)
        {
            Console.WriteLine($"Ошибка (ожидаемая): {ex.Message}");
        }

        Step("Шаг 7. Вход как manager1 -> отчет по продажам за период -> экспорт");
        var saleId2 = sales.CreateSale(seller.Id, galaxy, 1);
        Console.WriteLine($"Оформлена продажа №{saleId2}: Galaxy S24, 1 шт.");
        var saleDay = (string)Db.Scalar(conn,
            "SELECT date(created_at) FROM sales WHERE id = ?", null, saleId2)!;
        var report = reports.SalesReport(saleDay, saleDay);
        Console.WriteLine(ReportService.FormatReport(report));
        var path = reports.ExportCsv(report, "report_demo.csv");
        Console.WriteLine($"Отчет экспортирован в файл: {path}");

        Step("Шаг 8. Отчет за период без продаж");
        var empty = reports.SalesReport("2020-01-01", "2020-12-31");
        Console.WriteLine(ReportService.FormatReport(empty));

        Console.WriteLine("\nПриемочный сценарий выполнен успешно.");
    }
}
