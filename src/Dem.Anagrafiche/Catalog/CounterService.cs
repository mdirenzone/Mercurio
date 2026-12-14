using Dem.Anagrafiche.Registry;

namespace Dem.Anagrafiche.Catalog;

public sealed class CounterService(ICounterProcedures procedures)
{
    public Task<IReadOnlyList<CounterRow>> ListAsync(CancellationToken cancellationToken) =>
        procedures.ListAsync(cancellationToken);

    public Task UpdateAsync(int id, UpdateCounter command, CancellationToken cancellationToken)
    {
        if (command.Progressive < 0)
        {
            throw new RegistryValidationException(new Dictionary<string, string[]>
            {
                ["progressive"] = ["Il progressivo non può essere negativo."],
            });
        }

        if (command.Progressive > int.MaxValue)
        {
            throw new RegistryValidationException(new Dictionary<string, string[]>
            {
                ["progressive"] = ["Il progressivo è fuori dall'intervallo consentito."],
            });
        }

        return procedures.UpdateAsync(id, (int)command.Progressive, cancellationToken);
    }
}
