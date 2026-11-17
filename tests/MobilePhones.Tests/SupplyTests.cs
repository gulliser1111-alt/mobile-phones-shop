using MobilePhones.App.Domain;
using MobilePhones.App.Services;

namespace MobilePhones.Tests;

/// <summary>Модульные тесты: оформление поставки (п. 10.5 плана тестов).</summary>
public class SupplyTests
{
    [Fact]
    public void Supply_IncreasesStock()
    {
        using var conn = TestDb.Seeded();
        var sales = new SaleService(conn);
        var supplies = new SupplyService(conn);
        var modelId = TestDb.ModelId(conn, "Galaxy S24");
        var supplyId = supplies.CreateSupply(TestDb.SupplierId(conn),
            TestDb.ManagerId(conn),
            new List<SupplyItemInput> { new(modelId, 5, 60000) });
        Assert.Equal(15, sales.GetStock(modelId));
        Assert.Equal(5 * 60000, supplies.GetSupply(supplyId).Total);
    }

    [Fact]
    public void Supply_WithMultipleItems()
    {
        using var conn = TestDb.Seeded();
        var sales = new SaleService(conn);
        var supplies = new SupplyService(conn);
        var galaxy = TestDb.ModelId(conn, "Galaxy S24");
        var iphone = TestDb.ModelId(conn, "iPhone 15");
        var supplyId = supplies.CreateSupply(TestDb.SupplierId(conn),
            TestDb.ManagerId(conn),
            new List<SupplyItemInput> { new(galaxy, 3, 60000), new(iphone, 2, 70000) });
        Assert.Equal(13, sales.GetStock(galaxy));
        Assert.Equal(7, sales.GetStock(iphone));
        Assert.Equal(2, supplies.GetSupply(supplyId).Items.Count);
    }

    [Fact]
    public void Supply_CreatesStockRowIfMissing()
    {
        using var conn = TestDb.Seeded();
        var catalog = new CatalogService(conn);
        var sales = new SaleService(conn);
        var supplies = new SupplyService(conn);
        var modelId = catalog.AddModel("Xiaomi", "Poco X6", 29990,
            2024, "Android", 6.67, 8, 256, 5100);
        catalog.ApproveModel(modelId);
        Assert.Equal(0, sales.GetStock(modelId)); // записи в stock еще нет
        supplies.CreateSupply(TestDb.SupplierId(conn), TestDb.ManagerId(conn),
            new List<SupplyItemInput> { new(modelId, 7, 20000) });
        Assert.Equal(7, sales.GetStock(modelId));
    }

    [Fact]
    public void Supply_ForCreatedModel_Throws()
    {
        using var conn = TestDb.Seeded();
        var catalog = new CatalogService(conn);
        var supplies = new SupplyService(conn);
        var modelId = catalog.AddModel("Xiaomi", "Poco X6", 29990,
            2024, "Android", 6.67, 8, 256, 5100); // статус «Создана»
        var ex = Assert.Throws<DomainException>(() => supplies.CreateSupply(
            TestDb.SupplierId(conn), TestDb.ManagerId(conn),
            new List<SupplyItemInput> { new(modelId, 1, 100) }));
        Assert.Contains("только актуальные", ex.Message);
    }

    [Fact]
    public void Supply_ForDiscontinuedModel_Throws_AndChangesNothing()
    {
        using var conn = TestDb.Seeded();
        var catalog = new CatalogService(conn);
        var sales = new SaleService(conn);
        var supplies = new SupplyService(conn);
        var modelId = TestDb.ModelId(conn, "Galaxy S24");
        catalog.DiscontinueModel(modelId);
        var ex = Assert.Throws<DomainException>(() => supplies.CreateSupply(
            TestDb.SupplierId(conn), TestDb.ManagerId(conn),
            new List<SupplyItemInput> { new(modelId, 5, 60000) }));
        Assert.Contains("только актуальные", ex.Message);
        Assert.Equal(10, sales.GetStock(modelId)); // остаток не изменился
    }

    [Fact]
    public void Supply_UnknownSupplier_Throws()
    {
        using var conn = TestDb.Seeded();
        var supplies = new SupplyService(conn);
        var modelId = TestDb.ModelId(conn, "Galaxy S24");
        Assert.Throws<NotFoundException>(() => supplies.CreateSupply(999,
            TestDb.ManagerId(conn),
            new List<SupplyItemInput> { new(modelId, 1, 100) }));
    }

    [Fact]
    public void Supply_EmptyItems_Throws()
    {
        using var conn = TestDb.Seeded();
        Assert.Throws<DomainException>(() => new SupplyService(conn).CreateSupply(
            TestDb.SupplierId(conn), TestDb.ManagerId(conn),
            new List<SupplyItemInput>()));
    }

    [Fact]
    public void Supply_InvalidQuantity_Throws()
    {
        using var conn = TestDb.Seeded();
        var modelId = TestDb.ModelId(conn, "Galaxy S24");
        Assert.Throws<DomainException>(() => new SupplyService(conn).CreateSupply(
            TestDb.SupplierId(conn), TestDb.ManagerId(conn),
            new List<SupplyItemInput> { new(modelId, 0, 100) }));
    }
}
