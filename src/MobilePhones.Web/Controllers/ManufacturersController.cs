using Microsoft.AspNetCore.Mvc;
using MobilePhones.App.Domain;
using MobilePhones.App.Services;
using MobilePhones.Web.Attributes;

namespace MobilePhones.Web.Controllers;

/// <summary>Справочник производителей (менеджер).</summary>
[AuthorizeRole("manager")]
public class ManufacturersController : Controller
{
    private readonly CatalogService _catalog;

    public ManufacturersController(CatalogService catalog) => _catalog = catalog;

    public IActionResult Index() => View(_catalog.ListManufacturers());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Create(string name, string? country, string? website)
    {
        try
        {
            _catalog.AddManufacturer(name, country, website);
            TempData["Success"] = "Производитель добавлен.";
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Edit(int id, string? name, string? country, string? website)
    {
        try
        {
            _catalog.EditManufacturer(id, name, country, website);
            TempData["Success"] = "Производитель обновлен.";
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Delete(int id)
    {
        try
        {
            _catalog.DeleteManufacturer(id);
            TempData["Success"] = "Производитель удален.";
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Index));
    }
}
