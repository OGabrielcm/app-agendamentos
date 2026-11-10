using Agendamentos.Api.Mcp;

namespace Agendamentos.UnitTests;

public sealed class LocalKeywordRouterTests
{
    private static readonly DateOnly Today = new(2026, 10, 27);

    private static async Task<AssistantRoute?> Route(string message) =>
        await new LocalKeywordRouter().RouteAsync(message, Today, [], CancellationToken.None);

    [Theory]
    [InlineData("Como foi meu balanço nos últimos 3 meses?", "2026-08-01", "2026-10-27")]
    [InlineData("quanto eu recebi no mês passado", "2026-09-01", "2026-09-30")]
    [InlineData("resultado deste mês", "2026-10-01", "2026-10-27")]
    [InlineData("meu financeiro", "2026-10-01", "2026-10-27")]
    [InlineData("balanço dos últimos 24 meses", "2024-11-01", "2026-10-27")]
    public async Task Finance_questions_route_to_the_summary_with_the_period(string message, string from, string to)
    {
        var route = await Route(message);
        Assert.Equal("resumo_financeiro", route!.Tool);
        Assert.Equal(from, route.Arguments["de"]!.GetValue<string>());
        Assert.Equal(to, route.Arguments["ate"]!.GetValue<string>());
    }

    [Fact]
    public async Task Loyal_customers_default_to_three_months()
    {
        var route = await Route("Quem são meus clientes mais assíduos?");
        Assert.Equal("clientes_assiduos", route!.Tool);
        Assert.Equal("2026-08-01", route.Arguments["de"]!.GetValue<string>());
    }

    [Fact]
    public async Task Booking_requests_extract_service_customer_date_and_time()
    {
        var route = await Route("Marcar corte para Ana Souza amanhã às 14:30");
        Assert.Equal("criar_atendimento", route!.Tool);
        Assert.Equal("corte", route.Arguments["servico"]!.GetValue<string>());
        Assert.Equal("Ana Souza", route.Arguments["cliente"]!.GetValue<string>());
        Assert.Equal("2026-10-28", route.Arguments["data"]!.GetValue<string>());
        Assert.Equal("14:30", route.Arguments["horario"]!.GetValue<string>());
    }

    [Fact]
    public async Task Booking_without_time_leaves_the_time_for_the_tool_to_ask()
    {
        var route = await Route("agendar escova para Carla Dias no dia 05/11");
        Assert.Equal("criar_atendimento", route!.Tool);
        Assert.Equal("escova", route.Arguments["servico"]!.GetValue<string>());
        Assert.Equal("Carla Dias", route.Arguments["cliente"]!.GetValue<string>());
        Assert.Equal("2026-11-05", route.Arguments["data"]!.GetValue<string>());
        Assert.False(route.Arguments.ContainsKey("horario"));
    }

    [Theory]
    [InlineData("marque barba para Bruno 10/01 9h", "2027-01-10", "09:00")]
    [InlineData("criar hidratação para Elisa hoje às 16", "2026-10-27", "16:00")]
    public async Task Booking_dates_and_short_times_are_parsed(string message, string date, string time)
    {
        var route = await Route(message);
        Assert.Equal(date, route!.Arguments["data"]!.GetValue<string>());
        Assert.Equal(time, route.Arguments["horario"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("oi")]
    [InlineData("como está minha agenda hoje?")]
    public async Task Unknown_messages_are_not_routed(string message) => Assert.Null(await Route(message));
}
