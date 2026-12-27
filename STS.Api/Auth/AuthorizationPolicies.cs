using Microsoft.AspNetCore.Authorization;

namespace Sts.Api.Auth;

/// <summary>Droits d'accès aux routes de l'API.</summary>
public static class AuthorizationPolicies
{
    /// <summary>Réservé aux administrateurs.</summary>
    public const string Admin = "admin";

    /// <summary>Réservé aux membres.</summary>
    public const string Member = "member";

    /// <summary>Déclare les droits de l'API.</summary>
    /// <param name="options">Options d'autorisation à compléter.</param>
    public static void AddStsPolicies(this AuthorizationOptions options)
    {
        options.AddPolicy(Admin, policy => policy.RequireRole("admin"));
        options.AddPolicy(Member, policy => policy.RequireRole("member"));
    }
}
