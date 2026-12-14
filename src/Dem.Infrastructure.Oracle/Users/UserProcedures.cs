using Dem.Anagrafiche.Registry;
using Dem.Anagrafiche.Users;
using Dem.Infrastructure.Oracle.Data;
using Dem.Infrastructure.Oracle.Registry;
using Microsoft.EntityFrameworkCore;

namespace Dem.Infrastructure.Oracle.Users;

internal sealed class UserProcedures(RegistryGateway gateway, CredentialMailer mailer) : IUserProcedures
{
    private static readonly RuleSeed[] Seeds =
    [
        new(1, "ADMINISTRATOR", "Amministratore", "Vede tutto, comprese le anagrafiche di gestione utenti e ruoli.", "AD"),
        new(2, "LOCALADMIN", "Amministratore locale", "Vede tutto ciò che compete al LocalAdmin.", "LA"),
        new(3, "OPERATOR", "Operatore", "Home e monitoraggio flussi, limitati a stabilimenti e attori assegnati.", "OP"),
        new(4, "CUSTOMER", "Cliente", "Home e monitoraggio flussi, limitati agli attori assegnati.", "CU"),
    ];

    public async Task<IReadOnlyList<UserListItem>> ListAsync(CancellationToken cancellationToken)
    {
        await EnsureRulesAsync(cancellationToken).ConfigureAwait(false);
        return await gateway.ReadAsync(async (database, token) =>
        {
            var users = await database.Utenti.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var rules = await database.Regole.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var links = await database.UtentiRegole.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            return (IReadOnlyList<UserListItem>)users
                .Where(row => RegistryGateway.IsVisible(row.Deleted))
                .OrderBy(row => row.UserId, StringComparer.OrdinalIgnoreCase)
                .Select(row => ToListItem(row, rules, links))
                .ToList();
        }, cancellationToken).ConfigureAwait(false);
    }

    public async Task<UserListItem?> FindAsync(int id, CancellationToken cancellationToken)
    {
        await EnsureRulesAsync(cancellationToken).ConfigureAwait(false);
        return await gateway.ReadAsync(async (database, token) =>
        {
            var user = await FindVisibleAsync(database, id, token).ConfigureAwait(false);
            if (user is null)
            {
                return null;
            }

            var rules = await database.Regole.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var links = await database.UtentiRegole.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            return ToListItem(user, rules, links);
        }, cancellationToken).ConfigureAwait(false);
    }

