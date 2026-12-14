namespace Dem.Anagrafiche.Users;

public interface IUserProcedures
{
    Task<IReadOnlyList<UserListItem>> ListAsync(CancellationToken cancellationToken);

    Task<UserListItem?> FindAsync(int id, CancellationToken cancellationToken);

    Task CreateAsync(CreateUser command, CancellationToken cancellationToken);

    Task UpdateAsync(int id, UpdateUser command, CancellationToken cancellationToken);

    Task ResetPasswordAsync(int id, ResetUserPassword command, CancellationToken cancellationToken);

    Task SetInitialPasswordAsync(int id, string password, CancellationToken cancellationToken);

    Task DeleteAsync(int id, CancellationToken cancellationToken);

    Task<IReadOnlyList<RuleListItem>> ListRulesAsync(CancellationToken cancellationToken);

    Task<UserRules> GetRulesAsync(int id, CancellationToken cancellationToken);

    Task ReplaceRulesAsync(int id, IReadOnlyList<int> ruleIds, CancellationToken cancellationToken);

    Task<UserPlants> GetPlantsAsync(int id, CancellationToken cancellationToken);

    Task ReplacePlantsAsync(int id, IReadOnlyList<int> plantIds, CancellationToken cancellationToken);

    Task<UserActors> GetActorsAsync(int id, CancellationToken cancellationToken);

    Task ReplaceActorsAsync(int id, IReadOnlyList<int> actorIds, CancellationToken cancellationToken);

    Task<UserFlows> GetFlowsAsync(int id, CancellationToken cancellationToken);

    Task ReplaceFlowsAsync(int id, IReadOnlyList<int> flowIds, CancellationToken cancellationToken);

    Task<UserActorPlants> GetActorPlantsAsync(int id, CancellationToken cancellationToken);

    Task ReplaceActorPlantsAsync(int id, IReadOnlyList<int> actorPlantIds, CancellationToken cancellationToken);
}
