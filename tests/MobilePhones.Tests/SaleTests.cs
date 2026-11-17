using MobilePhones.App.Data;
using MobilePhones.App.Domain;
using MobilePhones.App.Services;

namespace MobilePhones.Tests;

/// <summary>Модульные тесты: оформление и отмена продажи (п. 10.3–10.4 плана тестов).</summary>
public class SaleTests
{
    [Fact]
    public void Sale_DecreasesStock_AndCreatesRecord()
    {
        using var conn = TestDb.Seeded();
        var sales = new SaleService(conn);
        var modelId = TestDb.ModelId(conn, "Galaxy S24");
        var saleId = sales.CreateSale(TestDb.SellerId(conn), modelId, 2);
        Assert.Equal(8, sales.GetStock(modelId));
        var sale = sales.GetSale(saleId);
        Assert.Equal("completed", sale.Status);
        Assert.Equal(2, sale.Items[0].Quantity);
        Assert.Equal(2 * 79990, sale.Total);
    }

    [Fact]
    public void Sale_InsufficientStock_Fails_AndChangesNothing()
    {
        using var conn = TestDb.Seeded();
        var sales = new SaleService(conn);
        var modelId = TestDb.ModelId(conn, "iPhone 15"); // остаток 5
        var ex = Assert.Throws<DomainException>(
            () => sales.CreateSale(TestDb.SellerId(conn), modelId, 6));
        Assert.Contains("доступно 5", ex.Message);
        Assert.Equal(5, sales.GetStock(modelId)); // остаток не изменился
        Assert.Equal(0, Db.Long(conn, "SELECT COUNT(*) FROM sales"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Sale_InvalidQuantity_Throws(int quantity)
    {
        using var conn = TestDb.Seeded();
        var sales = new SaleService(conn);
        var modelId = TestDb.ModelId(conn, "Galaxy S24");
        Assert.Throws<DomainException>(
            () => sales.CreateSale(TestDb.SellerId(conn), modelId, quantity));
        Assert.Equal(10, sales.GetStock(modelId));
    }

    [Fact]
    public void Sale_OfNotApprovedModel_Throws()
    {
        using var conn = TestDb.Seeded();
        var catalog = new CatalogService(conn);
        var sales = new SaleService(conn);
        var modelId = catalog.AddModel("Xiaomi", "Poco X6", 29990,
            2024, "Android", 6.67, 8, 256, 5100); // статус «Создана»
        var ex = Assert.Throws<DomainException>(
            () => sales.CreateSale(TestDb.SellerId(conn), modelId, 1));
        Assert.Contains("недоступна для продажи", ex.Message);
    }

    [Fact]
    public void CancelSale_RestoresStock_AndSetsStatus()
    {
        using var conn = TestDb.Seeded();
        var sales = new SaleService(conn);
        var modelId = TestDb.ModelId(conn, "Redmi Note 13");
        var saleId = sales.CreateSale(TestDb.SellerId(conn), modelId, 3);
        Assert.Equal(12, sales.GetStock(modelId));
        sales.CancelSale(saleId);
        Assert.Equal(15, sales.GetStock(modelId));
        Assert.Equal("cancelled", sales.GetSale(saleId).Status);
    }

    [Fact]
    public void CancelSale_Twice_Throws()
    {
        using var conn = TestDb.Seeded();
        var sales = new SaleService(conn);
        var modelId = TestDb.ModelId(conn, "Galaxy S24");
        var saleId = sales.CreateSale(TestDb.SellerId(conn), modelId, 1);
        sales.CancelSale(saleId);
        var ex = Assert.Throws<DomainException>(() => sales.CancelSale(saleId));
        Assert.Contains("уже отменена", ex.Message);
        Assert.Equal(10, sales.GetStock(modelId));
    }

    [Fact]
    public void CancelSale_Unknown_Throws()
    {
        using var conn = TestDb.Seeded();
        Assert.Throws<NotFoundException>(
            () => new SaleService(conn).CancelSale(999));
    }

    /// <summary>Правило: продавать можно «Актуальна» и «Снята с производства» при остатке > 0.</summary>
    [Fact]
    public void Sale_DiscontinuedModel_CanBeSoldFromStock()
    {
        using var conn = TestDb.Seeded();
        var catalog = new CatalogService(conn);
        var sales = new SaleService(conn);
        var modelId = TestDb.ModelId(conn, "Galaxy S24");
        catalog.DiscontinueModel(modelId);
        var saleId = sales.CreateSale(TestDb.SellerId(conn), modelId, 1);
        Assert.Equal("completed", sales.GetSale(saleId).Status);
        Assert.Equal(9, sales.GetStock(modelId));
    }
}
