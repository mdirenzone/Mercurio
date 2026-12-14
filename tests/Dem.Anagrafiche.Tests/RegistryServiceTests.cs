using System.Text.Json;
using Dem.Anagrafiche.ActorPlants;
using Dem.Anagrafiche.Actors;
using Dem.Anagrafiche.Companies;
using Dem.Anagrafiche.Plants;
using Dem.Anagrafiche.Registry;
using Dem.Infrastructure.Oracle;

namespace Dem.Anagrafiche.Tests;

public sealed class RegistryServiceTests
{
    [Fact]
    public async Task CreateCompany_TrimsCodeAndDescription()
    {
        var procedures = new RecordingCompanyProcedures();
        var service = new CompanyService(procedures);

        await service.CreateAsync(new CreateCompany("  C9  ", "  Prova  ", true), CancellationToken.None);

        Assert.Equal("C9", procedures.Created?.Code);
        Assert.Equal("Prova", procedures.Created?.Description);
        Assert.True(procedures.Created?.Active);
    }

    [Fact]
    public async Task CreateCompany_RejectsBlankFields()
    {
        var procedures = new RecordingCompanyProcedures();
        var service = new CompanyService(procedures);

        var exception = await Assert.ThrowsAsync<RegistryValidationException>(() =>
            service.CreateAsync(new CreateCompany("  ", "", true), CancellationToken.None));

        Assert.Contains("code", exception.Errors.Keys);
        Assert.Contains("description", exception.Errors.Keys);
        Assert.Null(procedures.Created);
    }

    [Fact]
    public async Task CreateActor_AllowsMissingCompany()
    {
        var procedures = new RecordingActorProcedures();
        var service = new ActorService(procedures);

        await service.CreateAsync(new CreateActor(" ", "A1", "Cliente", true), CancellationToken.None);

        Assert.Null(procedures.Created?.CompanyCode);
        Assert.Equal("A1", procedures.Created?.Code);
    }

    [Fact]
    public async Task CreatePlant_AllowsMissingCompany()
    {
        var procedures = new RecordingPlantProcedures();
        var service = new PlantService(procedures);

        await service.CreateAsync(
            new CreatePlant("  ", "AR", null, "Arezzo", true, null, null, null, null),
            CancellationToken.None);

        Assert.Null(procedures.Created?.CompanyCode);
        Assert.Equal("AR", procedures.Created?.Code);
    }

    [Fact]
    public async Task CreatePlant_AllowsSelfAsMaster()
    {
        var procedures = new RecordingPlantProcedures();
        var service = new PlantService(procedures);

        await service.CreateAsync(
            new CreatePlant("C001", "AR", " AR ", "Arezzo", true, null, null, null, null),
            CancellationToken.None);

        Assert.Equal("AR", procedures.Created?.MasterPlantCode);
    }

    [Fact]
    public async Task CreatePlant_DoesNotKeepBlankPasswordOrConnection()
    {
        var procedures = new RecordingPlantProcedures();
        var service = new PlantService(procedures);

        await service.CreateAsync(
            new CreatePlant(
                "C001",
                "AR",
                null,
                "Arezzo",
                true,
                new MailboxInput("rx@example.test", "mail.example.test", 993, "rx", "   "),
                null,
                "   ",
                "  "),
            CancellationToken.None);

        Assert.Null(procedures.Created?.InboundMail?.Password);
        Assert.Null(procedures.Created?.ConnectionParameters);
        Assert.Null(procedures.Created?.LocalQueuePath);
        Assert.Equal(993, procedures.Created?.InboundMail?.Port);
    }

    [Fact]
    public async Task ReplaceActorPlants_RejectsDuplicates()
    {
        var service = new ActorPlantService(new RecordingActorPlantProcedures());

        var exception = await Assert.ThrowsAsync<RegistryConstraintException>(() =>
            service.ReplaceAsync("A1", new UpdateActorPlants(["AR", "AR"]), CancellationToken.None));

        Assert.Contains("più di una volta", exception.Message);
    }

