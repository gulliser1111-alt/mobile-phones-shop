using Microsoft.AspNetCore.Mvc;
using MobilePhones.App.Domain;
using MobilePhones.App.Services;
using MobilePhones.Web.Attributes;

namespace MobilePhones.Web.Controllers;

/// <summary>Справочник поставщиков (менеджер).</summary>
[AuthorizeRole("manager")]
public class SuppliersController : Controller
{
    private readonly CatalogService _catalog;

    public SuppliersController(CatalogService catalog) => _catalog = catalog;

    public IActionResult Index() => View(_catalog.ListSuppliers());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Create(string name, string? phone, string? email)
    {
        try
        {
            _catalog.AddSupplier(name, phone, email);
            TempData["Success"] = "Поставщик добавлен.";
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Edit(int id, string? name, string? phone, string? email)
    {
        try
        {
            _catalog.EditSupplier(id, name, phone, email);
            TempData["Success"] = "Поставщик обновлен.";
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Index));
    }
}
