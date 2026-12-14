using Dem.Anagrafiche.Registry;

namespace Dem.Anagrafiche.Catalog;

public sealed class ConfigurationService(IConfigurationProcedures procedures)
{
    public const int MaxValueLength = 4000;

    public Task<IReadOnlyList<ConfigurationRow>> ListAsync(CancellationToken cancellationToken) =>
        procedures.ListAsync(cancellationToken);

    public Task UpdateAsync(int id, UpdateConfiguration command, CancellationToken cancellationToken)
    {
        var value = command.Value ?? "";
        if (value.Length > MaxValueLength)
        {
            throw new RegistryValidationException(new Dictionary<string, string[]>
            {
                ["value"] = ["Il valore supera i 4000 caratteri."],
            });
        }

        return procedures.UpdateAsync(id, value, command.Password == true, cancellationToken);
    }
}
