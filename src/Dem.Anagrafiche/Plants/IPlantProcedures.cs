namespace Dem.Anagrafiche.Plants;

public interface IPlantProcedures
{
    Task<IReadOnlyList<PlantListItem>> ListAsync(CancellationToken cancellationToken);

    Task<PlantDetail?> FindAsync(string code, CancellationToken cancellationToken);

    Task<PlantConnectionProbe> TestConnectionAsync(string code, CancellationToken cancellationToken);

    Task CreateAsync(CreatePlant command, CancellationToken cancellationToken);

    Task UpdateAsync(string code, UpdatePlant command, CancellationToken cancellationToken);
}
