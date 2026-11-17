using Microsoft.Data.Sqlite;
using MobilePhones.App.Domain;
using MobilePhones.App.Services;

namespace MobilePhones.App.Cli;

/// <summary>Консольный интерфейс ИС «Мобильные телефоны».</summary>
public class ConsoleApp
{
    private readonly AuthService _auth;
    private readonly CatalogService _catalog;
    private readonly SaleService _sales;
    private readonly SupplyService _supplies;
    private readonly ReportService _reports;
    private AuthUser? _user;

    public ConsoleApp(SqliteConnection conn)
    {
        _auth = new AuthService(conn);
        _catalog = new CatalogService(conn);
        _sales = new SaleService(conn);
        _supplies = new SupplyService(conn);
        _reports = new ReportService(conn);
    }

    public void Run()
    {
        Console.WriteLine(new string('=', 50));
        Console.WriteLine("  ИС «Мобильные телефоны» — учет модельного ряда");
        Console.WriteLine(new string('=', 50));
        while (true)
        {
            try
            {
                if (_user is null) LoginMenu();
                else if (_user.Role == "seller") SellerMenu();
                else ManagerMenu();
            }
            catch (DomainException ex)
            {
                Console.WriteLine($"Ошибка: {ex.Message}");
            }
            catch (Exception ex) when (ex is IOException or FormatException)
            {
                Console.WriteLine($"Ошибка: {ex.Message}");
            }
        }
    }

    // ---------------- Ввод ----------------

    private static string Input(string prompt)
    {
        Console.Write(prompt);
        return (Console.ReadLine() ?? "").Trim();
    }

    private static int? InputInt(string prompt)
    {
        var value = Input(prompt);
        if (value == "") return null;
        if (int.TryParse(value, out var result)) return result;
        throw new DomainException($"«{value}» — не целое число");
    }

    private static double? InputDouble(string prompt)
    {
        var value = Input(prompt);
        if (value == "") return null;
        if (double.TryParse(value.Replace(',', '.'),
                System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture,
                out var result)) return result;
        throw new DomainException($"«{value}» — не число");
    }

    private static void PrintModels(List<ModelRow> models)
    {
        if (models.Count == 0)
        {
            Console.WriteLine(
                "Модели не найдены. Измените условия поиска или сбросьте фильтр.");
            return;
        }
        Console.WriteLine($"{"ID",-4}{"Модель",-24}{"Производитель",-14}"
                          + $"{"Цена",10}{"Остаток",9}  Статус");
        Console.WriteLine(new string('-', 78));
        foreach (var m in models)
            Console.WriteLine($"{m.Id,-4}{m.Name,-24}{m.Manufacturer,-14}"
                              + $"{m.Price,10:F0}{m.Stock,9}  {m.StatusName}");
    }

    private static void PrintModelCard(ModelRow m)
    {
        Console.WriteLine($"\n--- {m.Manufacturer} {m.Name} (id={m.Id}) ---");
        Console.WriteLine($"  Год выпуска:      {m.ReleaseYear}");
        Console.WriteLine($"  ОС:               {m.Os}");
        Console.WriteLine($"  Диагональ экрана: {m.ScreenDiagonal}\"");
        Console.WriteLine($"  ОЗУ / память:     {m.RamGb} / {m.StorageGb} ГБ");
        Console.WriteLine($"  АКБ:              {m.BatteryMah} мАч");
        Console.WriteLine($"  Цена:             {m.Price:F0} руб.");
        Console.WriteLine($"  Остаток:          {m.Stock} шт.");
        Console.WriteLine($"  Статус:           {m.StatusName}");
    }

    // ---------------- Авторизация ----------------

    private void LoginMenu()
    {
        Console.WriteLine("\n1. Войти\n0. Выход");
        switch (Input("> "))
        {
            case "1":
                var login = Input("Логин: ");
                var password = Input("Пароль: ");
                _user = _auth.Login(login, password);
                var role = _user.Role == "seller" ? "Продавец" : "Менеджер";
                Console.WriteLine($"Добро пожаловать, {_user.Name} ({role})!");
                break;
            case "0":
                Environment.Exit(0);
                break;
        }
    }

