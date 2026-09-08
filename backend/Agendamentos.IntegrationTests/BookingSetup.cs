using Agendamentos.Api.Entities;

namespace Agendamentos.IntegrationTests;

public sealed record BookingSetup(Cliente Customer, Servico Service, Prestador Provider, DateOnly Date)
{
    public object Input(string start = "08:00", Guid? provider = null) => new
    {
        clienteId = Customer.Id,
        servicoId = Service.Id,
        prestadorId = provider ?? (Service.RequerPrestador ? Provider.Id : (Guid?)null),
        data = Date,
        horaInicio = start
    };
    public string Hours => $"/api/servicos/{Service.Id}/horarios-disponiveis?data={Date:yyyy-MM-dd}" + (Service.RequerPrestador ? $"&prestadorId={Provider.Id}" : "");
    public static async Task<BookingSetup> Create(PostgresFixture fixture, bool requiresProvider = false, int duration = 30, string opening = "08:00")
    {
        var (customer, service, provider) = await fixture.SeedAsync();
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(14);
        await using var db = fixture.CreateContext();
        service.RequerPrestador = requiresProvider; service.DuracaoMinutos = duration;
        db.Servicos.Update(service);
        db.ServicoDisponibilidades.Add(new()
        {
            ServicoId = service.Id,
            DiaSemana = (DiaSemana)date.DayOfWeek,
            HorarioAbertura = TimeOnly.Parse(opening),
            HorarioFechamento = new(10, 0),
            Ativo = true
        });
        await db.SaveChangesAsync();
        return new(customer, service, provider, date);
    }
}
