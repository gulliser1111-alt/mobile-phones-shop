namespace MobilePhones.App.Domain;

/// <summary>Нарушение бизнес-правила (остатки, статусы, валидация).</summary>
public class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
}

/// <summary>Ошибка авторизации.</summary>
public class AuthException : DomainException
{
    public AuthException(string message) : base(message) { }
}

/// <summary>Сущность не найдена.</summary>
public class NotFoundException : DomainException
{
    public NotFoundException(string message) : base(message) { }
}
