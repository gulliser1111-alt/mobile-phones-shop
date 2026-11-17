using MobilePhones.App.Data;
using MobilePhones.App.Domain;
using MobilePhones.App.Services;

namespace MobilePhones.Tests;

/// <summary>
/// Модульные тесты: жизненный цикл модели (п. 10.6 плана тестов).
/// Соответствует диаграмме состояний «Модель телефона»:
/// Создана -> Актуальна -> Снята с производства -> [конечное].
/// </summary>
public class LifecycleTests
{
    private static int NewModel(CatalogService catalog)
        => catalog.AddModel("Samsung", "Galaxy A55", 39990,
                            2024, "Android", 6.6, 8, 128, 5000);

    [Fact]
    public void FullLifecycle()
    {
        using var conn = TestDb.Seeded();
        var catalog = new CatalogService(conn);
        var supplies = new SupplyService(conn);
        var sales = new SaleService(conn);

        var modelId = NewModel(catalog);
        Assert.Equal(ModelStatus.Created, catalog.GetModel(modelId).Status);

        catalog.ApproveModel(modelId);
        Assert.Equal(ModelStatus.Active, catalog.GetModel(modelId).Status);

        supplies.CreateSupply(TestDb.SupplierId(conn), TestDb.ManagerId(conn),
            new List<SupplyItemInput> { new(modelId, 4, 30000) });
        Assert.Equal(4, catalog.GetModel(modelId).Stock); // самопереход «Актуальна»

        // распродаем остаток, затем снимаем с производства и выводим из ассортимента
        sales.CreateSale(TestDb.SellerId(conn), modelId, 4);
        Assert.Equal(0, catalog.GetModel(modelId).Stock);

        catalog.DiscontinueModel(modelId);
        Assert.Equal(ModelStatus.Discontinued, catalog.GetModel(modelId).Status);

        catalog.RemoveModel(modelId); // [остаток = 0] -> [конечное]
        Assert.Equal(ModelStatus.Removed, catalog.GetModel(modelId).Status);
        // выведенная модель исчезает из модельного ряда, но история сохраняется
        Assert.DoesNotContain(catalog.ListModels(), m => m.Id == modelId);
        Assert.Equal(1, Db.Long(conn,
            "SELECT COUNT(*) FROM sale_items WHERE model_id = ?", null, modelId));
    }

    [Fact]
    public void CreatedModel_CanBeDeleted()
    {
        using var conn = TestDb.Seeded();
        var catalog = new CatalogService(conn);
        var modelId = NewModel(catalog);
        catalog.RemoveModel(modelId); // Создана -> [конечное]
        Assert.Equal(0, Db.Long(conn,
            "SELECT COUNT(*) FROM phone_models WHERE id = ?", null, modelId));
    }

    [Fact]
    public void Approve_RequiresAllCharacteristics()
    {
        using var conn = TestDb.Seeded();
        var catalog = new CatalogService(conn);
        var modelId = catalog.AddModel("Samsung", "Galaxy A55", 39990);
        var ex = Assert.Throws<DomainException>(
            () => catalog.ApproveModel(modelId));
        Assert.Contains("не заполнены характеристики", ex.Message);
        Assert.Equal(ModelStatus.Created, catalog.GetModel(modelId).Status);
    }

    [Fact]
    public void Approve_OnlyFromCreated()
    {
        using var conn = TestDb.Seeded();
        var catalog = new CatalogService(conn);
        var modelId = TestDb.ModelId(conn, "Galaxy S24"); // уже «Актуальна»
        var ex = Assert.Throws<DomainException>(
            () => catalog.ApproveModel(modelId));
        Assert.Contains("Создана", ex.Message);
    }

    [Fact]
    public void Discontinue_OnlyFromActive()
    {
        using var conn = TestDb.Seeded();
        var catalog = new CatalogService(conn);
        var modelId = NewModel(catalog); // статус «Создана»
        var ex = Assert.Throws<DomainException>(
            () => catalog.DiscontinueModel(modelId));
        Assert.Contains("Актуальна", ex.Message);
    }

    [Fact]
    public void Remove_WithStock_Throws()
    {
        using var conn = TestDb.Seeded();
        var catalog = new CatalogService(conn);
        var modelId = TestDb.ModelId(conn, "Galaxy S24"); // остаток 10
        catalog.DiscontinueModel(modelId);
        var ex = Assert.Throws<DomainException>(
            () => catalog.RemoveModel(modelId));
        Assert.Contains("остаток на складе 10", ex.Message);
        Assert.Equal(ModelStatus.Discontinued, catalog.GetModel(modelId).Status);
    }

    [Fact]
    public void Remove_ActiveModel_Throws()
    {
        using var conn = TestDb.Seeded();
        var catalog = new CatalogService(conn);
        var modelId = TestDb.ModelId(conn, "Galaxy S24");
        var ex = Assert.Throws<DomainException>(
            () => catalog.RemoveModel(modelId));
        Assert.Contains("Снята с производства", ex.Message);
    }

    /// <summary>Вывод из ассортимента не удаляет историю продаж и поставок.</summary>
    [Fact]
    public void RemovedModel_KeepsSalesHistory()
    {
        using var conn = TestDb.Seeded();
        var catalog = new CatalogService(conn);
        var sales = new SaleService(conn);
        var modelId = TestDb.ModelId(conn, "iPhone 15");
        sales.CreateSale(TestDb.SellerId(conn), modelId, 5); // распродали весь остаток
        catalog.DiscontinueModel(modelId);
        catalog.RemoveModel(modelId);
        Assert.Equal(ModelStatus.Removed, catalog.GetModel(modelId).Status);
        Assert.Equal(1, Db.Long(conn,
            "SELECT COUNT(*) FROM sale_items WHERE model_id = ?", null, modelId));
        Assert.DoesNotContain(catalog.ListModels(), m => m.Id == modelId);
        Assert.Empty(catalog.SearchModels(name: "iPhone"));
    }
}
