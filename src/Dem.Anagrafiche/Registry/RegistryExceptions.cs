namespace Dem.Anagrafiche.Registry;

public sealed class RegistryConstraintException : Exception
{
    public RegistryConstraintException(string detail)
        : base(detail)
    {
    }
}

public sealed class RegistryValidationException : Exception
{
    public RegistryValidationException(IReadOnlyDictionary<string, string[]> errors)
        : base("Dati non validi.")
    {
        Errors = errors;
    }

    public IReadOnlyDictionary<string, string[]> Errors { get; }
}

public sealed class RegistryNotFoundException : Exception
{
    public RegistryNotFoundException(string title, string detail)
        : base(detail)
    {
        Title = title;
    }

    public string Title { get; }
}

/// <summary>
/// Oracle:ConnectionString non è valorizzata: le anagrafiche non possono leggere MERCURIO.
/// </summary>
public sealed class RegistryStoreUnavailableException : Exception
{
    public RegistryStoreUnavailableException()
        : base("Database MERCURIO non configurato.")
    {
    }
}

/// <summary>
/// Il collega non ha ancora consegnato il nome della procedura, oppure il nome c'è ma i parametri non sono mappati.
/// </summary>
public sealed class ProcedureContractMissingException : Exception
{
    public ProcedureContractMissingException(string operation)
        : base($"Manca il contratto della procedura per: {operation}.")
    {
        Operation = operation;
    }

    public string Operation { get; }
}

/// <summary>
/// Errore restituito da Oracle. Il messaggio è quello del database, senza stack trace.
/// </summary>
public sealed class RegistryProcedureException : Exception
{
    public RegistryProcedureException(string message, string? oracleCode, Exception? innerException)
        : base(message, innerException)
    {
        OracleCode = oracleCode;
    }

    public string? OracleCode { get; }
}
