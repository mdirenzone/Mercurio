namespace Dem.Anagrafiche.ActorPlants;

public interface IActorPlantProcedures
{
    Task<IReadOnlyList<ActorPlantIndexItem>> ListAsync(CancellationToken cancellationToken);

    Task<ActorPlantOverview> GetAsync(string actorCode, CancellationToken cancellationToken);

    Task ReplaceAsync(string actorCode, IReadOnlyList<string> plantCodes, CancellationToken cancellationToken);
}
