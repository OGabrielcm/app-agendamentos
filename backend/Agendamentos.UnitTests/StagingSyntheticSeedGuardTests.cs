using Agendamentos.Api.Seed;

namespace Agendamentos.UnitTests;

public sealed class StagingSyntheticSeedGuardTests
{
    private static readonly string[] ExplicitCommand =
        [StagingSyntheticSeedCommand.CommandName, StagingSyntheticSeedCommand.ConfirmationArgument];

    private static StagingSeedGuardContext AllowedContext() => new(
        "Staging", "true", StagingSyntheticSeedCommand.ExpectedProjectId,
        StagingSyntheticSeedCommand.ExpectedEnvironmentId,
        StagingSyntheticSeedCommand.ExpectedServiceId);

    [Theory]
    [InlineData("seed-staging")]
    [InlineData("validate-staging")]
    public void Allows_only_the_explicit_command_in_the_exact_staging_target(string command)
    {
        Assert.True(StagingSyntheticSeedCommand.IsAllowed(
            [command, StagingSyntheticSeedCommand.ConfirmationArgument], AllowedContext()));
    }

    [Theory]
    [InlineData("Production", "true", "project", "environment", "service")]
    [InlineData("Staging", "false", "project", "environment", "service")]
    [InlineData("Staging", "true", "wrong-project", "environment", "service")]
    [InlineData("Staging", "true", "project", "wrong-environment", "service")]
    [InlineData("Staging", "true", "project", "environment", "wrong-service")]
    public void Rejects_wrong_environment_or_railway_target(string environment, string enabled,
        string projectId, string environmentId, string serviceId)
    {
        var context = new StagingSeedGuardContext(environment, enabled,
            projectId == "project" ? StagingSyntheticSeedCommand.ExpectedProjectId : projectId,
            environmentId == "environment" ? StagingSyntheticSeedCommand.ExpectedEnvironmentId : environmentId,
            serviceId == "service" ? StagingSyntheticSeedCommand.ExpectedServiceId : serviceId);

        Assert.False(StagingSyntheticSeedCommand.IsAllowed(ExplicitCommand, context));
    }

    [Fact]
    public void Rejects_boot_and_command_invocation_without_the_confirmation_argument()
    {
        Assert.False(StagingSyntheticSeedCommand.IsAllowed([], AllowedContext()));
        Assert.False(StagingSyntheticSeedCommand.IsAllowed([StagingSyntheticSeedCommand.CommandName], AllowedContext()));
        Assert.False(StagingSyntheticSeedCommand.IsAllowed(["migrate", StagingSyntheticSeedCommand.ConfirmationArgument], AllowedContext()));
        Assert.False(StagingSyntheticSeedCommand.IsAllowed([StagingSyntheticSeedCommand.CommandName,
            StagingSyntheticSeedCommand.ConfirmationArgument, "extra"], AllowedContext()));
    }

    [Fact]
    public void Requires_ai_disabled_and_the_exact_pinned_railway_postgres_host()
    {
        const string connection = "Host=postgres.railway.internal;Database=synthetic";

        Assert.True(StagingSyntheticSeedCommand.IsDatabaseConfigurationSafe(connection,
            "postgres.railway.internal", "false"));
        Assert.False(StagingSyntheticSeedCommand.IsDatabaseConfigurationSafe(connection,
            "production-postgres.railway.internal", "false"));
        Assert.False(StagingSyntheticSeedCommand.IsDatabaseConfigurationSafe(connection,
            "postgres.railway.internal", "true"));
        Assert.False(StagingSyntheticSeedCommand.IsDatabaseConfigurationSafe(connection,
            "postgres.railway.internal", null));
        Assert.False(StagingSyntheticSeedCommand.IsDatabaseConfigurationSafe(
            "Host=production-postgres.railway.internal;Database=synthetic",
            "production-postgres.railway.internal", "false"));
    }
}
