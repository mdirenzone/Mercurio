using Dem.Anagrafiche.Registry;

namespace Dem.Anagrafiche.ActorPlants;

public sealed class ActorPlantService(IActorPlantProcedures procedures)
{
    public Task<IReadOnlyList<ActorPlantIndexItem>> ListAsync(CancellationToken cancellationToken) =>
        procedures.ListAsync(cancellationToken);

    public Task<ActorPlantOverview> GetAsync(string actorCode, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var normalized = errors.Require(RegistryFields.Code, actorCode, "L'attore è obbligatorio.");
        errors.ThrowIfAny();
        return procedures.GetAsync(normalized, cancellationToken);
    }

    public Task ReplaceAsync(string actorCode, UpdateActorPlants command, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var normalizedActor = errors.Require(RegistryFields.Code, actorCode, "L'attore è obbligatorio.");
        var plantCodes = command.PlantCodes ?? [];
        var normalizedPlants = new List<string>(plantCodes.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var duplicates = new List<string>();

        for (var index = 0; index < plantCodes.Count; index++)
        {
            var plantCode = plantCodes[index];
            if (string.IsNullOrWhiteSpace(plantCode))
            {
                errors.Add(RegistryFields.PlantCodes, "Ogni stabilimento associato deve avere un codice.");
                continue;
            }

            var trimmed = plantCode.Trim();
            if (!seen.Add(trimmed))
            {
                duplicates.Add(trimmed);
                continue;
            }

            normalizedPlants.Add(trimmed);
        }

        errors.ThrowIfAny();
        if (duplicates.Count > 0)
        {
            var list = string.Join(", ", duplicates);
            throw new RegistryConstraintException(
                duplicates.Count == 1
                    ? $"Lo stabilimento {list} è indicato più di una volta. Ogni stabilimento può essere associato una sola volta allo stesso attore."
                    : $"Questi stabilimenti sono indicati più di una volta: {list}. Ogni stabilimento può essere associato una sola volta allo stesso attore.");
        }

        return procedures.ReplaceAsync(normalizedActor, normalizedPlants, cancellationToken);
    }
}
