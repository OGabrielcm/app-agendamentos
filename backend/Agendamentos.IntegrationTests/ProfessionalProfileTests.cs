using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class ProfessionalProfileTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private const string ProfilePath = "/api/v2/minha-conta/perfil";

    [Fact]
    public async Task ProfileIsOwnedAndValidated()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var owner = await ManualReceiptTestData.User(api);
        using var other = await ManualReceiptTestData.User(api);

        var initial = (await owner.Client.GetFromJsonAsync<ProfessionalProfileDto>(ProfilePath))!;
        Assert.Equal(owner.Email, initial.Email);
        Assert.Null(initial.WhatsApp);
        Assert.Null(initial.Profession);

        foreach (var invalid in new[]
        {
            new UpdateProfessionalProfileInput("  ", null, null),
            new UpdateProfessionalProfileInput(new string('a', 151), null, null),
            new UpdateProfessionalProfileInput("Marina", "123456789", null),
            new UpdateProfessionalProfileInput("Marina", "12345678901234", null),
            new UpdateProfessionalProfileInput("Marina", null, new string('b', 61))
        })
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.Client.PutAsJsonAsync(ProfilePath, invalid)).StatusCode);

        var saved = await owner.Client.PutAsJsonAsync(ProfilePath,
            new UpdateProfessionalProfileInput("  Marina Costa  ", "(85) 99999-1234", "  Cabeleireira  "));
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.True(saved.Headers.CacheControl?.NoStore);
        Assert.Equal(new ProfessionalProfileDto("Marina Costa", owner.Email, "85999991234", "Cabeleireira"),
            await saved.Content.ReadFromJsonAsync<ProfessionalProfileDto>());
        Assert.Equal("Marina Costa", (await owner.Client.GetFromJsonAsync<ProfessionalProfileDto>(ProfilePath))!.Nome);

        var otherProfile = (await other.Client.GetFromJsonAsync<ProfessionalProfileDto>(ProfilePath))!;
        Assert.Null(otherProfile.Profession);
        Assert.NotEqual("Marina Costa", otherProfile.Nome);

        var cleared = (await (await owner.Client.PutAsJsonAsync(ProfilePath,
            new UpdateProfessionalProfileInput("Marina Costa", "", " "))).Content.ReadFromJsonAsync<ProfessionalProfileDto>())!;
        Assert.Null(cleared.WhatsApp);
        Assert.Null(cleared.Profession);

        await using var db = Fixture.CreateContext();
        Assert.Null(await db.Set<ProfessionalProfile>().Where(x => x.UserId == owner.Id)
            .Select(x => x.Profession).SingleAsync());
        Assert.Null(await db.Users.Where(x => x.Id == owner.Id).Select(x => x.PhoneNumber).SingleAsync());
        Assert.Empty(await db.AuditEvents.Where(x => x.Action.StartsWith("Perfil")).ToArrayAsync());
    }

    [Fact]
    public async Task MigrationRollbackIsRefusedWhileAProfessionIsStored()
    {
        const string previous = "20261021154519_AddWorkingHoursTimeBlocksAndBookingStatusDates";
        const string migration = "20261023143750_AddProfessionalProfiles";
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(migration);
        Assert.False(db.Database.HasPendingModelChanges());
        var user = new Usuario { Id = Guid.NewGuid(), Nome = "Perfil QA", UserName = "perfil@example.test", Email = "perfil@example.test" };
        await using (var historical = HistoricalMigrationModel.CreateContext(connection,
            HistoricalMigrationModel.Target(db, migration)))
        {
            HistoricalMigrationModel.AddRow(historical, typeof(Usuario).FullName!, user);
            HistoricalMigrationModel.AddRow(historical, typeof(ProfessionalProfile).FullName!,
                new ProfessionalProfile { UserId = user.Id, Profession = "Manicure", UpdatedAtUtc = DateTime.UtcNow });
            await historical.SaveChangesAsync();
        }
        var error = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync(previous));
        Assert.Contains("profissão", error.MessageText);
        Assert.Contains(migration, await db.Database.GetAppliedMigrationsAsync());
        await db.Set<ProfessionalProfile>().ExecuteDeleteAsync();
        await migrator.MigrateAsync(previous);
        Assert.DoesNotContain(migration, await db.Database.GetAppliedMigrationsAsync());
        await migrator.MigrateAsync();
        Assert.False(db.Database.HasPendingModelChanges());
    }
}
