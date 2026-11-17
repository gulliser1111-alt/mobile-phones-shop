using MobilePhones.App.Data;
using MobilePhones.App.Domain;
using MobilePhones.App.Services;

namespace MobilePhones.Tests;

/// <summary>Модульные тесты: отчет по продажам за период (п. 10.7 плана тестов).</summary>
public class ReportTests
{
    private static int SaleAt(Microsoft.Data.Sqlite.SqliteConnection conn,
        SaleService sales, string modelName, int quantity, string date)
    {
        var saleId = sales.CreateSale(TestDb.SellerId(conn),
            TestDb.ModelId(conn, modelName), quantity);
        Db.Exec(conn, "UPDATE sales SET created_at = ? WHERE id = ?",
                null, $"{date} 12:00:00", saleId);
        return saleId;
    }

    [Fact]
    public void Report_TotalsAreCorrect()
    {
        using var conn = TestDb.Seeded();
        var sales = new SaleService(conn);
        var reports = new ReportService(conn);
        SaleAt(conn, sales, "Galaxy S24", 2, "2026-11-01");
        SaleAt(conn, sales, "Galaxy S24", 1, "2026-11-05");
        SaleAt(conn, sales, "Redmi Note 13", 3, "2026-11-10");

        var report = reports.SalesReport("2026-11-01", "2026-11-30");
        Assert.Equal(6, report.TotalQuantity);
        Assert.Equal(3 * 79990 + 3 * 24990, report.TotalAmount);
        var rows = report.Rows.ToDictionary(r => r.ModelName);
        Assert.Equal(3, rows["Galaxy S24"].Quantity);
        Assert.Equal(3 * 79990, rows["Galaxy S24"].Amount);
        Assert.Equal(3, rows["Redmi Note 13"].Quantity);
    }

    [Fact]
    public void Report_RespectsPeriod()
    {
        using var conn = TestDb.Seeded();
        var sales = new SaleService(conn);
        var reports = new ReportService(conn);
        SaleAt(conn, sales, "Galaxy S24", 2, "2026-10-15");
        SaleAt(conn, sales, "Galaxy S24", 1, "2026-11-05");

        var report = reports.SalesReport("2026-11-01", "2026-11-30");
        Assert.Equal(1, report.TotalQuantity);
    }

    [Fact]
    public void Report_EmptyPeriod()
    {
        using var conn = TestDb.Seeded();
        var report = new ReportService(conn).SalesReport("2020-01-01", "2020-12-31");
        Assert.Empty(report.Rows);
        Assert.Equal(0, report.TotalQuantity);
        Assert.Equal(0, report.TotalAmount);
    }

    [Fact]
    public void Report_ExcludesCancelledSales()
    {
        using var conn = TestDb.Seeded();
        var sales = new SaleService(conn);
        var reports = new ReportService(conn);
        var saleId = SaleAt(conn, sales, "Galaxy S24", 2, "2026-11-01");
        SaleAt(conn, sales, "iPhone 15", 1, "2026-11-02");
        sales.CancelSale(saleId);

        var report = reports.SalesReport("2026-11-01", "2026-11-30");
        Assert.Equal(1, report.TotalQuantity);
        Assert.Equal("iPhone 15", Assert.Single(report.Rows).ModelName);
    }

    [Fact]
    public void Export_Csv()
    {
        using var conn = TestDb.Seeded();
        var sales = new SaleService(conn);
        var reports = new ReportService(conn);
        SaleAt(conn, sales, "Galaxy S24", 2, "2026-11-01");
        var report = reports.SalesReport("2026-11-01", "2026-11-30");
        var path = Path.Combine(Path.GetTempPath(),
            $"report_{Guid.NewGuid():N}.csv");
        try
        {
            reports.ExportCsv(report, path);
            var content = File.ReadAllText(path);
            Assert.Contains("Galaxy S24", content);
            Assert.Contains("ИТОГО", content);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Export_EmptyReport_Throws()
    {
        using var conn = TestDb.Seeded();
        var reports = new ReportService(conn);
        var report = reports.SalesReport("2020-01-01", "2020-12-31");
        var ex = Assert.Throws<DomainException>(
            () => reports.ExportCsv(report, "empty.csv"));
        Assert.Contains("продаж не найдено", ex.Message);
    }
}