    private void Logout()
    {
        Console.WriteLine($"Пользователь {_user!.Name} вышел из системы.");
        _user = null;
    }

    // ---------------- Общие функции ----------------

    private void ShowModels() => PrintModels(_catalog.ListModels());

    private void SearchModels()
    {
        Console.WriteLine("Поиск модели (пустое поле — фильтр не применяется):");
        var name = Input("Название: ");
        var manufacturer = Input("Производитель: ");
        var minPrice = InputDouble("Цена от: ");
        var maxPrice = InputDouble("Цена до: ");
        var os = Input("ОС: ");
        var models = _catalog.SearchModels(
            name == "" ? null : name, manufacturer == "" ? null : manufacturer,
            minPrice, maxPrice, os == "" ? null : os);
        PrintModels(models);
        if (models.Count > 0)
        {
            var modelId = InputInt("ID модели для карточки (Enter — пропустить): ");
            if (modelId is not null)
                PrintModelCard(_catalog.GetModel(modelId.Value));
        }
    }

    // ---------------- Меню продавца ----------------

    private void SellerMenu()
    {
        Console.WriteLine("\n--- Меню продавца ---");
        Console.WriteLine("1. Модельный ряд\n2. Поиск модели\n3. Оформить продажу\n"
                          + "4. Мои продажи\n5. Отменить продажу\n0. Выйти");
        switch (Input("> "))
        {
            case "1": ShowModels(); break;
            case "2": SearchModels(); break;
            case "3": MakeSale(); break;
            case "4": ListSales(onlyMine: true); break;
            case "5": CancelSale(); break;
            case "0": Logout(); break;
        }
    }

    private void MakeSale()
    {
        PrintModels(_catalog.ListModels()
            .Where(m => m.Stock > 0 && m.Status is ModelStatus.Active
                or ModelStatus.Discontinued)
            .ToList());
        var modelId = InputInt("ID модели: ");
        if (modelId is null) return;
        var quantity = InputInt("Количество, шт.: ") ?? 0;
        var saleId = _sales.CreateSale(_user!.Id, modelId.Value, quantity);
        var sale = _sales.GetSale(saleId);
        Console.WriteLine($"Продажа №{saleId} оформлена. Сумма: {sale.Total:F2} руб. "
                          + $"Остаток: {_sales.GetStock(modelId.Value)} шт.");
    }

    private void ListSales(bool onlyMine = false)
    {
        var sales = _sales.ListSales(onlyMine ? _user!.Id : null);
        if (sales.Count == 0)
        {
            Console.WriteLine("Продаж нет.");
            return;
        }
        foreach (var s in sales)
        {
            var status = s.Status == "completed" ? "оформлена" : "ОТМЕНЕНА";
            Console.WriteLine($"№{s.Id,-4} {s.CreatedAt}  {s.SellerName,-18}"
                              + $"{s.Total,12:F2} руб.  [{status}]");
        }
    }

    private void CancelSale()
    {
        ListSales(onlyMine: true);
        var saleId = InputInt("Номер продажи для отмены: ");
        if (saleId is null) return;
        var confirm = Input("Подтвердите отмену (д/н): ").ToLower();
        if (confirm is not ("д" or "y" or "да")) return;
        var sale = _sales.GetSale(saleId.Value);
        _sales.CancelSale(saleId.Value);
        var returned = string.Join(", ",
            sale.Items.Select(i => $"{i.ModelName} +{i.Quantity} шт."));
        Console.WriteLine(
            $"Продажа №{saleId} отменена. Возвращено на склад: {returned}.");
    }

    // ---------------- Меню менеджера ----------------

