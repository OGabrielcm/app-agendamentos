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
    public LoginDto Issue(Usuario user)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var expires = now.AddHours(4);
        var claims = new List<Claim>
        {
            new("sub", user.Id.ToString()), new("papel", user.Papel.ToString()),
            new("sst", user.SecurityStamp!), new("jti", Guid.NewGuid().ToString()),
            new("iat", new DateTimeOffset(now).ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64)
        };
        if (user.PrestadorId is Guid id) claims.Add(new("prestadorId", id.ToString()));
        var token = new JwtSecurityToken(options.Value.Issuer, options.Value.Audience, claims, now, expires,
            new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Value.Key)), SecurityAlgorithms.HmacSha256));
        return new(new JwtSecurityTokenHandler().WriteToken(token), "Bearer", expires,
            new(user.Id, user.Nome, user.Papel.ToString(), user.PrestadorId));
    }
}
