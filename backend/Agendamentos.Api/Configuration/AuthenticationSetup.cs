using System.Threading.RateLimiting;
using System.Security.Claims;
using System.Text;
using Agendamentos.Api.Data;
using Agendamentos.Api.DTOs;
using Agendamentos.Api.Entities;
using Agendamentos.Api.Interfaces;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Agendamentos.Api.Configuration;

public static class AuthenticationSetup
{
    public static IServiceCollection AddApplicationAuthentication(this IServiceCollection services)
    {
        services.AddIdentityCore<Usuario>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.Password.RequiredLength = 12;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        }).AddEntityFrameworkStores<AppDbContext>().AddDefaultTokenProviders();
        services.AddOptions<JwtOptions>().BindConfiguration("Jwt").ValidateOnStart();
        services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, config) =>
            {
                var jwt = config.Value;
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new()
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    ClockSkew = TimeSpan.Zero,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = "sub",
                    RoleClaimType = "papel"
                };
                bearer.Events = new JwtBearerEvents
                {
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        context.Response.StatusCode = 401;
                        context.Response.Headers.WWWAuthenticate = "Bearer";
                        await context.Response.WriteAsJsonAsync(new ApiError("NAO_AUTENTICADO", "Autenticação necessária."));
                    },
                    OnForbidden = context =>
                    {
                        context.Response.StatusCode = 403;
                        return context.Response.WriteAsJsonAsync(new ApiError("ACESSO_NEGADO", "Acesso não permitido."));
                    },
                    OnTokenValidated = async context =>
                    {
                        var principal = context.Principal!;
                        var manager = context.HttpContext.RequestServices.GetRequiredService<UserManager<Usuario>>();
                        var user = Guid.TryParse(principal.FindFirstValue("sub"), out var id) ? await manager.FindByIdAsync(id.ToString()) : null;
                        if (user is null || user.SecurityStamp != principal.FindFirstValue("sst") || user.Papel.ToString() != principal.FindFirstValue("papel"))
                            context.Fail("Credencial inválida.");
                        else if (principal.FindFirstValue("prestadorId") is string provider && provider != user.PrestadorId?.ToString())
                            context.Fail("Vínculo inválido.");
                    }
                };
            });
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy("Atendente", policy => policy.RequireRole("Atendente"))
            .AddPolicy("Agenda", policy => policy.RequireRole("Atendente", "Prestador"));
        services.AddRateLimiter(options =>
        {
            options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "local",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            options.AddPolicy("assistant", context => RateLimitPartition.GetFixedWindowLimiter(
                context.User.FindFirstValue("sub") ?? "anonymous",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 6, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            options.OnRejected = async (context, ct) =>
            {
                context.HttpContext.Response.StatusCode = 429;
                context.HttpContext.Response.Headers.RetryAfter = "60";
                await context.HttpContext.Response.WriteAsJsonAsync(new ApiError("TENTATIVAS_EXCEDIDAS", "Aguarde antes de tentar novamente."), ct);
            };
        });
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<TokenIssuer>();
        return services;
    }
}