    private void ManagerMenu()
    {
        Console.WriteLine("\n--- Меню менеджера ---");
        Console.WriteLine("1. Модельный ряд\n2. Поиск модели\n"
                          + "3. Справочник моделей\n4. Справочник производителей\n"
                          + "5. Справочник поставщиков\n6. Оформить поставку\n"
                          + "7. Журнал поставок\n8. Журнал продаж\n"
                          + "9. Отчет по продажам за период\n0. Выйти");
        switch (Input("> "))
        {
            case "1": ShowModels(); break;
            case "2": SearchModels(); break;
            case "3": ModelsDictMenu(); break;
            case "4": ManufacturersMenu(); break;
            case "5": SuppliersMenu(); break;
            case "6": MakeSupply(); break;
            case "7": ListSupplies(); break;
            case "8": ListSales(); break;
            case "9": MakeReport(); break;
            case "0": Logout(); break;
        }
    }

    private void ModelsDictMenu()
    {
        Console.WriteLine("\n--- Справочник моделей ---");
        Console.WriteLine("1. Список\n2. Добавить\n3. Редактировать\n"
                          + "4. Утвердить\n5. Снять с производства\n"
                          + "6. Вывести из ассортимента\n0. Назад");
        switch (Input("> "))
        {
            case "1": ShowModels(); break;
            case "2": AddModel(); break;
            case "3": EditModel(); break;
            case "4":
            {
                var id = InputInt("ID модели для утверждения: ");
                if (id is null) break;
                _catalog.ApproveModel(id.Value);
                Console.WriteLine("Модель утверждена и включена в модельный ряд.");
                break;
            }
            case "5":
            {
                var id = InputInt("ID модели для снятия с производства: ");
                if (id is null) break;
                _catalog.DiscontinueModel(id.Value);
                Console.WriteLine("Модель снята с производства. "
                                  + "Новые поставки недоступны, остатки распродаются.");
                break;
            }
            case "6":
            {
                var id = InputInt("ID модели для вывода из ассортимента: ");
                if (id is null) break;
                _catalog.RemoveModel(id.Value);
                Console.WriteLine("Модель выведена из ассортимента.");
                break;
            }
        }
    }

    private void AddModel()
    {
        foreach (var m in _catalog.ListManufacturers())
            Console.WriteLine($"  {m.Id}. {m.Name} ({m.Country})");
        var manufacturer = Input("Производитель (название): ");
        var name = Input("Название модели: ");
        var price = InputDouble("Цена, руб.: ") ?? -1;
        var id = _catalog.AddModel(manufacturer, name, price,
            InputInt("Год выпуска: "), Input("ОС: ") is { } o && o != "" ? o : null,
            InputDouble("Диагональ экрана, \": "), InputInt("ОЗУ, ГБ: "),
            InputInt("Память, ГБ: "), InputInt("АКБ, мАч: "));
        Console.WriteLine($"Модель добавлена с id={id} в статусе «Создана».");
    }

    private void EditModel()
    {
        var id = InputInt("ID модели: ");
        if (id is null) return;
        PrintModelCard(_catalog.GetModel(id.Value));
        Console.WriteLine("Новые значения (Enter — оставить без изменений):");
        var name = Input("Название: ");
        var os = Input("ОС: ");
        _catalog.EditModel(id.Value,
            name == "" ? null : name, InputInt("Год выпуска: "),
            os == "" ? null : os, InputDouble("Диагональ экрана: "),
            InputInt("ОЗУ, ГБ: "), InputInt("Память, ГБ: "),
            InputInt("АКБ, мАч: "), InputDouble("Цена, руб.: "));
        Console.WriteLine("Модель обновлена.");
    }

    private void ManufacturersMenu()
    {
        Console.WriteLine("\n--- Справочник производителей ---");
        Console.WriteLine("1. Список\n2. Добавить\n3. Редактировать\n4. Удалить\n0. Назад");
        switch (Input("> "))
        {
            case "1":
                foreach (var m in _catalog.ListManufacturers())
                    Console.WriteLine($"  {m.Id}. {m.Name} ({m.Country}), {m.Website}");
                break;
            case "2":
            {
                var country = Input("Страна: ");
                var website = Input("Сайт: ");
                var id = _catalog.AddManufacturer(Input("Название: "),
                    country == "" ? null : country, website == "" ? null : website);
                Console.WriteLine($"Производитель добавлен с id={id}.");
                break;
            }
            case "3":
            {
                var id = InputInt("ID производителя: ");
                if (id is null) break;
                var name = Input("Название: ");
                var country = Input("Страна: ");
                var website = Input("Сайт: ");
                _catalog.EditManufacturer(id.Value, name == "" ? null : name,
                    country == "" ? null : country, website == "" ? null : website);
                Console.WriteLine("Производитель обновлен.");
                break;
            }
            case "4":
            {
                var id = InputInt("ID производителя: ");
                if (id is null) break;
                _catalog.DeleteManufacturer(id.Value);
                Console.WriteLine("Производитель удален.");
                break;
            }
        }
    }

