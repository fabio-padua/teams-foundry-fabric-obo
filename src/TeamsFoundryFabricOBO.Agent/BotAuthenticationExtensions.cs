// Derived from the Microsoft 365 Agents SDK auto-signin sample.
// Copyright (c) Microsoft Corporation. Licensed under the MIT License.

using System.Collections.Concurrent;
using Microsoft.Agents.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Microsoft.IdentityModel.Validators;

namespace TeamsFoundryFabricOBO.Agent;

public static class BotAuthenticationExtensions
{
    private static readonly JsonWebTokenHandler TokenReader = new();

    private static readonly ConcurrentDictionary<
        string,
        ConfigurationManager<OpenIdConnectConfiguration>> MetadataManagers = new();

    public static void AddBotConnectorAuthentication(
        this IHostApplicationBuilder builder,
        string sectionName = "TokenValidation")
    {
        BotTokenValidationOptions settings =
            builder.Configuration.GetSection(sectionName).Get<BotTokenValidationOptions>()
            ?? throw new InvalidOperationException(
                $"Configuration section '{sectionName}' is required.");

        if (settings.Audiences.Count == 0 ||
            settings.Audiences.Any(audience => !Guid.TryParse(audience, out _)))
        {
            throw new InvalidOperationException(
                "TokenValidation:Audiences must contain at least one bot client ID.");
        }

        List<string> validIssuers =
        [
            AuthenticationConstants.BotFrameworkTokenIssuer,
            "https://sts.windows.net/d6d49420-f39b-4df7-a1dc-d59a935871db/",
            "https://login.microsoftonline.com/d6d49420-f39b-4df7-a1dc-d59a935871db/v2.0",
            "https://sts.windows.net/f8cdef31-a31e-4b4a-93e4-5f571e91255a/",
            "https://login.microsoftonline.com/f8cdef31-a31e-4b4a-93e4-5f571e91255a/v2.0",
            "https://sts.windows.net/69e9b82d-4842-4902-8d1e-abc5b98a55e8/",
            "https://login.microsoftonline.com/69e9b82d-4842-4902-8d1e-abc5b98a55e8/v2.0"
        ];

        builder.Services
            .AddAuthentication(authentication =>
            {
                authentication.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                authentication.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(jwt =>
            {
                jwt.SaveToken = false;
                jwt.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuers = validIssuers,
                    ValidateAudience = true,
                    ValidAudiences = settings.Audiences,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(5),
                    ValidateIssuerSigningKey = true,
                    RequireSignedTokens = true
                };
                jwt.TokenValidationParameters.EnableAadSigningKeyIssuerValidation();

                jwt.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        string? rawToken = ReadBearerToken(context.Request.Headers.Authorization);
                        string metadataUrl = AuthenticationConstants.PublicOpenIdMetadataUrl;

                        if (rawToken is not null && !TokenReader.CanReadToken(rawToken))
                        {
                            context.NoResult();
                            return Task.CompletedTask;
                        }

                        if (rawToken is not null)
                        {
                            var token = new JsonWebToken(rawToken);
                            if (AuthenticationConstants.BotFrameworkTokenIssuer.Equals(
                                    token.Issuer,
                                    StringComparison.OrdinalIgnoreCase))
                            {
                                metadataUrl =
                                    AuthenticationConstants.PublicAzureBotServiceOpenIdMetadataUrl;
                            }
                        }

                        context.Options.TokenValidationParameters.ConfigurationManager =
                            MetadataManagers.GetOrAdd(
                                metadataUrl,
                                static url => new ConfigurationManager<OpenIdConnectConfiguration>(
                                    url,
                                    new OpenIdConnectConfigurationRetriever(),
                                    new HttpClient()));

                        return Task.CompletedTask;
                    }
                };
            });
    }

    private static string? ReadBearerToken(string? authorizationHeader)
    {
        if (string.IsNullOrWhiteSpace(authorizationHeader))
        {
            return null;
        }

        string[] parts = authorizationHeader.Split(' ', 2);
        return parts.Length == 2 &&
               parts[0].Equals("Bearer", StringComparison.OrdinalIgnoreCase)
            ? parts[1]
            : null;
    }

    private sealed class BotTokenValidationOptions
    {
        public List<string> Audiences { get; init; } = [];

    }
}
