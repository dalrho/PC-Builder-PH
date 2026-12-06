using Microsoft.JSInterop;

namespace PcBuilder.Web.Services;

public sealed class SessionStore(IJSRuntime jsRuntime) : IAsyncDisposable
{
    private IJSObjectReference? _module;

    public async ValueTask<IReadOnlyDictionary<string, string>> LoadActiveBuildAsync()
    {
        var module = await GetModuleAsync();
        return await module.InvokeAsync<Dictionary<string, string>?>("loadActiveBuild")
            ?? new Dictionary<string, string>();
    }

    public async ValueTask SaveActiveBuildAsync(IReadOnlyDictionary<string, string> partIds)
    {
        var module = await GetModuleAsync();
        await module.InvokeVoidAsync("saveActiveBuild", partIds);
    }

    public async ValueTask<IReadOnlyList<SavedBuild>> LoadComparedBuildsAsync()
    {
        var module = await GetModuleAsync();
        return await module.InvokeAsync<List<SavedBuild>?>("loadComparedBuilds") ?? [];
    }

    public async ValueTask SaveComparedBuildsAsync(IReadOnlyList<SavedBuild> builds)
    {
        var module = await GetModuleAsync();
        await module.InvokeVoidAsync("saveComparedBuilds", builds);
    }

    public async ValueTask<bool> CopyTextAsync(string text)
    {
        var module = await GetModuleAsync();
        return await module.InvokeAsync<bool>("copyText", text);
    }

    public async ValueTask DownloadTextAsync(string fileName, string text)
    {
        var module = await GetModuleAsync();
        await module.InvokeVoidAsync("downloadText", fileName, text);
    }

    private async ValueTask<IJSObjectReference> GetModuleAsync()
    {
        _module ??= await jsRuntime.InvokeAsync<IJSObjectReference>("import", "/js/sessionStore.js");
        return _module;
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            try
            {
                await _module.DisposeAsync();
            }
            catch (JSDisconnectedException)
            {
                // The browser circuit has already ended.
            }
        }
    }
}