    private void SuppliersMenu()
    {
        Console.WriteLine("\n--- Справочник поставщиков ---");
        Console.WriteLine("1. Список\n2. Добавить\n3. Редактировать\n0. Назад");
        switch (Input("> "))
        {
            case "1":
                foreach (var s in _catalog.ListSuppliers())
                    Console.WriteLine($"  {s.Id}. {s.Name}, {s.Phone}, {s.Email}");
                break;
            case "2":
            {
                var phone = Input("Телефон: ");
                var email = Input("Email: ");
                var id = _catalog.AddSupplier(Input("Название: "),
                    phone == "" ? null : phone, email == "" ? null : email);
                Console.WriteLine($"Поставщик добавлен с id={id}.");
                break;
            }
            case "3":
            {
                var id = InputInt("ID поставщика: ");
                if (id is null) break;
                var name = Input("Название: ");
                var phone = Input("Телефон: ");
                var email = Input("Email: ");
                _catalog.EditSupplier(id.Value, name == "" ? null : name,
                    phone == "" ? null : phone, email == "" ? null : email);
                Console.WriteLine("Поставщик обновлен.");
                break;
            }
        }
    }

    private void MakeSupply()
    {
        foreach (var s in _catalog.ListSuppliers())
            Console.WriteLine($"  {s.Id}. {s.Name}");
        var supplierId = InputInt("ID поставщика: ");
        if (supplierId is null) return;
        PrintModels(_catalog.ListModels()
            .Where(m => m.Status == ModelStatus.Active).ToList());
        var items = new List<SupplyItemInput>();
        while (true)
        {
            var modelId = InputInt("ID модели (Enter — завершить позиции): ");
            if (modelId is null) break;
            var quantity = InputInt("Количество, шт.: ") ?? 0;
            var price = InputDouble("Цена закупки, руб.: ") ?? -1;
            items.Add(new SupplyItemInput(modelId.Value, quantity, price));
        }
        var supplyId = _supplies.CreateSupply(supplierId.Value, _user!.Id, items);
        var supply = _supplies.GetSupply(supplyId);
        Console.WriteLine($"Поставка №{supplyId} оформлена. "
                          + $"Сумма: {supply.Total:F2} руб. Остатки увеличены:");
        foreach (var i in supply.Items)
            Console.WriteLine($"  {i.ModelName}: +{i.Quantity} шт. "
                              + $"(теперь {_sales.GetStock(i.ModelId)} шт.)");
    }

    private void ListSupplies()
    {
        foreach (var s in _supplies.ListSupplies())
            Console.WriteLine($"№{s.Id,-4} {s.CreatedAt}  {s.SupplierName,-20}"
                              + $"{s.Total,12:F2} руб.");
    }

    private void MakeReport()
    {
        var dateFrom = Input("Период с (ГГГГ-ММ-ДД): ");
        var dateTo = Input("Период по (ГГГГ-ММ-ДД): ");
        var report = _reports.SalesReport(dateFrom, dateTo);
        Console.WriteLine(ReportService.FormatReport(report));
        if (report.Rows.Count > 0)
        {
            var answer = Input("Экспортировать в CSV? (д/н): ").ToLower();
            if (answer is "д" or "y" or "да")
            {
                var path = Input("Имя файла (например, report.csv): ");
                Console.WriteLine(
                    $"Отчет сохранен: {_reports.ExportCsv(report, path)}");
            }
        }
    }
}
