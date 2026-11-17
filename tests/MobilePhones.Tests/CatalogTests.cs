using MobilePhones.App.Domain;
using MobilePhones.App.Services;

namespace MobilePhones.Tests;

/// <summary>Модульные тесты: просмотр и поиск моделей (п. 10.2 плана тестов).</summary>
public class CatalogTests
{
    [Fact]
    public void Search_ByName()
    {
        using var conn = TestDb.Seeded();
        var result = new CatalogService(conn).SearchModels(name: "galaxy");
        var model = Assert.Single(result);
        Assert.Equal("Galaxy S24", model.Name);
        Assert.Equal("Samsung", model.Manufacturer);
        Assert.Equal(10, model.Stock);
    }

    [Fact]
    public void Search_ByManufacturer()
    {
        using var conn = TestDb.Seeded();
        var result = new CatalogService(conn).SearchModels(manufacturer: "Apple");
        Assert.Equal("iPhone 15", Assert.Single(result).Name);
    }

    [Fact]
    public void Search_ByPriceRange()
    {
        using var conn = TestDb.Seeded();
        var result = new CatalogService(conn)
            .SearchModels(minPrice: 20000, maxPrice: 80000);
        var names = result.Select(m => m.Name).ToList();
        Assert.Contains("Redmi Note 13", names);
        Assert.Contains("Galaxy S24", names);
        Assert.DoesNotContain("iPhone 15", names); // 89990 > 80000
    }

    [Fact]
    public void Search_ByCharacteristics()
    {
        using var conn = TestDb.Seeded();
        var result = new CatalogService(conn)
            .SearchModels(os: "android", minRamGb: 8);
        Assert.Equal(new[] { "Redmi Note 13", "Galaxy S24" },
                     result.Select(m => m.Name).ToArray());
    }

    [Fact]
    public void Search_EmptyResult()
    {
        using var conn = TestDb.Seeded();
        Assert.Empty(new CatalogService(conn).SearchModels(name: "Nokia 3310"));
    }

    [Fact]
    public void ListModels_ShowsStock()
    {
        using var conn = TestDb.Seeded();
        var models = new CatalogService(conn).ListModels()
            .ToDictionary(m => m.Name);
        Assert.Equal(10, models["Galaxy S24"].Stock);
        Assert.Equal(5, models["iPhone 15"].Stock);
        Assert.Equal(15, models["Redmi Note 13"].Stock);
    }

    [Fact]
    public void AddModel_Duplicate_Throws()
    {
        using var conn = TestDb.Seeded();
        var catalog = new CatalogService(conn);
        Assert.Throws<DomainException>(
            () => catalog.AddModel("Samsung", "Galaxy S24", 79990));
    }
}
