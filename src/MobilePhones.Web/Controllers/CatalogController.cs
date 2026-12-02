using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MobilePhones.App.Domain;
using MobilePhones.App.Services;

namespace MobilePhones.Web.Controllers;

/// <summary>Просмотр модельного ряда и поиск (доступно обеим ролям).</summary>
[Authorize]
public class CatalogController : Controller
{
    private readonly CatalogService _catalog;

    public CatalogController(CatalogService catalog) => _catalog = catalog;

    public IActionResult Index(string? name, string? manufacturer,
        double? minPrice, double? maxPrice, string? os)
    {
        var hasFilter = name is not null || manufacturer is not null
                        || minPrice is not null || maxPrice is not null
                        || os is not null;
        var models = hasFilter
            ? _catalog.SearchModels(name, manufacturer, minPrice, maxPrice, os)
            : _catalog.ListModels();
        ViewBag.Name = name;
        ViewBag.Manufacturer = manufacturer;
        ViewBag.MinPrice = minPrice;
        ViewBag.MaxPrice = maxPrice;
        ViewBag.Os = os;
        return View(models);
    }

    public IActionResult Details(int id)
    {
        try
        {
            return View(_catalog.GetModel(id));
        }
        catch (NotFoundException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
    }
}
