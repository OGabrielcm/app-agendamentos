using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Agendamentos.Api.Data;
using Agendamentos.Api.DTOs;
using Agendamentos.Api.Entities;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Accounts;

public sealed class BrowserSessionOptions
{
    public bool SecureCookie { get; set; } = true;
}
public static class AccountSecrets
{
    public static string Create() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    public static string? Hash(string? value) => value is { Length: 64 } && value.All(Uri.IsHexDigit)
        ? Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))) : null;
}

public sealed class BrowserSessions(AppDbContext db, TimeProvider time, IOptions<BrowserSessionOptions> options, TokenIssuer issuer)
{
    public const string Scheme = "BrowserSession";
    public const string CookieName = "AgendaSession";

    public async Task<LoginDto> CreateAsync(Guid userId, DateTime expiresAt, HttpContext context, CancellationToken ct)
    {
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == userId, ct);
        if (user is null || !user.AccessEnabled || user.PendingInvitation) throw BusinessException.Forbidden();
        var secret = AccountSecrets.Create();
        await RevokeAsync(context, ct);
        var session = new BrowserSession { UserId = user.Id, TokenHash = AccountSecrets.Hash(secret)!, SecurityStamp = user.SecurityStamp!, ExpiresAt = expiresAt };
        db.BrowserSessions.Add(session);
        await db.SaveChangesAsync(ct);
        context.Response.Cookies.Append(CookieName, secret, Cookie(expiresAt));
        context.Response.Headers.CacheControl = "no-store";
        return issuer.Issue(user, expiresAt, session.Id);
    }

    public Task<BrowserSession?> FindAsync(string? secret, CancellationToken ct)
    {
        var hash = AccountSecrets.Hash(secret);
        if (hash is null) return Task.FromResult<BrowserSession?>(null);
        var now = time.GetUtcNow().UtcDateTime;
        return db.BrowserSessions.AsNoTracking().Include(x => x.User).SingleOrDefaultAsync(x =>
            x.TokenHash == hash && x.RevokedAt == null && x.ExpiresAt > now && x.User.AccessEnabled &&
            !x.User.PendingInvitation && x.SecurityStamp == x.User.SecurityStamp, ct);
    }

    public async Task RevokeAsync(HttpContext context, CancellationToken ct)
    {
        var hash = AccountSecrets.Hash(context.Request.Cookies[CookieName]);
        if (hash is not null)
        {
            var now = time.GetUtcNow().UtcDateTime;
            await db.BrowserSessions.Where(x => x.TokenHash == hash && x.RevokedAt == null)
                .ExecuteUpdateAsync(set => set.SetProperty(x => x.RevokedAt, now), ct);
        }
        context.Response.Cookies.Delete(CookieName, Cookie(null));
        context.Response.Headers.CacheControl = "no-store";
    }
    private CookieOptions Cookie(DateTime? expires) => new()
    {
        HttpOnly = true,
        Secure = options.Value.SecureCookie,
        SameSite = SameSiteMode.Strict,
        Path = "/api",
        Expires = expires.HasValue ? new DateTimeOffset(expires.Value) : null,
        IsEssential = true
    };
}

public sealed class BrowserSessionHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder, BrowserSessions sessions)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var session = await sessions.FindAsync(Request.Cookies[BrowserSessions.CookieName], Context.RequestAborted);
        if (session is null) return AuthenticateResult.NoResult();
        var claims = AccountIdentity.Claims(session.User);
        claims.Add(new("sid", session.Id.ToString()));
        return AuthenticateResult.Success(new(new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name, "sub", "papel")), Scheme.Name));
    }
    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = 401;
        Response.Headers.WWWAuthenticate = "Bearer";
        return Response.WriteAsJsonAsync(new ApiError("NAO_AUTENTICADO", "Autenticação necessária."));
    }
    protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = 403;
        return Response.WriteAsJsonAsync(new ApiError("ACESSO_NEGADO", "Acesso não permitido."));
    }
}

public static class AccountIdentity
{
    public static List<Claim> Claims(Usuario user)
    {
        var claims = new List<Claim>
        {
            new("sub", user.Id.ToString()), new("papel", user.Papel.ToString()), new("sst", user.SecurityStamp!),
            new("manageUsers", user.CanManageUsers ? "true" : "false")
        };
        if (user.PrestadorId is Guid provider) claims.Add(new("prestadorId", provider.ToString()));
        return claims;
    }
}
