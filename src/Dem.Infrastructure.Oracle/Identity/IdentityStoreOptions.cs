namespace Dem.Infrastructure.Oracle.Identity;

public sealed class IdentityStoreOptions
{
    public const string SectionName = "Auth";

    /// <summary>
    /// Connessione ODP.NET allo schema utenti Codetex (AspNetUsers), lo stesso archivio di HumanWare.
    /// Resta vuota nel repository: va nei user secrets.
    /// </summary>
    public string ConnectionString { get; set; } = "";
}
