using System.Security.Claims;
using Agendamentos.Api.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Agendamentos.Api.Services;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/contas"), RequestSizeLimit(8192), Authorize(Policy = "AccountManager"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AccountsController(AccountAdministration accounts) : ControllerBase
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id : throw BusinessException.Forbidden();
    [HttpGet]
    public Task<AccountPage> List([FromQuery] int pagina = 1, CancellationToken ct = default) => accounts.ListAsync(Actor, pagina, ct);
    [HttpPost("convites")]
    public Task<AccountLinkDto> Invite(InviteAccountInput input, CancellationToken ct) => accounts.InviteAsync(Actor, input, ct);
    [HttpPut("{id:guid}")]
    public Task<AccountDto> Update(Guid id, UpdateAccountInput input, CancellationToken ct) => accounts.UpdateAsync(Actor, id, input, ct);
    [HttpPost("{id:guid}/link")]
    public Task<AccountLinkDto> Link(Guid id, CancellationToken ct) => accounts.LinkAsync(Actor, id, ct);
}

[ApiController, Route("api/acesso"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AccountAccessController(AccountAdministration accounts, BrowserSessions sessions,
    IOptions<AccountEmailOptions> emailOptions, IOptions<SignupOptions> signupOptions) : ControllerBase
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id : throw BusinessException.Forbidden();
    [AllowAnonymous, HttpPost("recuperar-senha"), EnableRateLimiting("password-recovery"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Recover(AccountEmailInput input, CancellationToken ct)
    {
        if (!emailOptions.Value.AccountMessages) return NotFound();
        await accounts.RequestRecoveryAsync(input.Email, ct);
        return Accepted(new { mensagem = "Se houver uma conta elegível, as instruções serão enviadas." });
    }

    [Authorize, HttpPost("solicitar-verificacao-email"), EnableRateLimiting("login"), RequestSizeLimit(8192)]
    public async Task<IActionResult> RequestVerification(CancellationToken ct)
    {
        if (!emailOptions.Value.AccountMessages) return NotFound();
        await accounts.RequestVerificationAsync(Actor, ct);
        return Accepted(new { mensagem = "Se houver uma conta elegível, as instruções serão enviadas." });
    }

    [AllowAnonymous, HttpPost("verificar-email"), EnableRateLimiting("login"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Verify(VerifyAccountEmailInput input, CancellationToken ct)
    {
        if (!emailOptions.Value.AccountMessages) return NotFound();
        await accounts.VerifyEmailAsync(input.Token, ct);
        return NoContent();
    }

    [AllowAnonymous, HttpPost("definir-senha"), EnableRateLimiting("login"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Accept(AcceptAccountLinkInput input, CancellationToken ct)
    {
        try { await accounts.AcceptAsync(input, ct); }
        catch (BusinessException error) when (error.Code == "AVISO_DESATUALIZADO")
        {
            return Conflict(new { codigo = error.Code, mensagem = error.Message, aceiteVersao = signupOptions.Value.PrivacyNoticeVersion });
        }
        return NoContent();
    }
    [Authorize, HttpPut("senha"), EnableRateLimiting("login"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Change(ChangePasswordInput input, CancellationToken ct)
    {
        await accounts.ChangePasswordAsync(Actor, input, ct);
        await sessions.RevokeAsync(HttpContext, ct);
        return NoContent();
    }
}
