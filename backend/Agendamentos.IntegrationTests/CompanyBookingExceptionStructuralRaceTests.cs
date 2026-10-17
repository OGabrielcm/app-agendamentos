using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Finance;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed partial class CompanyBookingExceptionCreationTests
{
    [Fact]
    public async Task EffectuationAndCustomerUnificationRaceUseSeparatePostgresConnectionsAndCommitOneOutcome()
    {
        var data = new ManualReceiptTestData(Fixture);
        var effectuationGate = new StructuralRaceCommandGate(sql =>
            sql.Contains("INSERT INTO \"AgendamentosContextuais\"", StringComparison.Ordinal), true);
        var mergeGate = new StructuralRaceCommandGate(sql =>
            sql.Contains("FROM \"ClientesContextuais\"", StringComparison.Ordinal) &&
            sql.Contains("FOR UPDATE", StringComparison.Ordinal));
        await using var api = data.Api(effectuationGate, mergeGate);
        using var scope = await data.Company(api);
        var proposal = await Create(scope, await Input(scope));
        await Accept(scope, proposal, true);
        var merge = await StructuralRaceMerge(scope);
        var mergePath = $"/api/v2/empresas/{scope.CompanyId}/clientes/revisoes/{merge.Review.Id}/confirmar-unificacao";

        effectuationGate.Enabled = true;
        var effectuationTask = scope.Professional.Client.PostAsJsonAsync(
            $"{Path(scope)}/propostas/{proposal.Id}/aceitar-profissional",
            new CompanyBookingExceptionCommandInput(Guid.NewGuid(), proposal.FactsDigest));
        Task<HttpResponseMessage>? mergeTask = null;
        Exception? barrierError = null;
        try
        {
            await effectuationGate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(20));
            mergeGate.Enabled = true;
            mergeTask = scope.Owner.Client.PostAsJsonAsync(mergePath, merge.Confirmation);
            await mergeGate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(20));
            Assert.NotNull(mergeGate.BackendProcessId);
            await StructuralRaceWaitForLockAsync(mergeGate.BackendProcessId.Value);
        }
        catch (Exception error)
        {
            barrierError = error;
        }
        finally
        {
            effectuationGate.Release.TrySetResult();
        }

        var effectuation = await effectuationTask.WaitAsync(TimeSpan.FromSeconds(30));
        var unification = mergeTask is null ? null : await mergeTask.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Null(barrierError);
        Assert.NotNull(unification);
        Assert.Equal(HttpStatusCode.OK, effectuation.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, unification!.StatusCode);
        Assert.Contains("UNIFICACAO_REVALIDAR", await unification.Content.ReadAsStringAsync());
        Assert.NotNull(effectuationGate.BackendProcessId);
        Assert.NotNull(mergeGate.BackendProcessId);
        Assert.NotEqual(effectuationGate.BackendProcessId, mergeGate.BackendProcessId);

        await using var verify = Fixture.CreateContext();
        var stored = await verify.CompanyBookingExceptionProposals.SingleAsync();
        Assert.Equal(CompanyBookingExceptionStatus.Effective, stored.Status);
        Assert.Equal(scope.CustomerId, stored.CustomerId);
        Assert.Equal(scope.CustomerId, stored.IdentityCustomerId);
        var booking = await verify.ContextBookings.SingleAsync();
        Assert.Equal(scope.CustomerId, booking.CustomerId);
        Assert.Equal(scope.CustomerId, booking.IdentityCustomerId);
        Assert.Single(await verify.Set<BookingFinancialSnapshot>().ToArrayAsync());
        Assert.Empty(await verify.CustomerIdentityMergeMembers.ToArrayAsync());
        Assert.Equal(CustomerDuplicateReviewStatus.Pending,
            await verify.CustomerDuplicateReviews.Select(x => x.Status).SingleAsync());
        Assert.Equal(4, await verify.CompanyBookingExceptionDecisions.CountAsync());
        Assert.Single(await verify.CompanyBookingExceptionDecisions.Where(x =>
            x.Kind == CompanyBookingExceptionDecisionKind.Effectivate).ToArrayAsync());
        Assert.Single(await verify.AuditEvents.Where(x => x.Action == "ExcecaoAgenda.Efetivada").ToArrayAsync());
        Assert.Single(await verify.AuditEvents.Where(x => x.Action == "AgendamentoEmpresa.Criado").ToArrayAsync());
        Assert.Empty(await verify.AuditEvents.Where(x => x.Action == "ClienteSemelhante.Unificado").ToArrayAsync());
    }

    [Fact]
    public async Task EffectuationAndApprovedExitRaceCommitExitAndRejectEffectuationWithoutPartialWrites()
    {
        var data = new ManualReceiptTestData(Fixture);
        var effectuationGate = new StructuralRaceCommandGate(sql =>
            sql.Contains("INSERT INTO \"AgendamentosContextuais\"", StringComparison.Ordinal), true);
        var exitGate = new StructuralRaceCommandGate(sql =>
            sql.Contains("UPDATE \"SolicitacoesSaidaVinculo\"", StringComparison.Ordinal));
        await using var api = data.Api(effectuationGate, exitGate);
        using var scope = await data.Company(api);
        var proposal = await Create(scope, await Input(scope));
        await Accept(scope, proposal, true);
        var exitPath = $"/api/v2/empresas/{scope.CompanyId}/saidas-vinculo";
        var requested = await scope.Professional.Client.PostAsJsonAsync($"{exitPath}/minha",
            new { desiredExitDate = scope.Date });
        Assert.Equal(HttpStatusCode.Created, requested.StatusCode);
        var exit = (await requested.Content.ReadFromJsonAsync<MembershipExitRequestDto>())!;
        var commandId = Guid.NewGuid();

        effectuationGate.Enabled = true;
        var effectuationTask = scope.Professional.Client.PostAsJsonAsync(
            $"{Path(scope)}/propostas/{proposal.Id}/aceitar-profissional",
            new CompanyBookingExceptionCommandInput(commandId, proposal.FactsDigest));
        Task<HttpResponseMessage>? approvalTask = null;
        HttpResponseMessage? approval = null;
        Exception? barrierError = null;
        try
        {
            await effectuationGate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(20));
            exitGate.Enabled = true;
            approvalTask = scope.Owner.Client.PostAsync($"{exitPath}/{exit.Id}/aprovar", null);
            await exitGate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(20));
            approval = await approvalTask.WaitAsync(TimeSpan.FromSeconds(30));
            Assert.Equal(HttpStatusCode.OK, approval.StatusCode);
        }
        catch (Exception error)
        {
            barrierError = error;
        }
        finally
        {
            effectuationGate.Release.TrySetResult();
        }

        var effectuation = await effectuationTask.WaitAsync(TimeSpan.FromSeconds(30));
        if (approval is null && approvalTask is not null)
            approval = await approvalTask.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Null(barrierError);
        Assert.NotNull(approval);
        Assert.Equal(HttpStatusCode.OK, approval.StatusCode);
        Assert.Equal("Approved", (await approval!.Content.ReadFromJsonAsync<MembershipExitRequestDto>())!.Status);
        Assert.Equal(HttpStatusCode.Conflict, effectuation.StatusCode);
        Assert.Contains("M2_CONCORRENCIA_REVALIDAR", await effectuation.Content.ReadAsStringAsync());
        Assert.NotNull(effectuationGate.BackendProcessId);
        Assert.NotNull(exitGate.BackendProcessId);
        Assert.NotEqual(effectuationGate.BackendProcessId, exitGate.BackendProcessId);

        await using var verify = Fixture.CreateContext();
        var stored = await verify.CompanyBookingExceptionProposals.SingleAsync();
        Assert.Equal(CompanyBookingExceptionStatus.AwaitingProfessional, stored.Status);
        Assert.Null(stored.BookingId);
        Assert.Equal(2, await verify.CompanyBookingExceptionDecisions.CountAsync());
        Assert.Empty(await verify.CompanyBookingExceptionDecisions.Where(x =>
            x.Kind == CompanyBookingExceptionDecisionKind.AcceptProfessional ||
            x.Kind == CompanyBookingExceptionDecisionKind.Effectivate).ToArrayAsync());
        Assert.Empty(await verify.ContextBookings.ToArrayAsync());
        Assert.Empty(await verify.Set<BookingFinancialSnapshot>().ToArrayAsync());
        Assert.Equal(MembershipExitStatus.Approved,
            await verify.MembershipExitRequests.Select(x => x.Status).SingleAsync());
        Assert.Single(await verify.AuditEvents.Where(x => x.Action == "VinculoEmpresa.SaidaAprovada").ToArrayAsync());
        Assert.Empty(await verify.AuditEvents.Where(x => x.Action == "ExcecaoAgenda.AceitaProfissional" ||
            x.Action == "ExcecaoAgenda.Efetivada" || x.Action == "AgendamentoEmpresa.Criado").ToArrayAsync());
    }

    [Fact]
    public async Task AcceptanceAndOwnerChangeRaceRejectsTheStaleOwnerAcceptanceWithoutPartialWrites()
    {
        var data = new ManualReceiptTestData(Fixture);
        var acceptanceGate = new StructuralRaceCommandGate(sql =>
            sql.Contains("FROM \"Empresas\"", StringComparison.Ordinal) &&
            sql.Contains("FOR SHARE", StringComparison.Ordinal), true);
        await using var api = data.Api(acceptanceGate);
        using var scope = await data.Company(api);
        var proposal = await Create(scope, await Input(scope));
        var commandId = Guid.NewGuid();

        acceptanceGate.Enabled = true;
        var acceptanceTask = scope.Owner.Client.PostAsJsonAsync(
            $"{Path(scope)}/propostas/{proposal.Id}/aceitar-empresa",
            new CompanyBookingExceptionCommandInput(commandId, proposal.FactsDigest));
        var ownerChangeBackendProcessId = 0;
        Exception? barrierError = null;
        try
        {
            await acceptanceGate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(20));
            await using var ownerChange = Fixture.CreateContext();
            await ownerChange.Database.OpenConnectionAsync();
            ownerChangeBackendProcessId = Assert.IsType<NpgsqlConnection>(ownerChange.Database.GetDbConnection()).ProcessID;
            Assert.Equal(1, await ownerChange.Empresas.Where(x => x.Id == scope.CompanyId)
                .ExecuteUpdateAsync(set => set.SetProperty(x => x.ProprietarioId, scope.Professional.Id)));
        }
        catch (Exception error)
        {
            barrierError = error;
        }
        finally
        {
            acceptanceGate.Release.TrySetResult();
        }

        var acceptance = await acceptanceTask.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Null(barrierError);
        Assert.Equal(HttpStatusCode.Conflict, acceptance.StatusCode);
        Assert.Contains("M2_CONCORRENCIA_REVALIDAR", await acceptance.Content.ReadAsStringAsync());
        Assert.NotNull(acceptanceGate.BackendProcessId);
        Assert.NotEqual(acceptanceGate.BackendProcessId, ownerChangeBackendProcessId);

        await using var verify = Fixture.CreateContext();
        var stored = await verify.CompanyBookingExceptionProposals.SingleAsync();
        Assert.Equal(scope.Professional.Id, await verify.Empresas.Where(x => x.Id == scope.CompanyId)
            .Select(x => x.ProprietarioId).SingleAsync());
        Assert.Equal(CompanyBookingExceptionStatus.AwaitingBoth, stored.Status);
        Assert.Null(stored.OwnerAcceptedAtUtc);
        Assert.Null(stored.BookingId);
        Assert.Single(await verify.CompanyBookingExceptionDecisions.ToArrayAsync());
        Assert.Empty(await verify.CompanyBookingExceptionDecisions.Where(x => x.CommandId == commandId).ToArrayAsync());
        Assert.Empty(await verify.ContextBookings.ToArrayAsync());
        Assert.Empty(await verify.Set<BookingFinancialSnapshot>().ToArrayAsync());
        Assert.Empty(await verify.AuditEvents.Where(x => x.Action == "ExcecaoAgenda.AceitaEmpresa" ||
            x.Action == "ExcecaoAgenda.Efetivada" || x.Action == "AgendamentoEmpresa.Criado").ToArrayAsync());
    }

    private static async Task<(CustomerDuplicateReviewItem Review, CustomerMergeConfirmationInput Confirmation)>
        StructuralRaceMerge(ManualReceiptTestData.Scope scope)
    {
        var customersPath = $"/api/v2/empresas/{scope.CompanyId}/clientes";
        var created = await scope.Owner.Client.PostAsJsonAsync(customersPath, new
        {
            name = "Cadastro alternativo estrutural",
            email = "receipt-private@example.test",
            mobile = "11987654321"
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var reviewsPath = $"{customersPath}/revisoes";
        var review = Assert.Single((await scope.Owner.Client.GetFromJsonAsync<CustomerDuplicateReviewPage>(reviewsPath))!.Items);
        var survivorId = review.FirstCustomer.Id == scope.CustomerId ? review.SecondCustomer.Id : review.FirstCustomer.Id;
        var fields = new CustomerMergeFieldSources(survivorId, survivorId, survivorId, survivorId);
        var previewInput = new CustomerMergePreviewInput(review.ReviewFingerprint, survivorId, fields);
        var previewResponse = await scope.Owner.Client.PostAsJsonAsync(
            $"{reviewsPath}/{review.Id}/previa-unificacao", previewInput);
        Assert.Equal(HttpStatusCode.OK, previewResponse.StatusCode);
        var preview = (await previewResponse.Content.ReadFromJsonAsync<CustomerMergePreview>())!;
        Assert.Equal(scope.CustomerId, preview.SourceCustomerId);
        Assert.Empty(preview.Conflicts);
        return (review, new CustomerMergeConfirmationInput(preview.ReviewFingerprint,
            preview.PreviewDigest, survivorId, fields));
    }

    private async Task StructuralRaceWaitForLockAsync(int backendProcessId)
    {
        var deadline = DateTime.UtcNow.AddSeconds(20);
        await using var db = Fixture.CreateContext();
        await db.Database.OpenConnectionAsync();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = """
            SELECT EXISTS (
                SELECT 1 FROM pg_stat_activity
                WHERE pid = @pid AND wait_event_type = 'Lock' AND state = 'active')
            """;
        var parameter = command.CreateParameter();
        parameter.ParameterName = "pid";
        parameter.Value = backendProcessId;
        command.Parameters.Add(parameter);
        while (DateTime.UtcNow < deadline)
        {
            if ((bool)(await command.ExecuteScalarAsync())!) return;
            await Task.Delay(TimeSpan.FromMilliseconds(25));
        }
        throw new TimeoutException($"PostgreSQL backend {backendProcessId} did not report a lock wait.");
    }

    private sealed class StructuralRaceCommandGate(Func<string, bool> matches, bool pause = false) : DbCommandInterceptor
    {
        private int entered;
        public bool Enabled { get; set; }
        public int? BackendProcessId { get; private set; }
        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private async ValueTask GateAsync(DbCommand command, CancellationToken cancellationToken)
        {
            if (!Enabled || !matches(command.CommandText) || Interlocked.Exchange(ref entered, 1) != 0) return;
            BackendProcessId = Assert.IsType<NpgsqlConnection>(command.Connection).ProcessID;
            Reached.TrySetResult();
            if (pause) await Release.Task.WaitAsync(TimeSpan.FromSeconds(45), cancellationToken);
        }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            await GateAsync(command, cancellationToken);
            return result;
        }

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            await GateAsync(command, cancellationToken);
            return result;
        }

        public override async ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
        {
            await GateAsync(command, cancellationToken);
            return result;
        }
    }
}
