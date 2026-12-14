namespace Dem.Anagrafiche.Users;

public sealed record UserListItem(
    int Id,
    string UserId,
    string Username,
    string? Email,
    bool PasswordNeverExpires,
    bool Active,
    bool AwaitingFirstLogin,
    IReadOnlyList<int> RuleIds,
    IReadOnlyList<string> RuleTitles);

public sealed record CreateUser(
    string UserId,
    string Username,
    string? Password,
    string? Email,
    bool PasswordNeverExpires,
    bool Active,
    bool SendCredentials);

public sealed record UpdateUser(
    string Username,
    string? Email,
    bool PasswordNeverExpires,
    bool Active);

public sealed record ResetUserPassword(string? Password, bool SendCredentials);

public sealed record RuleListItem(int Id, string Key, string Title, string Description);

public sealed record UserRuleChoice(int Id, string Key, string Title, string Description, bool Assigned);

public sealed record UserRules(
    int Id,
    string UserId,
    string Username,
    string? Email,
    bool Active,
    IReadOnlyList<UserRuleChoice> Rules);

public sealed record UpdateUserRules(IReadOnlyList<int>? RuleIds);

public sealed record UserPlantLink(int Id, string Code, string Description, bool Assigned);

public sealed record UserPlants(int Id, IReadOnlyList<UserPlantLink> Plants);

public sealed record UpdateUserPlants(IReadOnlyList<int>? PlantIds);

public sealed record UserActorLink(int Id, string Code, string Description, bool Active, bool Assigned, IReadOnlyList<int> PlantIds);

public sealed record UserActors(int Id, IReadOnlyList<UserActorLink> Actors);

public sealed record UpdateUserActors(IReadOnlyList<int>? ActorIds);

public sealed record UserFlowLink(
    int Id,
    bool Active,
    string Delivery,
    string Plant,
    string DocumentType,
    string Description,
    bool Assigned,
    int? PlantId);

public sealed record UserFlows(int Id, IReadOnlyList<UserFlowLink> Flows);

public sealed record UpdateUserFlows(IReadOnlyList<int>? FlowIds);

public sealed record UserActorPlantLink(
    int Id,
    int PlantId,
    string PlantCode,
    string Plant,
    string ActorCode,
    string Description,
    bool Assigned);

public sealed record UserActorPlants(int Id, IReadOnlyList<UserActorPlantLink> ActorPlants);

public sealed record UpdateUserActorPlants(IReadOnlyList<int>? ActorPlantIds);
