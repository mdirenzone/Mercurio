namespace Dem.Infrastructure.Oracle;

public sealed class OracleOptions
{
    public const string SectionName = "Oracle";

    public string ConnectionString { get; set; } = "";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ConnectionString);
}
