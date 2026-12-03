using System.Security.Cryptography;
using System.Text;
using FieldEvents.Infrastructure.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace FieldEvents.Api.Auth;

public static class Policies
{
    public const string DispatcherOnly = nameof(DispatcherOnly);
    public const string TechnicianOnly = nameof(TechnicianOnly);
    public const string AgentOnly = nameof(AgentOnly);
}

public static class AuthSetup
{
    private const string AgentRole = "Agent";

    public static WebApplicationBuilder AddFieldEventsAuth(this WebApplicationBuilder builder)
    {
        var jwt = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        if (string.IsNullOrWhiteSpace(jwt.SigningKey))
        {
            if (!builder.Environment.IsDevelopment())
            {
                throw new InvalidOperationException("Jwt:SigningKey is not configured.");
            }

            // Development convenience: an ephemeral key, so no secret has to live in the repository.
            jwt.SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
            Console.WriteLine("WARNING: Jwt:SigningKey is not set. Using a temporary key; tokens expire on restart.");
        }

        builder.Services.Configure<JwtOptions>(options =>
        {
            options.Issuer = jwt.Issuer;
            options.Audience = jwt.Audience;
            options.SigningKey = jwt.SigningKey;
            options.LifetimeMinutes = jwt.LifetimeMinutes;
        });

        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
                    NameClaimType = "name",
                    RoleClaimType = "role"
                };
                options.Events = new JwtBearerEvents
                {
                    // WebSockets cannot send headers, so the hub receives the token in the query string.
                    OnMessageReceived = context =>
                    {
                        var token = context.Request.Query["access_token"];
                        if (!string.IsNullOrEmpty(token) && context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                        {
                            context.Token = token;
                        }

                        return Task.CompletedTask;
                    }
                };
            })
            .AddScheme<AuthenticationSchemeOptions, AgentApiKeyHandler>(AgentApiKeyHandler.SchemeName, null);

        builder.Services.AddAuthorizationBuilder()
            .AddPolicy(Policies.DispatcherOnly, p => p.RequireRole("Dispatcher"))
            .AddPolicy(Policies.TechnicianOnly, p => p.RequireRole("Technician"))
            .AddPolicy(Policies.AgentOnly, p => p
                .AddAuthenticationSchemes(AgentApiKeyHandler.SchemeName)
                .RequireClaim(System.Security.Claims.ClaimTypes.Role, AgentRole));

        return builder;
    }
}
