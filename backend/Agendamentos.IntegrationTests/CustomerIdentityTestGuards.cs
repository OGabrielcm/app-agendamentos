using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.IntegrationTests;

internal static class CustomerIdentityTestGuards
{
    public static async Task SetBookingGuardsAsync(AppDbContext db, bool enabled)
    {
        var originGuardExists = await db.Database.SqlQueryRaw<bool>("SELECT EXISTS (SELECT 1 FROM pg_trigger WHERE tgname = 'CT_M2_BookingOrigin') AS \"Value\"").SingleAsync();
        if (originGuardExists)
        {
            if (enabled)
                await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"AgendamentosContextuais\" ENABLE TRIGGER \"CT_M2_BookingOrigin\"");
            else
                await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"AgendamentosContextuais\" DISABLE TRIGGER \"CT_M2_BookingOrigin\"");
        }
        if (enabled)
        {
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"AgendamentosContextuais\" ENABLE TRIGGER \"TR_AgendamentosContextuais_HistoricalCustomer\"");
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"AgendamentosContextuais\" ENABLE TRIGGER \"CT_AgendamentosContextuais_IdentityProjection\"");
        }
        else
        {
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"AgendamentosContextuais\" DISABLE TRIGGER \"TR_AgendamentosContextuais_HistoricalCustomer\"");
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"AgendamentosContextuais\" DISABLE TRIGGER \"CT_AgendamentosContextuais_IdentityProjection\"");
        }
    }

    public static async Task SetProposalGuardsAsync(AppDbContext db, bool enabled)
    {
        if (enabled)
        {
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"PropostasMudancaAtendimento\" ENABLE TRIGGER \"TR_PropostasMudancaAtendimento_HistoricalCustomer\"");
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"PropostasMudancaAtendimento\" ENABLE TRIGGER \"CT_PropostasMudancaAtendimento_IdentityProjection\"");
        }
        else
        {
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"PropostasMudancaAtendimento\" DISABLE TRIGGER \"TR_PropostasMudancaAtendimento_HistoricalCustomer\"");
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"PropostasMudancaAtendimento\" DISABLE TRIGGER \"CT_PropostasMudancaAtendimento_IdentityProjection\"");
        }
    }

    public static async Task SetReviewGuardsAsync(AppDbContext db, bool enabled)
    {
        if (enabled)
        {
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"RevisoesClientesSemelhantes\" ENABLE TRIGGER \"TR_CustomerDuplicateReview_Immutable\"");
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"RevisoesClientesSemelhantes\" ENABLE TRIGGER \"CT_RevisoesClientesSemelhantes_IdentityMembers\"");
        }
        else
        {
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"RevisoesClientesSemelhantes\" DISABLE TRIGGER \"TR_CustomerDuplicateReview_Immutable\"");
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"RevisoesClientesSemelhantes\" DISABLE TRIGGER \"CT_RevisoesClientesSemelhantes_IdentityMembers\"");
        }
    }

}
