using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using MobilePhones.App.Domain;
using MobilePhones.App.Services;
using MobilePhones.Web.Attributes;

namespace MobilePhones.Web.Controllers;

/// <summary>Поставки: оформление и журнал (только менеджер).</summary>
[AuthorizeRole("manager")]
public class SuppliesController : Controller
{
    private readonly SupplyService _supplies;
    private readonly CatalogService _catalog;

    public SuppliesController(SupplyService supplies, CatalogService catalog)
    {
        _supplies = supplies;
        _catalog = catalog;
    }

    private int CurrentUserId
        => int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);

    public IActionResult Index() => View(_supplies.ListSupplies());

    [HttpGet]
    public IActionResult Create()
    {
        ViewBag.Suppliers = _catalog.ListSuppliers();
        ViewBag.Models = _catalog.ListModels()
            .Where(m => m.Status == ModelStatus.Active).ToList();
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Create(int supplierId, int[] modelId,
        int[] quantity, double[] purchasePrice)
    {
        try
        {
            var items = modelId.Select((id, i) =>
                    new SupplyItemInput(id, quantity[i], purchasePrice[i]))
                .ToList();
            var supplyId = _supplies.CreateSupply(supplierId, CurrentUserId, items);
            var supply = _supplies.GetSupply(supplyId);
            TempData["Success"] =
                $"Поставка №{supplyId} оформлена. Сумма: {supply.Total:F2} руб.";
            return RedirectToAction(nameof(Index));
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Create));
        }
    }
}
