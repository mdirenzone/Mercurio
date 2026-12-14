namespace Dem.Anagrafiche.Catalog;

public sealed record ConfigurationRow(int Id, string Key, string? Description, string? Value, bool Password);

public sealed record UpdateConfiguration(string? Value, bool? Password);

public interface IConfigurationProcedures
{
    Task<IReadOnlyList<ConfigurationRow>> ListAsync(CancellationToken cancellationToken);

    Task UpdateAsync(int id, string value, bool markPassword, CancellationToken cancellationToken);
}
