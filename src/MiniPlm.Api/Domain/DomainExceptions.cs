namespace MiniPlm.Api.Domain;

/// <summary>Base class for expected business-rule errors mapped to clean HTTP status codes.</summary>
public abstract class DomainException : Exception
{
    public int StatusCode { get; }

    protected DomainException(string message, int statusCode) : base(message)
    {
        StatusCode = statusCode;
    }
}

public sealed class NotFoundException : DomainException
{
    public NotFoundException(string message) : base(message, 404) { }
}

public sealed class ConflictException : DomainException
{
    public ConflictException(string message) : base(message, 409) { }
}

public sealed class ValidationDomainException : DomainException
{
    public ValidationDomainException(string message) : base(message, 400) { }
}

public sealed class CycleDetectedException : DomainException
{
    public IReadOnlyList<int> CyclePath { get; }

    public CycleDetectedException(string message, IReadOnlyList<int> cyclePath)
        : base(message, 409)
    {
        CyclePath = cyclePath;
    }
}
