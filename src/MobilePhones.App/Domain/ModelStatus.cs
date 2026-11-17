namespace MobilePhones.App.Domain;

/// <summary>
/// Жизненный цикл модели (диаграмма состояний):
/// [начальное] -> Создана -> Актуальна -> Снята с производства -> [конечное].
/// </summary>
public enum ModelStatus
{
    Created = 0,       // Создана
    Active = 1,        // Актуальна
    Discontinued = 2,  // Снята с производства
    Removed = 3        // Выведена из ассортимента (конечное состояние)
}

public static class ModelStatusExtensions
{
    public static string Name(this ModelStatus status) => status switch
    {
        ModelStatus.Created => "Создана",
        ModelStatus.Active => "Актуальна",
        ModelStatus.Discontinued => "Снята с производства",
        ModelStatus.Removed => "Выведена из ассортимента",
        _ => status.ToString()
    };
}
