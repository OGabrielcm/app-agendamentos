using Agendamentos.Api.Accounts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using System.Threading.RateLimiting;
using System.Security.Claims;
using System.Text;
using Agendamentos.Api.Data;
using Agendamentos.Api.DTOs;
using Agendamentos.Api.Models;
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
        services.AddAuthentication("Application")
            .AddPolicyScheme("Application", null, options => options.ForwardDefaultSelector = context =>
                context.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                    ? JwtBearerDefaults.AuthenticationScheme : BrowserSessions.Scheme)
            .AddScheme<AuthenticationSchemeOptions, BrowserSessionHandler>(BrowserSessions.Scheme, _ => { })
            .AddJwtBearer();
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
                    RoleClaimType = ClaimTypes.Role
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
                        if (user is null || !user.AccessEnabled || user.PendingInvitation || user.PendingSignup || user.CanManageUsers != (principal.FindFirstValue("manageUsers") == "true") || user.SecurityStamp != principal.FindFirstValue("sst"))
                            context.Fail("Credencial inválida.");
                        else if (principal.FindFirstValue("sid") is string rawSession)
                        {
                            var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                            var time = context.HttpContext.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
                            if (!Guid.TryParse(rawSession, out var sessionId) || !await db.BrowserSessions.AnyAsync(x =>
                                x.Id == sessionId && x.UserId == user.Id && x.RevokedAt == null && x.ExpiresAt > time && x.SecurityStamp == user.SecurityStamp, context.HttpContext.RequestAborted))
                                context.Fail("Sessão encerrada.");
                        }
                    }
                };
            });
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy("AccountManager", policy => policy.RequireClaim("manageUsers", "true"));
        services.AddRateLimiter(options =>
        {
            options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "local",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            options.AddPolicy("password-recovery", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "local",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(15), QueueLimit = 0 }));
            options.AddPolicy("signup", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "local",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromHours(1), QueueLimit = 0 }));
            options.AddPolicy("client-link", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "local",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            options.OnRejected = async (context, ct) =>
            {
                context.HttpContext.Response.StatusCode = 429;
                context.HttpContext.Response.Headers.RetryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
                    ? Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture) : "60";
                await context.HttpContext.Response.WriteAsJsonAsync(new ApiError("TENTATIVAS_EXCEDIDAS", "Aguarde antes de tentar novamente."), ct);
            };
        });
        services.AddOptions<BrowserSessionOptions>().BindConfiguration("Session");
        services.AddScoped<BrowserSessions>();
        services.AddScoped<AccountAdministration>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<TokenIssuer>();
        return services;
    }
}
