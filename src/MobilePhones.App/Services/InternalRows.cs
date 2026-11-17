using MobilePhones.App.Domain;

namespace MobilePhones.App.Services;

internal record ModelInfo(string Name, ModelStatus Status, double Price);

internal record SaleHeader(int Id, string Seller, string CreatedAt, string Status);

internal record SupplyHeader(int Id, string Supplier, string Manager,
    string CreatedAt);
