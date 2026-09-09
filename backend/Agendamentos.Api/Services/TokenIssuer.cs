using Agendamentos.Api.Accounts;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Agendamentos.Api.Configuration;
using Agendamentos.Api.DTOs;
using Agendamentos.Api.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Agendamentos.Api.Services;

public sealed class TokenIssuer(IOptions<JwtOptions> options, TimeProvider time)
{
    public LoginDto Issue(Usuario user, DateTime? absoluteExpiry = null, Guid? sessionId = null)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var expires = absoluteExpiry.HasValue && absoluteExpiry < now.AddHours(4) ? absoluteExpiry.Value : now.AddHours(4);
        if (expires <= now) throw new BusinessException(401, "NAO_AUTENTICADO", "Autenticação necessária.");
        var claims = AccountIdentity.Claims(user);
        claims.Add(new("jti", Guid.NewGuid().ToString()));
        claims.Add(new("iat", new DateTimeOffset(now).ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64));
        if (sessionId is Guid session) claims.Add(new("sid", session.ToString()));
        var token = new JwtSecurityToken(options.Value.Issuer, options.Value.Audience, claims, now, expires,
            new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Value.Key)), SecurityAlgorithms.HmacSha256));
        return new(new JwtSecurityTokenHandler().WriteToken(token), "Bearer", expires,
            new(user.Id, user.Nome, user.Papel.ToString(), user.PrestadorId, user.CanManageUsers));
    }
}
