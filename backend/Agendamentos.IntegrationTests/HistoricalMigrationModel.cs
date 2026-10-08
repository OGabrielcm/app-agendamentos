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

    public static void AddRow(AppDbContext db, string entityName, object source)
    {
        var entityType = db.Model.FindEntityType(entityName)
            ?? throw new InvalidOperationException($"Migration model does not contain {entityName}.");
        var row = new Dictionary<string, object>();
        foreach (var property in entityType.GetProperties())
        {
            if (property.ValueGenerated == ValueGenerated.OnAddOrUpdate) continue;
            var sourceProperty = source.GetType().GetProperty(property.Name);
            if (sourceProperty is null)
            {
                if (property.IsNullable || property.ValueGenerated != ValueGenerated.Never) continue;
                throw new InvalidOperationException($"Historical row source does not contain {entityName}.{property.Name}.");
            }

            var value = sourceProperty.GetValue(source);
            if (value is Enum enumValue)
                value = property.ClrType == typeof(string)
                    ? enumValue.ToString()
                    : Convert.ChangeType(enumValue, property.ClrType);
            row[property.Name] = value!;
        }
        db.Set<Dictionary<string, object>>(entityName).Add(row);
    }
}
