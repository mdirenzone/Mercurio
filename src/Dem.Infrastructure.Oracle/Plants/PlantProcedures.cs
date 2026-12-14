using System.Globalization;
using Dem.Anagrafiche.Plants;
using Oracle.ManagedDataAccess.Client;
using Dem.Anagrafiche.Registry;
using Dem.Infrastructure.Oracle.Data;
using Dem.Infrastructure.Oracle.Registry;
using Microsoft.EntityFrameworkCore;

namespace Dem.Infrastructure.Oracle.Plants;

internal sealed class PlantProcedures(RegistryGateway gateway) : IPlantProcedures
{
    public Task<IReadOnlyList<PlantListItem>> ListAsync(CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            var companies = await database.Compagnie.AsNoTracking().ToDictionaryAsync(row => row.Id, token).ConfigureAwait(false);
            var loaded = await database.Stabilimenti.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var rows = loaded.Where(row => RegistryGateway.IsVisible(row.Deleted)).OrderBy(row => row.Code).ToList();
            return (IReadOnlyList<PlantListItem>)rows.Select(row => ToListItem(row, companies)).ToList();
        }, cancellationToken);

    public Task<PlantDetail?> FindAsync(string code, CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            var loaded = await database.Stabilimenti.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var row = loaded.FirstOrDefault(item => RegistryGateway.SameCode(item.Code, code) && RegistryGateway.IsVisible(item.Deleted));
            if (row is null)
            {
                return null;
            }

            var companyCode = "";
            if (row.IdCompany is int companyId)
            {
                companyCode = await database.Compagnie.AsNoTracking()
                    .Where(company => company.Id == companyId)
                    .Select(company => company.Code)
                    .FirstOrDefaultAsync(token)
                    .ConfigureAwait(false) ?? "";
            }

            return ToDetail(row, companyCode);
        }, cancellationToken);

    public async Task<PlantConnectionProbe> TestConnectionAsync(string code, CancellationToken cancellationToken)
    {
        var connectionString = await gateway.ReadAsync(async (database, token) =>
        {
            var loaded = await database.Stabilimenti.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var plant = loaded.FirstOrDefault(item => RegistryGateway.SameCode(item.Code, code) && RegistryGateway.IsVisible(item.Deleted));
            if (plant is null)
            {
                throw new RegistryNotFoundException("Stabilimento non trovato", "Nessuno stabilimento corrisponde al codice richiesto.");
            }

            return plant.OracleConnectionString;
        }, cancellationToken).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return new PlantConnectionProbe(false, "Nessuna connessione da provare.");
        }

        try
        {
            var builder = new OracleConnectionStringBuilder(connectionString)
            {
                ConnectionTimeout = 8,
            };
            await using var connection = new OracleConnection(builder.ConnectionString);
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            return new PlantConnectionProbe(true, "Connessione riuscita.");
        }
        catch (OracleException exception)
        {
            return new PlantConnectionProbe(false, $"Connessione non riuscita (ORA-{exception.Number}).");
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return new PlantConnectionProbe(false, "Stringa di connessione non valida.");
        }
    }

    public async Task CreateAsync(CreatePlant command, CancellationToken cancellationToken)
    {
        await gateway.ReadAsync(async (database, token) =>
        {
            var companyId = await ResolveCompanyIdAsync(database, command.CompanyCode, token).ConfigureAwait(false);
            var masterCode = await ResolveMasterAsync(database, command.MasterPlantCode, command.Code, token).ConfigureAwait(false);
            var codes = await database.Stabilimenti.AsNoTracking().Select(row => row.Code).ToListAsync(token).ConfigureAwait(false);
            RegistryGateway.EnsureCodeAvailable(codes, command.Code);
            var row = new MrcStabilimento
            {
                Code = command.Code,
                Description = command.Description,
                PlantMasterCode = masterCode,
                IdCompany = companyId,
                Active = command.Active,
                Deleted = false,
                Hidden = false,
                IsSystem = false,
                OracleConnectionString = command.ConnectionParameters,
                LocalXmlQueuePath = command.LocalQueuePath,
            };
            ApplyMail(row, command.InboundMail, command.OutboundMail, keepSecrets: false);
            RegistryGateway.TouchInsert(row, gateway.Stamp());
            database.Stabilimenti.Add(row);
            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task UpdateAsync(string code, UpdatePlant command, CancellationToken cancellationToken)
    {
        var row = await gateway.ReadAsync(async (database, token) =>
        {
            var plants = await database.Stabilimenti.ToListAsync(token).ConfigureAwait(false);
            var plant = plants.FirstOrDefault(item => RegistryGateway.SameCode(item.Code, code) && RegistryGateway.IsVisible(item.Deleted));
            if (plant is null)
            {
                return null;
            }

            var companyId = await ResolveCompanyIdAsync(database, command.CompanyCode, token).ConfigureAwait(false);
            var masterCode = await ResolveMasterAsync(database, command.MasterPlantCode, plant.Code, token).ConfigureAwait(false);
            RegistryGateway.EnsureMutable(plant.IsSystem);
            plant.Description = command.Description;
            plant.PlantMasterCode = masterCode;
            plant.IdCompany = companyId;
            plant.Active = command.Active;
            plant.LocalXmlQueuePath = command.LocalQueuePath;
            if (command.ConnectionParameters is not null)
            {
                plant.OracleConnectionString = command.ConnectionParameters;
            }

            ApplyMail(plant, command.InboundMail, command.OutboundMail, keepSecrets: true);
            RegistryGateway.TouchUpdate(plant, gateway.Stamp());
            return plant;
        }, cancellationToken).ConfigureAwait(false);

        if (row is null)
        {
            throw new RegistryNotFoundException("Stabilimento non trovato", "Nessuno stabilimento corrisponde al codice richiesto.");
        }

        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    private static PlantListItem ToListItem(MrcStabilimento row, IReadOnlyDictionary<int, MrcCompagnia> companies)
    {
        var companyCode = row.IdCompany is int id && companies.TryGetValue(id, out var company) ? company.Code : "";
        return new PlantListItem(
            companyCode,
            row.Code,
            ShownMaster(row.PlantMasterCode),
            row.Description,
            row.Active == true,
            ToMailbox(row.RxMail, row.RxMailServerPop, row.RxMailPort, row.RxMailUserId),
            ToMailbox(row.TxMail, row.TxMailServerPop, row.TxMailPort, row.TxMailUserId),
            HasSecret(row.RxMailPwd),
            HasSecret(row.TxMailPwd),
            HasSecret(row.OracleConnectionString),
            row.LocalXmlQueuePath);
    }

    private static PlantDetail ToDetail(MrcStabilimento row, string companyCode) =>
        new(
            companyCode,
            row.Code,
            ShownMaster(row.PlantMasterCode),
            row.Description,
            row.Active == true,
            ToMailbox(row.RxMail, row.RxMailServerPop, row.RxMailPort, row.RxMailUserId),
            ToMailbox(row.TxMail, row.TxMailServerPop, row.TxMailPort, row.TxMailUserId),
            HasSecret(row.RxMailPwd),
            HasSecret(row.TxMailPwd),
            HasSecret(row.OracleConnectionString),
            row.LocalXmlQueuePath);

    private static Mailbox? ToMailbox(string? address, string? server, string? port, string? user)
    {
        var parsedPort = ParsePort(port);
        if (address is null && server is null && parsedPort is null && user is null)
        {
            return null;
        }

        return new Mailbox(address, server, parsedPort, user);
    }

    private static void ApplyMail(MrcStabilimento row, MailboxInput? inbound, MailboxInput? outbound, bool keepSecrets)
    {
        ApplySide(
            inbound,
            keepSecrets,
            value => row.RxMail = value,
            value => row.RxMailServerPop = value,
            value => row.RxMailPort = value,
            value => row.RxMailUserId = value,
            value => row.RxMailPwd = value,
            row.RxMailPwd);
        ApplySide(
            outbound,
            keepSecrets,
            value => row.TxMail = value,
            value => row.TxMailServerPop = value,
            value => row.TxMailPort = value,
            value => row.TxMailUserId = value,
            value => row.TxMailPwd = value,
            row.TxMailPwd);
    }

    private static void ApplySide(
        MailboxInput? mail,
        bool keepSecrets,
        Action<string?> address,
        Action<string?> server,
        Action<string?> port,
        Action<string?> user,
        Action<string?> password,
        string? currentPassword)
    {
        address(mail?.Address);
        server(mail?.Server);
        port(mail?.Port?.ToString(CultureInfo.InvariantCulture));
        user(mail?.User);
        if (!keepSecrets || !string.IsNullOrEmpty(mail?.Password))
        {
            password(mail?.Password);
            return;
        }

        password(currentPassword);
    }

    private static async Task<int?> ResolveCompanyIdAsync(
        MercurioDbContext database,
        string? code,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        var companies = await database.Compagnie.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        var company = companies.FirstOrDefault(row => RegistryGateway.SameCode(row.Code, code) && RegistryGateway.IsVisible(row.Deleted));
        if (company is null)
        {
            throw new RegistryConstraintException(
                "L'azienda indicata non esiste. Scegli un'azienda presente in anagrafica oppure lascia il campo vuoto.");
        }

        return company.Id;
    }

    private static async Task<string?> ResolveMasterAsync(
        MercurioDbContext database,
        string? masterCode,
        string plantCode,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(masterCode))
        {
            return null;
        }

        if (RegistryGateway.SameCode(masterCode, plantCode))
        {
            return plantCode.Trim();
        }

        var plants = await database.Stabilimenti.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        var master = plants.FirstOrDefault(row => RegistryGateway.SameCode(row.Code, masterCode) && RegistryGateway.IsVisible(row.Deleted));
        if (master is null)
        {
            throw new RegistryConstraintException(
                "Lo stabilimento master indicato non esiste. Scegli uno stabilimento presente oppure lascia il campo vuoto.");
        }

        return master.Code;
    }

    private static int? ParsePort(string? value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var port) ? port : null;

    private static bool HasSecret(string? value) => !string.IsNullOrWhiteSpace(value);

    private static string? ShownMaster(string? master) =>
        string.IsNullOrWhiteSpace(master) ? null : master.Trim();
}
