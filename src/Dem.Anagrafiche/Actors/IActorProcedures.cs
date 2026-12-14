namespace Dem.Anagrafiche.Actors;

public interface IActorProcedures
{
    Task<IReadOnlyList<Actor>> ListAsync(CancellationToken cancellationToken);

    Task<Actor?> FindAsync(string code, CancellationToken cancellationToken);

    Task CreateAsync(CreateActor command, CancellationToken cancellationToken);

    Task UpdateAsync(string code, UpdateActor command, CancellationToken cancellationToken);
}
