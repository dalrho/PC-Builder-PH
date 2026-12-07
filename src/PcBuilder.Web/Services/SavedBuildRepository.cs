using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using PcBuilder.Core.Models;
using PcBuilder.Data.Builds;

namespace PcBuilder.Web.Services;

public sealed class SavedBuildRepository(
    AuthenticationStateProvider authenticationStateProvider,
    SupabaseBuildClient client)
{
    public async Task<IReadOnlyList<PersistentBuild>> ListAsync(CancellationToken cancellationToken = default)
    {
        var identity = await GetIdentityAsync();
        return await client.ListAsync(identity.AccessToken, cancellationToken);
    }

    public async Task<PersistentBuild> CreateAsync(
        string name,
        IReadOnlyDictionary<SlotKind, string> parts,
        CancellationToken cancellationToken = default)
    {
        var identity = await GetIdentityAsync();
        var cleanName = ValidateName(name);
        var partIds = ToSlotMap(parts);
        if (partIds.Count == 0)
        {
            throw new InvalidOperationException("Choose at least one component before saving this build.");
        }

        return await client.CreateAsync(identity.AccessToken, identity.UserId, cleanName, partIds, cancellationToken);
    }

    public async Task<PersistentBuild> UpdateAsync(
        string id,
        string name,
        IReadOnlyDictionary<string, string> parts,
        CancellationToken cancellationToken = default)
    {
        var identity = await GetIdentityAsync();
        var cleanName = ValidateName(name);
        var validParts = parts.Where(item => Enum.TryParse<SlotKind>(item.Key, true, out _) && !string.IsNullOrWhiteSpace(item.Value))
            .ToDictionary(item => item.Key, item => item.Value, StringComparer.OrdinalIgnoreCase);
        return await client.UpdateAsync(identity.AccessToken, id, cleanName, validParts, cancellationToken);
    }

    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        var identity = await GetIdentityAsync();
        await client.DeleteAsync(identity.AccessToken, id, cancellationToken);
    }

    private async Task<SupabaseIdentity> GetIdentityAsync()
    {
        var state = await authenticationStateProvider.GetAuthenticationStateAsync();
        var user = state.User;
        var accessToken = user.FindFirstValue("supabase_access_token");
        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (user.Identity?.IsAuthenticated != true || string.IsNullOrWhiteSpace(accessToken) || string.IsNullOrWhiteSpace(userId))
        {
            throw new InvalidOperationException("Sign in to access saved builds.");
        }

        var expiresAtText = user.FindFirstValue("supabase_expires_at");
        if (long.TryParse(expiresAtText, out var expiresAt)
            && DateTimeOffset.UtcNow.ToUnixTimeSeconds() >= expiresAt)
        {
            throw new InvalidOperationException("Your Supabase sign-in has expired. Sign in again to continue.");
        }

        return new SupabaseIdentity(userId, accessToken);
    }

    private static string ValidateName(string name)
    {
        var cleanName = name.Trim();
        if (cleanName.Length is < 1 or > 100)
        {
            throw new ArgumentException("Build names must be between 1 and 100 characters.", nameof(name));
        }

        return cleanName;
    }

    private static IReadOnlyDictionary<string, string> ToSlotMap(IReadOnlyDictionary<SlotKind, string> parts) =>
        parts.Where(item => !string.IsNullOrWhiteSpace(item.Value))
            .ToDictionary(item => item.Key.ToString(), item => item.Value, StringComparer.OrdinalIgnoreCase);

    private sealed record SupabaseIdentity(string UserId, string AccessToken);
}
