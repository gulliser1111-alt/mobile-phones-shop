using System.Text;
using Microsoft.Data.Sqlite;
using MobilePhones.App.Data;
using MobilePhones.App.Domain;

namespace MobilePhones.App.Services;

public record ReportRow(string ModelName, string Manufacturer, int Quantity,
    double Amount);

public record SalesReportData(string DateFrom, string DateTo, List<ReportRow> Rows)
{
    public int TotalQuantity => Rows.Sum(r => r.Quantity);
    public double TotalAmount => Rows.Sum(r => r.Amount);
}

/// <summary>Формирование отчета по продажам за период.</summary>
public class ReportService
{
    private readonly SqliteConnection _conn;

    public ReportService(SqliteConnection conn) => _conn = conn;

    /// <summary>
    /// Сводный отчет по продажам за период (включительно), даты в формате ГГГГ-ММ-ДД.
    /// Отмененные продажи в отчет не входят.
    /// </summary>
    public SalesReportData SalesReport(string dateFrom, string dateTo)
    {
        var rows = Db.Query(_conn, """
            SELECT m.name, f.name,
                   SUM(i.quantity), SUM(i.quantity * i.sale_price)
            FROM sale_items i
            JOIN sales s ON s.id = i.sale_id
            JOIN phone_models m ON m.id = i.model_id
            JOIN manufacturers f ON f.id = m.manufacturer_id
            WHERE s.status = 'completed'
              AND date(s.created_at) BETWEEN date(?) AND date(?)
            GROUP BY m.id, f.name
            ORDER BY SUM(i.quantity * i.sale_price) DESC
            """, r => new ReportRow(r.GetString(0), r.GetString(1),
                                    r.GetInt32(2), r.GetDouble(3)),
            dateFrom, dateTo);
        return new SalesReportData(dateFrom, dateTo, rows);
    }

    /// <summary>Экспортирует отчет в CSV-файл. Возвращает путь к файлу.</summary>
    public string ExportCsv(SalesReportData report, string path)
    {
        if (report.Rows.Count == 0)
            throw new DomainException(
                $"За период {report.DateFrom} — {report.DateTo} "
                + "продаж не найдено, экспортировать нечего");
        var sb = new StringBuilder();
        sb.AppendLine(
            $"Отчет по продажам за период {report.DateFrom} — {report.DateTo}");
        sb.AppendLine("Модель;Производитель;Количество, шт.;Сумма, руб.");
        foreach (var row in report.Rows)
            sb.AppendLine(
                $"{row.ModelName};{row.Manufacturer};{row.Quantity};{row.Amount:F2}");
        sb.AppendLine();
        sb.AppendLine($"ИТОГО;;{report.TotalQuantity};{report.TotalAmount:F2}");
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        return path;
    }

    /// <summary>Текстовое представление отчета для CLI.</summary>
    public static string FormatReport(SalesReportData report)
    {
        var header =
            $"Отчет по продажам за период {report.DateFrom} — {report.DateTo}";
        if (report.Rows.Count == 0)
            return header + "\nЗа период продаж не найдено.";
        var sb = new StringBuilder(header + "\n");
        sb.AppendLine(new string('-', 64));
        sb.AppendLine($"{"Модель",-28}{"Кол-во",8}{"Сумма, руб.",16}");
        sb.AppendLine(new string('-', 64));
        foreach (var row in report.Rows)
            sb.AppendLine($"{row.ModelName,-28}{row.Quantity,8}{row.Amount,16:F2}");
        sb.AppendLine(new string('-', 64));
        sb.AppendLine(
            $"{"ИТОГО",-28}{report.TotalQuantity,8}{report.TotalAmount,16:F2}");
        return sb.ToString().TrimEnd();
    }
}
