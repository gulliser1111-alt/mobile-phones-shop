using Microsoft.AspNetCore.Mvc;
using MobilePhones.App.Domain;
using MobilePhones.App.Services;
using MobilePhones.Web.Attributes;

namespace MobilePhones.Web.Controllers;

/// <summary>Отчет по продажам за период (менеджер), экспорт в CSV.</summary>
[AuthorizeRole("manager")]
public class ReportsController : Controller
{
    private readonly ReportService _reports;
    private readonly IWebHostEnvironment _env;

    public ReportsController(ReportService reports, IWebHostEnvironment env)
    {
        _reports = reports;
        _env = env;
    }

    [HttpGet]
    public IActionResult Index(string? dateFrom, string? dateTo)
    {
        if (dateFrom is null || dateTo is null)
            return View(null);
        var report = _reports.SalesReport(dateFrom, dateTo);
        return View(report);
    }

    [HttpGet]
    public IActionResult Export(string dateFrom, string dateTo)
    {
        try
        {
            var report = _reports.SalesReport(dateFrom, dateTo);
            var path = Path.Combine(_env.ContentRootPath,
                $"report_{dateFrom}_{dateTo}.csv");
            _reports.ExportCsv(report, path);
            var bytes = System.IO.File.ReadAllBytes(path);
            System.IO.File.Delete(path);
            return File(bytes, "text/csv", Path.GetFileName(path));
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
    }
}
