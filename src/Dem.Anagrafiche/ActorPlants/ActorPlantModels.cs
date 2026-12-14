namespace Dem.Anagrafiche.ActorPlants;

public sealed record ActorPlantLink(string PlantCode, string Description, bool Assigned, bool Active);

public sealed record ActorPlantOverview(string ActorCode, IReadOnlyList<ActorPlantLink> Plants);

public sealed record ActorPlantIndexItem(
    string ActorCode,
    string CompanyCode,
    string Description,
    bool Active,
    IReadOnlyList<string> PlantCodes);

public sealed record UpdateActorPlants(IReadOnlyList<string>? PlantCodes);
