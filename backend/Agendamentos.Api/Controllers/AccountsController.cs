using System.Security.Claims;
using Agendamentos.Api.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/contas"), RequestSizeLimit(8192), Authorize(Policy = "AccountManager"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AccountsController(AccountAdministration accounts) : ControllerBase
{
    private Guid Actor => Guid.Parse(User.FindFirstValue("sub")!);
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
public sealed class AccountAccessController(AccountAdministration accounts, BrowserSessions sessions) : ControllerBase
{
    [AllowAnonymous, HttpPost("definir-senha"), EnableRateLimiting("login"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Accept(AcceptAccountLinkInput input, CancellationToken ct)
    {
        await accounts.AcceptAsync(input, ct);
        return NoContent();
    }
    [Authorize, HttpPut("senha"), EnableRateLimiting("login"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Change(ChangePasswordInput input, CancellationToken ct)
    {
        await accounts.ChangePasswordAsync(Guid.Parse(User.FindFirstValue("sub")!), input, ct);
        await sessions.RevokeAsync(HttpContext, ct);
        return NoContent();
    }
}
