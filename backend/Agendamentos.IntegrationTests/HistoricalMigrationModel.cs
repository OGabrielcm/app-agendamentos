using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Agendamentos.IntegrationTests;

internal static class HistoricalMigrationModel
{
    public static IModel Target(AppDbContext db, string migrationId)
    {
        var migrations = db.GetService<IMigrationsAssembly>();
        return migrations.CreateMigration(migrations.Migrations[migrationId], db.Database.ProviderName!).TargetModel
            ?? throw new InvalidOperationException($"Migration {migrationId} has no target model.");
    }

    public static AppDbContext CreateContext(string connection, IModel model) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).UseModel(model).Options);
}
