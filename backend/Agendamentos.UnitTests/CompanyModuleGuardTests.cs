using Agendamentos.Api.Companies;
using Microsoft.AspNetCore.Http;

namespace Agendamentos.UnitTests;

public sealed class CompanyModuleGuardTests
{
    [Theory]
    [InlineData("/api/v2/empresas")]
    [InlineData("/api/v2/empresas/")]
    [InlineData("/API/V2/EMPRESAS")]
    [InlineData("/api/v2/empresas/7b0c4a52-0d5c-4c3f-9a7e-1d1f0c2b3a4d/agendamentos")]
    [InlineData("/api/v2/convites-empresa")]
    [InlineData("/api/v2/convites-empresa/meus")]
    [InlineData("/api/v2/administracao/empresas/7b0c4a52-0d5c-4c3f-9a7e-1d1f0c2b3a4d/ciclos-pagos")]
    [InlineData("/api/v2/financeiro/avisos")]
    [InlineData("/api/v2/financeiro/avisos/7b0c4a52-0d5c-4c3f-9a7e-1d1f0c2b3a4d/lido")]
    [InlineData("/api/v2/financeiro/meus-acordos/")]
    public void Blocks_company_prefixes(string path) => Assert.True(CompanyModuleGuard.Blocks(new PathString(path)));

    [Theory]
    [InlineData("/api/v2/empresasx")]
    [InlineData("/api/v2/convites-empresa-x")]
    [InlineData("/api/v2/administracao/empresas-x")]
    [InlineData("/api/v2/administracao/contas/7b0c4a52-0d5c-4c3f-9a7e-1d1f0c2b3a4d/ciclos-pagos")]
    [InlineData("/api/v2/financeiro")]
    [InlineData("/api/v2/financeiro/avisosx")]
    [InlineData("/api/v2/financeiro/resumo")]
    [InlineData("/api/v2/particular/direitos")]
    [InlineData("/api/v2/particular/agendamentos")]
    [InlineData("/api/v2/minha-agenda")]
    [InlineData("/api/acesso/definir-senha")]
    [InlineData("/empresas")]
    [InlineData("")]
    public void Ignores_other_routes(string path) => Assert.False(CompanyModuleGuard.Blocks(new PathString(path)));
}