    [Fact]
    public void ProcedureNames_StayEmptyUntilTheContractArrives()
    {
        Assert.Null(ProcedureNames.Companies.List);
        Assert.Null(ProcedureNames.Companies.Create);
        Assert.Null(ProcedureNames.Companies.Update);
        Assert.Null(ProcedureNames.Plants.List);
        Assert.Null(ProcedureNames.Actors.List);
        Assert.Null(ProcedureNames.DocumentTypes.List);
        Assert.Null(ProcedureNames.ActorPlants.Get);
        Assert.Null(ProcedureNames.ActorPlants.Replace);
    }

    [Fact]
    public void PlantList_DoesNotExposeSecretStrings()
    {
        var secretProperties = typeof(PlantListItem)
            .GetProperties()
            .Concat(typeof(PlantDetail).GetProperties())
            .Concat(typeof(Mailbox).GetProperties())
            .Where(property => property.PropertyType == typeof(string))
            .Select(property => property.Name);

        Assert.DoesNotContain(secretProperties, name =>
            name.Contains("Password", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Connection", StringComparison.OrdinalIgnoreCase));

        var item = new PlantListItem(
            "C001",
            "AR",
            null,
            "Arezzo",
            true,
            new Mailbox("rx@example.test", "mail.example.test", 993, "rx"),
            null,
            true,
            false,
            true,
            null);

        var json = JsonSerializer.Serialize(item, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.DoesNotContain("Password=", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"hasInboundPassword\":true", json, StringComparison.Ordinal);
        Assert.Contains("\"hasConnection\":true", json, StringComparison.Ordinal);
    }

    private sealed class RecordingCompanyProcedures : ICompanyProcedures
    {
        public CreateCompany? Created { get; private set; }

        public Task<IReadOnlyList<Company>> ListAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Company>>([]);

        public Task<Company?> FindAsync(string code, CancellationToken cancellationToken) =>
            Task.FromResult<Company?>(null);

        public Task CreateAsync(CreateCompany command, CancellationToken cancellationToken)
        {
            Created = command;
            return Task.CompletedTask;
        }

        public Task UpdateAsync(string code, UpdateCompany command, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private sealed class RecordingActorProcedures : IActorProcedures
    {
        public CreateActor? Created { get; private set; }

        public Task<IReadOnlyList<Actor>> ListAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Actor>>([]);

        public Task<Actor?> FindAsync(string code, CancellationToken cancellationToken) =>
            Task.FromResult<Actor?>(null);

        public Task CreateAsync(CreateActor command, CancellationToken cancellationToken)
        {
            Created = command;
            return Task.CompletedTask;
        }

        public Task UpdateAsync(string code, UpdateActor command, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private sealed class RecordingPlantProcedures : IPlantProcedures
    {
        public CreatePlant? Created { get; private set; }

        public Task<IReadOnlyList<PlantListItem>> ListAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PlantListItem>>([]);

        public Task<PlantDetail?> FindAsync(string code, CancellationToken cancellationToken) =>
            Task.FromResult<PlantDetail?>(null);

        public Task<PlantConnectionProbe> TestConnectionAsync(string code, CancellationToken cancellationToken) =>
            Task.FromResult(new PlantConnectionProbe(false, "Nessuna connessione da provare."));

        public Task CreateAsync(CreatePlant command, CancellationToken cancellationToken)
        {
            Created = command;
            return Task.CompletedTask;
        }

        public Task UpdateAsync(string code, UpdatePlant command, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private sealed class RecordingActorPlantProcedures : IActorPlantProcedures
    {
        public Task<IReadOnlyList<ActorPlantIndexItem>> ListAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ActorPlantIndexItem>>([]);

        public Task<ActorPlantOverview> GetAsync(string actorCode, CancellationToken cancellationToken) =>
            Task.FromResult(new ActorPlantOverview(actorCode, []));

        public Task ReplaceAsync(string actorCode, IReadOnlyList<string> plantCodes, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }
}
