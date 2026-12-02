using Microsoft.AspNetCore.Mvc;
using MobilePhones.App.Domain;
using MobilePhones.App.Services;
using MobilePhones.Web.Attributes;

namespace MobilePhones.Web.Controllers;

/// <summary>Справочник моделей: добавление, редактирование, жизненный цикл (менеджер).</summary>
[AuthorizeRole("manager")]
public class ModelsController : Controller
{
    private readonly CatalogService _catalog;

    public ModelsController(CatalogService catalog) => _catalog = catalog;

    public IActionResult Index() => View(_catalog.ListModels());

    [HttpGet]
    public IActionResult Create()
    {
        ViewBag.Manufacturers = _catalog.ListManufacturers();
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Create(string manufacturerName, string name, double price,
        int? releaseYear, string? os, double? screenDiagonal,
        int? ramGb, int? storageGb, int? batteryMah)
    {
        try
        {
            var id = _catalog.AddModel(manufacturerName, name, price,
                releaseYear, os, screenDiagonal, ramGb, storageGb, batteryMah);
            TempData["Success"] =
                $"Модель добавлена с id={id} в статусе «Создана». "
                + "Заполните характеристики и утвердите модель.";
            return RedirectToAction(nameof(Index));
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Create));
        }
    }

    [HttpGet]
    public IActionResult Edit(int id)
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

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Edit(int id, string? name, int? releaseYear, string? os,
        double? screenDiagonal, int? ramGb, int? storageGb, int? batteryMah,
        double? price)
    {
        try
        {
            _catalog.EditModel(id, name, releaseYear, os, screenDiagonal,
                ramGb, storageGb, batteryMah, price);
            TempData["Success"] = "Модель обновлена.";
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Approve(int id) => Lifecycle(id, _catalog.ApproveModel,
        "Модель утверждена и включена в модельный ряд.");

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Discontinue(int id) => Lifecycle(id, _catalog.DiscontinueModel,
        "Модель снята с производства. Новые поставки недоступны, остатки распродаются.");

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Remove(int id) => Lifecycle(id, _catalog.RemoveModel,
        "Модель выведена из ассортимента.");

    private IActionResult Lifecycle(int id, Action<int> action, string success)
    {
        try
        {
            action(id);
            TempData["Success"] = success;
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Index));
    }
}