    public async Task CreateAsync(CreateUser command, CancellationToken cancellationToken)
    {
        var stamp = gateway.Stamp();
        await gateway.ReadAsync(async (database, token) =>
        {
            var users = await database.Utenti.ToListAsync(token).ConfigureAwait(false);
            if (users.Any(row => SameLogin(row.UserId, command.UserId)))
            {
                throw new RegistryConstraintException("Lo UserID è già presente. Non è possibile salvare due utenti con lo stesso UserID.");
            }

            var staleRules = await database.UtentiRegole.ToListAsync(token).ConfigureAwait(false);
            database.UtentiRegole.RemoveRange(staleRules.Where(row => SameLogin(row.UserId, command.UserId)));

            var row = new MrcUtente
            {
                UserId = command.UserId,
                Username = command.Username,
                Email = command.Email,
                Password = UserPasswordHash.HashOrNull(command.Password),
                DataCreation = stamp.At,
                DataLastUpdatePassword = !string.IsNullOrEmpty(command.Password) && !command.SendCredentials ? stamp.At : null,
                PasswordNeverExpires = command.PasswordNeverExpires,
                Active = command.Active,
                Deleted = false,
                Hidden = false,
                IsSystem = false,
            };
            RegistryGateway.TouchInsert(row, stamp);
            database.Utenti.Add(row);
            if (command.SendCredentials)
            {
                await mailer.SendAsync(command.Email ?? "", command.UserId, command.Password, token).ConfigureAwait(false);
            }

            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task UpdateAsync(int id, UpdateUser command, CancellationToken cancellationToken)
    {
        var stamp = gateway.Stamp();
        await gateway.ReadAsync(async (database, token) =>
        {
            var user = await RequireTrackedAsync(database, id, token).ConfigureAwait(false);
            EnsureMutable(user);
            user.Username = command.Username;
            user.Email = command.Email;
            user.PasswordNeverExpires = command.PasswordNeverExpires;
            user.Active = command.Active;
            RegistryGateway.TouchUpdate(user, stamp);
            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task ResetPasswordAsync(int id, ResetUserPassword command, CancellationToken cancellationToken)
    {
        var stamp = gateway.Stamp();
        await gateway.ReadAsync(async (database, token) =>
        {
            var user = await RequireTrackedAsync(database, id, token).ConfigureAwait(false);
            EnsureMutable(user);
            var password = command.Password;
            if (password is not null && string.IsNullOrWhiteSpace(user.Email))
            {
                throw new RegistryValidationException(new Dictionary<string, string[]>
                {
                    ["email"] = ["La mail è obbligatoria nel caso in cui il campo password sia compilato."],
                });
            }

            if (password is not null && !command.SendCredentials)
            {
                throw new RegistryValidationException(new Dictionary<string, string[]>
                {
                    ["sendCredentials"] = ["Con una password impostata l'invio delle credenziali è obbligatorio."],
                });
            }

            if (command.SendCredentials && string.IsNullOrWhiteSpace(user.Email))
            {
                throw new RegistryValidationException(new Dictionary<string, string[]>
                {
                    ["email"] = ["Per inviare le credenziali serve un indirizzo email."],
                });
            }

            user.Password = UserPasswordHash.HashOrNull(password);
            user.DataLastUpdatePassword = null;
            RegistryGateway.TouchUpdate(user, stamp);
            if (command.SendCredentials)
            {
                await mailer.SendAsync(user.Email ?? "", user.UserId, password, token).ConfigureAwait(false);
            }

            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task SetInitialPasswordAsync(int id, string password, CancellationToken cancellationToken)
    {
        var stamp = gateway.Stamp();
        await gateway.ReadAsync(async (database, token) =>
        {
            var user = await RequireTrackedAsync(database, id, token).ConfigureAwait(false);
            if (user.DataLastUpdatePassword is not null)
            {
                throw new RegistryConstraintException("La password personale è già stata impostata.");
            }

            user.Password = UserPasswordHash.HashOrNull(password);
            user.DataLastUpdatePassword = stamp.At;
            RegistryGateway.TouchUpdate(user, stamp);
            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        await gateway.ReadAsync(async (database, token) =>
        {
            var user = await RequireTrackedAsync(database, id, token).ConfigureAwait(false);
            if (user.IsSystem == true)
            {
                throw new RegistryConstraintException("Questo utente è di sistema e non può essere eliminato.");
            }

            var rules = await database.UtentiRegole.ToListAsync(token).ConfigureAwait(false);
            database.UtentiRegole.RemoveRange(rules.Where(row => SameLogin(row.UserId, user.UserId)));
            await RemoveOwnedAsync(database.UtentiStabilimenti, user.Id, token).ConfigureAwait(false);
            await RemoveOwnedAsync(database.UtentiAttori, user.Id, token).ConfigureAwait(false);
            await RemoveOwnedAsync(database.UtentiFlussi, user.Id, token).ConfigureAwait(false);
            await RemoveOwnedAsync(database.UtentiStabilimentiAttori, user.Id, token).ConfigureAwait(false);
            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
        await gateway.ReadAsync(async (database, token) =>
        {
            var user = await RequireTrackedAsync(database, id, token).ConfigureAwait(false);
            database.Utenti.Remove(user);
            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<RuleListItem>> ListRulesAsync(CancellationToken cancellationToken)
    {
        await EnsureRulesAsync(cancellationToken).ConfigureAwait(false);
        return await gateway.ReadAsync(async (database, token) =>
        {
            var rules = await database.Regole.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            return MapRules(rules);
        }, cancellationToken).ConfigureAwait(false);
    }

    public async Task<UserRules> GetRulesAsync(int id, CancellationToken cancellationToken)
    {
        await EnsureRulesAsync(cancellationToken).ConfigureAwait(false);
        return await gateway.ReadAsync(async (database, token) =>
        {
            var user = await FindVisibleAsync(database, id, token).ConfigureAwait(false);
            if (user is null)
            {
                throw NotFound();
            }

            var rules = await database.Regole.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var links = await database.UtentiRegole.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var assigned = AssignedRuleIds(user, links);
            var choices = rules
                .Where(row => row.Active == true)
                .OrderBy(row => row.Id)
                .Select(row => new UserRuleChoice(row.Id, row.RuleKey, row.ShortDesc, row.Descrizione, assigned.Contains(row.Id)))
                .ToList();
            return new UserRules(user.Id, user.UserId, user.Username, user.Email, user.Active == true, choices);
        }, cancellationToken).ConfigureAwait(false);
    }

    public async Task ReplaceRulesAsync(int id, IReadOnlyList<int> ruleIds, CancellationToken cancellationToken)
    {
        await EnsureRulesAsync(cancellationToken).ConfigureAwait(false);
        var stamp = gateway.Stamp();
        await gateway.ReadAsync(async (database, token) =>
        {
            var user = await RequireTrackedAsync(database, id, token).ConfigureAwait(false);
            EnsureMutable(user);
            var rules = await database.Regole.ToListAsync(token).ConfigureAwait(false);
            var active = rules.Where(row => row.Active == true).Select(row => row.Id).ToHashSet();
            var missing = ruleIds.Where(ruleId => !active.Contains(ruleId)).ToList();
            if (missing.Count > 0)
            {
                throw new RegistryConstraintException("Una delle regole indicate non esiste o non è assegnabile.");
            }

            var links = await database.UtentiRegole.ToListAsync(token).ConfigureAwait(false);
            var current = links.Where(row => SameLogin(row.UserId, user.UserId)).ToList();
            var desired = ruleIds.ToHashSet();
            foreach (var ruleId in desired)
            {
                var rows = current.Where(row => row.IdRule == ruleId).ToList();
                if (rows.Count == 0)
                {
                    var created = new MrcUtenteRegola
                    {
                        UserId = user.UserId,
                        IdRule = ruleId,
                        Value = true,
                    };
                    RegistryGateway.TouchInsert(created, stamp);
                    database.UtentiRegole.Add(created);
                    continue;
                }

                rows[0].Value = true;
                rows[0].UserId = user.UserId;
                RegistryGateway.TouchUpdate(rows[0], stamp);
                database.UtentiRegole.RemoveRange(rows.Skip(1));
            }

            database.UtentiRegole.RemoveRange(current.Where(row => !desired.Contains(row.IdRule)));
            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<UserPlants> GetPlantsAsync(int id, CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            var user = await RequireVisibleAsync(database, id, token).ConfigureAwait(false);
            var plants = await database.Stabilimenti.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var links = await database.UtentiStabilimenti.AsNoTracking().Where(row => row.IdUser == user.Id).ToListAsync(token).ConfigureAwait(false);
            var assigned = links.Where(Live).Select(row => row.IdPlant).ToHashSet();
            var rows = plants
                .Where(row => RegistryGateway.IsVisible(row.Deleted) && row.Active == true)
                .OrderBy(row => row.Code, StringComparer.OrdinalIgnoreCase)
                .ThenBy(row => row.Id)
                .Select(row => new UserPlantLink(row.Id, row.Code, row.Description, assigned.Contains(row.Id)))
                .ToList();
            return new UserPlants(user.Id, rows);
        }, cancellationToken);

    public async Task ReplacePlantsAsync(int id, IReadOnlyList<int> plantIds, CancellationToken cancellationToken)
    {
        var stamp = gateway.Stamp();
        await gateway.ReadAsync(async (database, token) =>
        {
            var user = await RequireTrackedAsync(database, id, token).ConfigureAwait(false);
            var plants = await database.Stabilimenti.ToListAsync(token).ConfigureAwait(false);
            var allowed = plants.Where(row => RegistryGateway.IsVisible(row.Deleted) && row.Active == true).Select(row => row.Id).ToHashSet();
            RejectMissing(plantIds, allowed, "Uno stabilimento indicato non esiste o non è attivo.", "Questi stabilimenti non esistono o non sono attivi: ");
            var links = await database.UtentiStabilimenti.Where(row => row.IdUser == user.Id).ToListAsync(token).ConfigureAwait(false);
            Sync(database.UtentiStabilimenti, links, plantIds.ToHashSet(), row => row.IdPlant, plantId => new MrcUtenteStabilimento
            {
                IdUser = user.Id,
                UserLogin = user.UserId,
                IdPlant = plantId,
            }, stamp);
            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<UserActors> GetActorsAsync(int id, CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            var user = await RequireVisibleAsync(database, id, token).ConfigureAwait(false);
            var actors = await database.Attori.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var pairs = await database.AttoriStabilimenti.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var links = await database.UtentiAttori.AsNoTracking().Where(row => row.IdUser == user.Id).ToListAsync(token).ConfigureAwait(false);
            var assigned = links.Where(Live).Select(row => row.IdActor).ToHashSet();
            var plantsByActor = pairs
                .Where(row => RegistryGateway.IsVisible(row.Deleted) && row.IdPlant is not null)
                .GroupBy(row => row.IdActor)
                .ToDictionary(
                    group => group.Key,
                    group => (IReadOnlyList<int>)group.Select(row => row.IdPlant!.Value).Distinct().ToList());
            var rows = actors
                .Where(row => RegistryGateway.IsVisible(row.Deleted))
                .OrderBy(row => row.Code, StringComparer.OrdinalIgnoreCase)
                .Select(row => new UserActorLink(
                    row.Id,
                    row.Code,
                    row.Description,
                    row.Active == true,
                    assigned.Contains(row.Id),
                    plantsByActor.GetValueOrDefault(row.Id) ?? []))
                .ToList();
            return new UserActors(user.Id, rows);
        }, cancellationToken);

    public async Task ReplaceActorsAsync(int id, IReadOnlyList<int> actorIds, CancellationToken cancellationToken)
    {
        var stamp = gateway.Stamp();
        await gateway.ReadAsync(async (database, token) =>
        {
            var user = await RequireTrackedAsync(database, id, token).ConfigureAwait(false);
            var actors = await database.Attori.ToListAsync(token).ConfigureAwait(false);
            var allowed = actors.Where(row => RegistryGateway.IsVisible(row.Deleted)).Select(row => row.Id).ToHashSet();
            RejectMissing(actorIds, allowed, "Un attore indicato non esiste.", "Questi attori non esistono: ");
            var links = await database.UtentiAttori.Where(row => row.IdUser == user.Id).ToListAsync(token).ConfigureAwait(false);
            Sync(database.UtentiAttori, links, actorIds.ToHashSet(), row => row.IdActor, actorId => new MrcUtenteAttore
            {
                IdUser = user.Id,
                UserLogin = user.UserId,
                IdActor = actorId,
            }, stamp);
            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<UserFlows> GetFlowsAsync(int id, CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            var user = await RequireVisibleAsync(database, id, token).ConfigureAwait(false);
            var flows = await database.Flussi.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var plants = await database.Stabilimenti.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var documents = await database.TipiDocumento.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var deliveries = await database.TipiConsegna.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var links = await database.UtentiFlussi.AsNoTracking().Where(row => row.IdUser == user.Id).ToListAsync(token).ConfigureAwait(false);
            var assigned = links.Where(Live).Select(row => row.IdFlow).ToHashSet();
            var plantById = plants.ToDictionary(row => row.Id);
            var documentById = documents.ToDictionary(row => row.Id);
            var deliveryById = deliveries.ToDictionary(row => row.Id);
            var rows = flows
                .Where(row => row.Deleted != true)
                .OrderBy(row => row.Description ?? "", StringComparer.OrdinalIgnoreCase)
                .ThenBy(row => row.Id)
                .Select(row =>
                {
                    var plant = row.PlantId is int plantId && plantById.TryGetValue(plantId, out var foundPlant) ? foundPlant : null;
                    var document = row.DocTypeId is int documentId && documentById.TryGetValue(documentId, out var foundDocument) ? foundDocument : null;
                    var delivery = row.DeliveryTypeId is int deliveryId && deliveryById.TryGetValue(deliveryId, out var foundDelivery) ? foundDelivery.Description ?? "" : "";
                    return new UserFlowLink(
                        row.Id,
                        row.Active == true,
                        delivery,
                        plant?.Code ?? "",
                        document?.Code ?? "",
                        string.IsNullOrWhiteSpace(row.Description) ? $"Flusso {row.Id}" : row.Description,
                        assigned.Contains(row.Id),
                        row.PlantId);
                })
                .ToList();
            return new UserFlows(user.Id, rows);
        }, cancellationToken);

    public async Task ReplaceFlowsAsync(int id, IReadOnlyList<int> flowIds, CancellationToken cancellationToken)
    {
        var stamp = gateway.Stamp();
        await gateway.ReadAsync(async (database, token) =>
        {
            var user = await RequireTrackedAsync(database, id, token).ConfigureAwait(false);
            var flows = await database.Flussi.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var allowed = flows.Where(row => row.Deleted != true).Select(row => row.Id).ToHashSet();
            RejectMissing(flowIds, allowed, "Un flusso indicato non è in anagrafica.", "Questi flussi non sono in anagrafica: ");
            var links = await database.UtentiFlussi.Where(row => row.IdUser == user.Id).ToListAsync(token).ConfigureAwait(false);
            Sync(database.UtentiFlussi, links, flowIds.ToHashSet(), row => row.IdFlow, flowId => new MrcUtenteFlusso
            {
                IdUser = user.Id,
                UserLogin = user.UserId,
                IdFlow = flowId,
            }, stamp);
            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<UserActorPlants> GetActorPlantsAsync(int id, CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            var user = await RequireVisibleAsync(database, id, token).ConfigureAwait(false);
            var pairs = await database.AttoriStabilimenti.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var actors = await database.Attori.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var plants = await database.Stabilimenti.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var links = await database.UtentiStabilimentiAttori.AsNoTracking().Where(row => row.IdUser == user.Id).ToListAsync(token).ConfigureAwait(false);
            var actorById = actors.ToDictionary(row => row.Id);
            var plantById = plants.ToDictionary(row => row.Id);
            var assigned = links.Where(Live).Select(row => (row.IdPlant, row.IdActor)).ToHashSet();
            var rows = pairs
                .Where(row => RegistryGateway.IsVisible(row.Deleted) && row.IdPlant is not null && actorById.ContainsKey(row.IdActor) && plantById.ContainsKey(row.IdPlant.Value))
                .Select(row =>
                {
                    var plant = plantById[row.IdPlant!.Value];
                    var actor = actorById[row.IdActor];
                    return new UserActorPlantLink(
                        row.Id,
                        plant.Id,
                        plant.Code,
                        plant.Description,
                        actor.Code,
                        actor.Description,
                        assigned.Contains((plant.Id, actor.Id)));
                })
                .OrderBy(row => row.Plant, StringComparer.OrdinalIgnoreCase)
                .ThenBy(row => row.ActorCode, StringComparer.OrdinalIgnoreCase)
                .ToList();
            return new UserActorPlants(user.Id, rows);
        }, cancellationToken);

    public async Task ReplaceActorPlantsAsync(int id, IReadOnlyList<int> actorPlantIds, CancellationToken cancellationToken)
    {
        var stamp = gateway.Stamp();
        await gateway.ReadAsync(async (database, token) =>
        {
            var user = await RequireTrackedAsync(database, id, token).ConfigureAwait(false);
            var pairs = await database.AttoriStabilimenti.ToListAsync(token).ConfigureAwait(false);
            var allowed = pairs
                .Where(row => RegistryGateway.IsVisible(row.Deleted) && row.IdPlant is not null)
                .ToDictionary(row => row.Id);
            var missing = actorPlantIds.Where(pairId => !allowed.ContainsKey(pairId)).ToList();
            if (missing.Count > 0)
            {
                throw new RegistryConstraintException(
                    missing.Count == 1
                        ? "La coppia attore-stabilimento indicata non è in anagrafica."
                        : "Alcune coppie attore-stabilimento non sono in anagrafica.");
            }

            var desired = actorPlantIds
                .Select(pairId => allowed[pairId])
                .Select(pair => (PlantId: pair.IdPlant!.Value, pair.IdActor))
                .ToHashSet();
            var links = await database.UtentiStabilimentiAttori.Where(row => row.IdUser == user.Id).ToListAsync(token).ConfigureAwait(false);
            foreach (var pair in desired)
            {
                var current = links.Where(row => row.IdPlant == pair.PlantId && row.IdActor == pair.IdActor).ToList();
                if (current.Count == 0)
                {
                    var created = new MrcUtenteStabilimentoAttore
                    {
                        IdUser = user.Id,
                        UserLogin = user.UserId,
                        IdPlant = pair.PlantId,
                        IdActor = pair.IdActor,
                        Active = true,
                        Deleted = false,
                        Hidden = false,
                        IsSystem = false,
                        DateCreation = stamp.At,
                    };
                    RegistryGateway.TouchInsert(created, stamp);
                    database.UtentiStabilimentiAttori.Add(created);
                    continue;
                }

                Activate(current[0], user.UserId, stamp);
                foreach (var extra in current.Skip(1))
                {
                    Retire(extra, stamp);
                }
            }

            foreach (var link in links.Where(row => !desired.Contains((row.IdPlant, row.IdActor))))
            {
                if (link.Deleted == true && link.Active != true)
                {
                    continue;
                }

                Retire(link, stamp);
            }

            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task EnsureRulesAsync(CancellationToken cancellationToken)
    {
        var added = await gateway.ReadAsync(async (database, token) =>
        {
            var rows = await database.Regole.ToListAsync(token).ConfigureAwait(false);
            var ids = rows.Select(row => row.Id).ToHashSet();
            var created = false;
            var stamp = gateway.Stamp();
            foreach (var seed in Seeds)
            {
                if (ids.Contains(seed.Id))
                {
                    continue;
                }

                var row = new MrcRegola
                {
                    Id = seed.Id,
                    RuleKey = seed.Key,
                    ShortDesc = seed.Title,
                    Descrizione = seed.Description,
                    RuleType = seed.RuleType,
                    Active = true,
                };
                RegistryGateway.TouchInsert(row, stamp);
                database.Regole.Add(row);
                created = true;
            }

            return created;
        }, cancellationToken).ConfigureAwait(false);

        if (added)
        {
            await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private static void Sync<T>(
        DbSet<T> set,
        IReadOnlyList<T> existing,
        IReadOnlySet<int> desired,
        Func<T, int> targetId,
        Func<int, T> create,
        RegistryStamp stamp)
        where T : class, IUserAssignment
    {
        foreach (var id in desired)
        {
            var current = existing.Where(row => targetId(row) == id).ToList();
            if (current.Count == 0)
            {
                var created = create(id);
                created.Active = true;
                created.Deleted = false;
                created.Hidden = false;
                created.IsSystem = false;
                created.DateCreation = stamp.At;
                RegistryGateway.TouchInsert(created, stamp);
                set.Add(created);
                continue;
            }

            Activate(current[0], current[0].UserLogin, stamp);
            foreach (var extra in current.Skip(1))
            {
                Retire(extra, stamp);
            }
        }

        foreach (var row in existing.Where(row => !desired.Contains(targetId(row))))
        {
            if (row.Deleted == true && row.Active != true)
            {
                continue;
            }

            Retire(row, stamp);
        }
    }

    private static void Activate(IUserAssignment row, string login, RegistryStamp stamp)
    {
        row.UserLogin = login;
        row.Active = true;
        row.Deleted = false;
        RegistryGateway.TouchUpdate(row, stamp);
    }

    private static void Retire(IUserAssignment row, RegistryStamp stamp)
    {
        row.Active = false;
        row.Deleted = true;
        RegistryGateway.TouchUpdate(row, stamp);
    }

    private static async Task RemoveOwnedAsync<T>(DbSet<T> set, int userId, CancellationToken cancellationToken)
        where T : class, IUserAssignment
    {
        var rows = await set.Where(row => row.IdUser == userId).ToListAsync(cancellationToken).ConfigureAwait(false);
        set.RemoveRange(rows);
    }

    private static async Task<MrcUtente?> FindVisibleAsync(MercurioDbContext database, int id, CancellationToken cancellationToken)
    {
        var rows = await database.Utenti.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        return rows.FirstOrDefault(row => row.Id == id && RegistryGateway.IsVisible(row.Deleted));
    }

    private static async Task<MrcUtente> RequireVisibleAsync(MercurioDbContext database, int id, CancellationToken cancellationToken)
    {
        var user = await FindVisibleAsync(database, id, cancellationToken).ConfigureAwait(false);
        return user ?? throw NotFound();
    }

    private static async Task<MrcUtente> RequireTrackedAsync(MercurioDbContext database, int id, CancellationToken cancellationToken)
    {
        var rows = await database.Utenti.ToListAsync(cancellationToken).ConfigureAwait(false);
        return rows.FirstOrDefault(row => row.Id == id && RegistryGateway.IsVisible(row.Deleted)) ?? throw NotFound();
    }

    private static UserListItem ToListItem(MrcUtente user, IReadOnlyList<MrcRegola> rules, IReadOnlyList<MrcUtenteRegola> links)
    {
        var assigned = AssignedRuleIds(user, links);
        var titles = rules
            .Where(row => assigned.Contains(row.Id))
            .OrderBy(row => row.Id)
            .Select(row => row.ShortDesc)
            .ToList();
        return new UserListItem(
            user.Id,
            user.UserId,
            user.Username,
            user.Email,
            user.PasswordNeverExpires == true,
            user.Active == true,
            user.Active == true && user.DataLastUpdatePassword is null,
            assigned.OrderBy(ruleId => ruleId).ToList(),
            titles);
    }

    private static HashSet<int> AssignedRuleIds(MrcUtente user, IReadOnlyList<MrcUtenteRegola> links) =>
        links
            .Where(row => SameLogin(row.UserId, user.UserId) && row.Value != false)
            .Select(row => row.IdRule)
            .ToHashSet();

    private static IReadOnlyList<RuleListItem> MapRules(IReadOnlyList<MrcRegola> rules) =>
        rules
            .Where(row => row.Active == true)
            .OrderBy(row => row.Id)
            .Select(row => new RuleListItem(row.Id, row.RuleKey, row.ShortDesc, row.Descrizione))
            .ToList();

    private static void RejectMissing(IReadOnlyList<int> requested, IReadOnlySet<int> allowed, string one, string manyPrefix)
    {
        var missing = requested.Where(id => !allowed.Contains(id)).ToList();
        if (missing.Count == 0)
        {
            return;
        }

        throw new RegistryConstraintException(missing.Count == 1 ? one : manyPrefix + string.Join(", ", missing) + ".");
    }

    private static void EnsureMutable(MrcUtente user)
    {
        if (user.IsSystem == true)
        {
            throw new RegistryConstraintException("Questo utente è di sistema e non può essere modificato.");
        }
    }

    private static bool Live(IUserAssignment row) => RegistryGateway.IsVisible(row.Deleted) && row.Active != false;

    private static bool SameLogin(string stored, string requested) =>
        string.Equals(stored.Trim(), requested.Trim(), StringComparison.OrdinalIgnoreCase);

    private static RegistryNotFoundException NotFound() =>
        new("Utente non trovato", "Nessun utente corrisponde all'identificativo richiesto.");

    private sealed record RuleSeed(int Id, string Key, string Title, string Description, string RuleType);
}
