using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MobilePhones.App.Domain;
using MobilePhones.App.Services;

namespace MobilePhones.Web.Controllers;

/// <summary>Продажи: оформление и отмена (продавец), журнал (менеджер).</summary>
[Authorize]
public class SalesController : Controller
{
    private readonly SaleService _sales;
    private readonly CatalogService _catalog;

    public SalesController(SaleService sales, CatalogService catalog)
    {
        _sales = sales;
        _catalog = catalog;
    }

    private int CurrentUserId
        => int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);

    public IActionResult Index()
    {
        var onlyMine = User.FindFirst(ClaimTypes.Role)?.Value == "seller";
        return View(_sales.ListSales(onlyMine ? CurrentUserId : null));
    }

    [HttpGet]
    public IActionResult Create()
    {
        var models = _catalog.ListModels()
            .Where(m => m.Stock > 0 && m.Status is ModelStatus.Active
                or ModelStatus.Discontinued)
            .ToList();
        return View(models);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Create(int modelId, int quantity)
    {
        try
        {
            var saleId = _sales.CreateSale(CurrentUserId, modelId, quantity);
            var sale = _sales.GetSale(saleId);
            TempData["Success"] =
                $"Продажа №{saleId} оформлена. Сумма: {sale.Total:F2} руб. "
                + $"Остаток: {_sales.GetStock(modelId)} шт.";
            return RedirectToAction(nameof(Index));
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Create));
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Cancel(int id)
    {
        try
        {
            var sale = _sales.GetSale(id);
            _sales.CancelSale(id);
            var returned = string.Join(", ",
                sale.Items.Select(i => $"{i.ModelName} +{i.Quantity} шт."));
            TempData["Success"] =
                $"Продажа №{id} отменена. Возвращено на склад: {returned}.";
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Index));
    }
}
