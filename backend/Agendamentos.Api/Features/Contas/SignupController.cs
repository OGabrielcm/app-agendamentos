using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Accounts;

[ApiController, Route("api/acesso"), AllowAnonymous, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SignupController(SignupService signup, IOptions<SignupOptions> options,
    IOptions<AccountEmailOptions> emailOptions) : ControllerBase
{
    [HttpGet("recursos")]
    public object Resources() => new { cadastro = signup.Enabled, recuperacaoSenha = emailOptions.Value.AccountMessages };

    [HttpGet("cadastro/configuracao")]
    public IActionResult Configuration() => !signup.Enabled ? NotFound() : Ok(new
    {
        nomeApp = emailOptions.Value.AppName,
        aceiteVersao = options.Value.PrivacyNoticeVersion,
        avisoPrivacidadeUrl = options.Value.PrivacyNoticeUrl,
        termosUrl = options.Value.TermsUrl
    });

    [HttpPost("cadastro"), EnableRateLimiting("signup"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Register(SignupInput input, CancellationToken ct)
    {
        if (!signup.Enabled) return NotFound();
        try { await signup.RequestAsync(input, ct); }
        catch (BusinessException error) when (error.Code == "AVISO_DESATUALIZADO") { return NoticeChanged(); }
        return Accepted(new { mensagem = "Se esse e-mail puder ser usado, enviaremos um link de confirmação em alguns minutos. Abra o link e digite a senha que você criou. Ele vale 24 horas." });
    }

    [HttpPost("cadastro/consultar"), EnableRateLimiting("login"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Consult(VerifyAccountEmailInput input, CancellationToken ct) =>
        !signup.Enabled ? NotFound() : Ok(await signup.ConsultAsync(input.Token, ct));

    private IActionResult NoticeChanged() => Conflict(new
    {
        codigo = "AVISO_DESATUALIZADO",
        mensagem = "O aviso mudou. Leia e aceite a versão vigente.",
        aceiteVersao = options.Value.PrivacyNoticeVersion
    });
}
