namespace Libravoxen.Application.Common.Exceptions;

/// <summary>
/// Transient database contention after bounded retries were exhausted.
/// Mapped to HTTP 503 at the API boundary.
/// </summary>
public class TransientPersistenceException : Exception
{
    public TransientPersistenceException(string message)
        : base(message)
    {
    }

    public TransientPersistenceException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
