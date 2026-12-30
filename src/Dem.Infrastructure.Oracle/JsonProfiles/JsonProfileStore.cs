using System.Linq.Expressions;
using Dem.Anagrafiche.JsonProfiles;
using Dem.Anagrafiche.Registry;
using Dem.Infrastructure.Oracle.Data;
using Dem.Infrastructure.Oracle.Registry;
using Microsoft.EntityFrameworkCore;

namespace Dem.Infrastructure.Oracle.JsonProfiles;

internal sealed class JsonProfileStore(RegistryGateway gateway) : IJsonProfileStore
{
    // Senza il documento: negli elenchi non serve e può essere grande.
    private static readonly Expression<Func<MrcJsonVersione, JsonProfileVersion>> ToVersion = row => new JsonProfileVersion(
        row.Version,
        row.Status,
        row.ContractId,
        row.ContractSchema,
        row.Note,
        row.Fingerprint,
        row.Seq ?? 0,
        row.DataIns,
        row.UserIns,
        row.DataUpd,
        row.UserUpd,
        row.ActivatedAt,
        row.ActivatedBy);

    private static readonly Func<MrcJsonVersione, JsonProfileVersion> VersionOf = ToVersion.Compile();

    public Task<IReadOnlyList<JsonProfileSummary>> ListAsync(CancellationToken cancellationToken) =>
        gateway.QueryAsync<IReadOnlyList<JsonProfileSummary>>(
            async (database, token) =>
            {
                var profiles = await Profiles(database).ToListAsync(token).ConfigureAwait(false);
                var versions = await database.JsonVersioni.AsNoTracking()
                    .Where(row => row.Status != JsonVersionState.Archived)
                    .Select(row => new { row.ProfileId, row.Version, row.Status, At = row.DataUpd ?? row.DataIns })
                    .ToListAsync(token).ConfigureAwait(false);
                var byProfile = versions.ToLookup(row => row.ProfileId);
                return [.. profiles
                    .Select(item => new JsonProfileSummary(
                        item.Profile.Id,
                        item.Profile.Name,
                        item.Profile.DeliveryTypeId,
                        item.Profile.SchemaId,
                        item.Schema,
                        item.Profile.Active != false,
                        byProfile[item.Profile.Id].FirstOrDefault(row => row.Status == JsonVersionState.Active)?.Version,
                        byProfile[item.Profile.Id].FirstOrDefault(row => row.Status == JsonVersionState.Draft)?.Version,
                        byProfile[item.Profile.Id].Select(row => row.At).Append(item.Profile.DataUpd ?? item.Profile.DataIns).Max()))
                    .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)];
            },
            cancellationToken);

    public Task<JsonProfileDetail?> FindAsync(int id, CancellationToken cancellationToken) =>
        gateway.QueryAsync(
            async (database, token) =>
            {
                var item = await Profiles(database).FirstOrDefaultAsync(row => row.Profile.Id == id, token).ConfigureAwait(false);
                if (item is null)
                {
                    return null;
                }

                var versions = await database.JsonVersioni.AsNoTracking()
                    .Where(row => row.ProfileId == id)
                    .OrderByDescending(row => row.Version)
                    .Select(ToVersion)
                    .ToListAsync(token).ConfigureAwait(false);
                return new JsonProfileDetail(id, item.Profile.Name, item.Profile.DeliveryTypeId, item.Profile.SchemaId, item.Schema, item.Profile.Note, item.Profile.Active != false, item.Profile.Seq ?? 0, versions);
            },
            cancellationToken);

    public Task<JsonStoredVersion?> FindVersionAsync(int id, int number, CancellationToken cancellationToken) =>
        gateway.QueryAsync(
            async (database, token) =>
            {
                // Una sola lettura: documento e revisione devono appartenere allo stesso salvataggio.
                var row = await database.JsonVersioni.AsNoTracking()
                    .FirstOrDefaultAsync(item => item.ProfileId == id && item.Version == number, token).ConfigureAwait(false);
                return row is null ? null : new JsonStoredVersion(VersionOf(row), row.Document);
            },
            cancellationToken);

    public Task<IReadOnlyList<JsonActiveProfile>> ActiveAsync(int direction, int limit, CancellationToken cancellationToken) =>
        gateway.QueryAsync<IReadOnlyList<JsonActiveProfile>>(
            async (database, token) => await (
                from version in database.JsonVersioni.AsNoTracking()
                where version.Status == JsonVersionState.Active
                join profile in database.JsonProfili on version.ProfileId equals profile.Id
                where profile.Deleted != true && profile.DeliveryTypeId == direction
                orderby version.ActivatedAt descending
                select new JsonActiveProfile(profile.Id, profile.Name, version.Document))
                .Take(limit).ToListAsync(token).ConfigureAwait(false),
            cancellationToken);

    public Task<IReadOnlyList<JsonFlowUse>> FlowsUsingAsync(int schemaId, CancellationToken cancellationToken) =>
        gateway.QueryAsync<IReadOnlyList<JsonFlowUse>>(
            async (database, token) => await (
                from data in database.DatiFlusso.AsNoTracking()
                where data.SchemaId == schemaId && data.Deleted != true
                join flow in database.Flussi on data.FlowId equals (int?)flow.Id
                where flow.Deleted != true
                orderby flow.Id, data.Progressive
                select new JsonFlowUse(flow.Id, flow.Description, flow.Active != false, data.Description, data.SourcePath, data.KeyFile, data.FileAppend == 3))
                .ToListAsync(token).ConfigureAwait(false),
            cancellationToken);

    public Task<bool> SchemaExistsAsync(int schemaId, CancellationToken cancellationToken) =>
        gateway.QueryAsync(
            async (database, token) => await database.Schemi.AsNoTracking().CountAsync(row => row.Id == schemaId && row.Deleted != true, token).ConfigureAwait(false) > 0,
            cancellationToken);

    public Task<int> CreateAsync(JsonProfileHeader header, JsonDraftContent draft, CancellationToken cancellationToken) =>
        gateway.TransactionAsync(
            async (database, token) =>
            {
                var stamp = gateway.Stamp();
                var profile = new MrcJsonProfilo { DeliveryTypeId = header.Direction, Active = true, Deleted = false, Hidden = false, IsSystem = false };
                Apply(profile, header);
                RegistryGateway.TouchInsert(profile, stamp);
                database.JsonProfili.Add(profile);
                // L'id nasce con l'inserimento e serve alla versione.
                await gateway.SaveAsync(token).ConfigureAwait(false);
                database.JsonVersioni.Add(NewDraft(profile.Id, 1, draft, stamp));
                await gateway.SaveAsync(token).ConfigureAwait(false);
                return profile.Id;
            },
            cancellationToken);

    public Task UpdateAsync(int id, JsonProfileHeader header, long revision, CancellationToken cancellationToken) =>
        gateway.TransactionAsync(
            async (database, token) =>
            {
                var profile = await TrackAsync(database, id, token).ConfigureAwait(false);
                EnsureRevision(profile, revision);
                Apply(profile, header);
                RegistryGateway.TouchUpdate(profile, gateway.Stamp());
                return 0;
            },
            cancellationToken);

    public Task AddDraftAsync(int id, JsonDraftContent draft, CancellationToken cancellationToken) =>
        gateway.TransactionAsync(
            async (database, token) =>
            {
                _ = await TrackAsync(database, id, token).ConfigureAwait(false);
                // Due bozze contemporanee si fermano sull'indice univoco, non qui.
                var last = await database.JsonVersioni.Where(row => row.ProfileId == id).MaxAsync(row => (int?)row.Version, token).ConfigureAwait(false);
                database.JsonVersioni.Add(NewDraft(id, (last ?? 0) + 1, draft, gateway.Stamp()));
                return 0;
            },
            cancellationToken);

    public Task UpdateDraftAsync(int id, JsonDraftContent draft, long revision, CancellationToken cancellationToken) =>
        gateway.TransactionAsync(
            async (database, token) =>
            {
                var row = await TrackDraftAsync(database, id, revision, token).ConfigureAwait(false);
                Apply(row, draft);
                RegistryGateway.TouchUpdate(row, gateway.Stamp());
                return 0;
            },
            cancellationToken);

    public Task DeleteDraftAsync(int id, long revision, CancellationToken cancellationToken) =>
        gateway.TransactionAsync(
            async (database, token) =>
            {
                database.JsonVersioni.Remove(await TrackDraftAsync(database, id, revision, token).ConfigureAwait(false));
                return 0;
            },
            cancellationToken);

    public Task ActivateDraftAsync(int id, long revision, CancellationToken cancellationToken) =>
        gateway.TransactionAsync(
            async (database, token) =>
            {
                _ = await TrackAsync(database, id, token).ConfigureAwait(false);
                var draft = await TrackDraftAsync(database, id, revision, token).ConfigureAwait(false);
                var stamp = gateway.Stamp();
                var active = await database.JsonVersioni.FirstOrDefaultAsync(row => row.ProfileId == id && row.Status == JsonVersionState.Active, token).ConfigureAwait(false);
                if (active is not null)
                {
                    active.Status = JsonVersionState.Archived;
                    RegistryGateway.TouchUpdate(active, stamp);
                    // Prima si libera il posto: l'indice univoco ammette una sola versione attiva anche dentro la transazione.
                    await gateway.SaveAsync(token).ConfigureAwait(false);
                }

                draft.Status = JsonVersionState.Active;
                draft.ActivatedAt = stamp.At;
                draft.ActivatedBy = stamp.UserName;
                RegistryGateway.TouchUpdate(draft, stamp);
                return 0;
            },
            cancellationToken);

    public Task SetEnabledAsync(int id, bool enabled, CancellationToken cancellationToken) =>
        gateway.TransactionAsync(
            async (database, token) =>
            {
                var profile = await TrackAsync(database, id, token).ConfigureAwait(false);
                RegistryGateway.EnsureMutable(profile.IsSystem);
                profile.Active = enabled;
                RegistryGateway.TouchUpdate(profile, gateway.Stamp());
                return 0;
            },
            cancellationToken);

    public Task DeleteAsync(int id, CancellationToken cancellationToken) =>
        gateway.TransactionAsync(
            async (database, token) =>
            {
                var profile = await TrackAsync(database, id, token).ConfigureAwait(false);
                RegistryGateway.EnsureMutable(profile.IsSystem);
                profile.Deleted = true;
                RegistryGateway.TouchUpdate(profile, gateway.Stamp());
                return 0;
            },
            cancellationToken);

    internal static IQueryable<ProfileRow> Profiles(MercurioDbContext database) =>
        from profile in database.JsonProfili.AsNoTracking()
        where profile.Deleted != true
        join schema in database.Schemi on profile.SchemaId equals (int?)schema.Id into schemas
        from schema in schemas.DefaultIfEmpty()
        select new ProfileRow { Profile = profile, Schema = schema.Description };

    private static MrcJsonVersione NewDraft(int profileId, int number, JsonDraftContent draft, RegistryStamp stamp)
    {
        var row = new MrcJsonVersione { ProfileId = profileId, Version = number, Status = JsonVersionState.Draft };
        Apply(row, draft);
        RegistryGateway.TouchInsert(row, stamp);
        return row;
    }

    private static void Apply(MrcJsonVersione row, JsonDraftContent draft)
    {
        row.Document = draft.Document;
        row.Fingerprint = draft.Fingerprint;
        row.ContractId = draft.ContractId;
        row.ContractSchema = draft.ContractSchema;
        row.Note = draft.Note;
    }

    // La direzione non si cambia: le versioni esistenti non avrebbero più senso.
    private static void Apply(MrcJsonProfilo row, JsonProfileHeader header)
    {
        row.Name = header.Name;
        row.SchemaId = header.SchemaId;
        row.Note = header.Note;
    }

    private static async Task<MrcJsonProfilo> TrackAsync(MercurioDbContext database, int id, CancellationToken cancellationToken) =>
        await database.JsonProfili.FirstOrDefaultAsync(row => row.Id == id && row.Deleted != true, cancellationToken).ConfigureAwait(false)
        ?? throw new RegistryNotFoundException("Profilo non trovato", "Nessun profilo JSON corrisponde all'id richiesto.");

    private static async Task<MrcJsonVersione> TrackDraftAsync(MercurioDbContext database, int id, long revision, CancellationToken cancellationToken)
    {
        var row = await database.JsonVersioni.FirstOrDefaultAsync(item => item.ProfileId == id && item.Status == JsonVersionState.Draft, cancellationToken).ConfigureAwait(false)
            ?? throw JsonStoreSession.Changed();
        EnsureRevision(row, revision);
        return row;
    }

    private static void EnsureRevision(IMrcAudit row, long revision)
    {
        if ((row.Seq ?? 0) != revision)
        {
            throw JsonStoreSession.Changed();
        }
    }

    internal sealed class ProfileRow
    {
        public required MrcJsonProfilo Profile { get; init; }

        public string? Schema { get; init; }
    }
}
