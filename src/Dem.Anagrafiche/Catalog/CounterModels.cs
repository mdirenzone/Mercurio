namespace Dem.Anagrafiche.Catalog;

public sealed record CounterRow(
    int Id,
    int PlantId,
    int ActorId,
    int DocTypeId,
    string Plant,
    string Actor,
    string DocType,
    int Progressive,
    bool PlantInactive,
    bool ActorInactive,
    bool DocTypeInactive);

public sealed record UpdateCounter(long Progressive);

public interface ICounterProcedures
{
    Task<IReadOnlyList<CounterRow>> ListAsync(CancellationToken cancellationToken);

    Task UpdateAsync(int id, int progressive, CancellationToken cancellationToken);
}
