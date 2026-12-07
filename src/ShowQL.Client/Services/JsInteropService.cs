using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace ShowQL.Client.Services;

public sealed class JsInteropService(IJSRuntime js) : IAsyncDisposable
{
    private IJSObjectReference? _module;

    private async Task<IJSObjectReference> GetModuleAsync()
        => _module ??= await js.InvokeAsync<IJSObjectReference>("import", "./js/canvasInterop.js");

    public async Task CapturePointerAsync(ElementReference element, long pointerId)
    {
        var module = await GetModuleAsync();
        await module.InvokeVoidAsync("capturePointer", element, pointerId);
    }

    public async Task ReleasePointerAsync(ElementReference element, long pointerId)
    {
        var module = await GetModuleAsync();
        await module.InvokeVoidAsync("releasePointer", element, pointerId);
    }

    public async Task<DomRect> GetBoundingClientRectAsync(ElementReference element)
    {
        var module = await GetModuleAsync();
        return await module.InvokeAsync<DomRect>("getBoundingClientRect", element);
    }

    public async Task<bool> CopyToClipboardAsync(string text)
    {
        var module = await GetModuleAsync();
        return await module.InvokeAsync<bool>("copyToClipboard", text);
    }

    public async Task DownloadTextFileAsync(string fileName, string content)
    {
        var module = await GetModuleAsync();
        await module.InvokeVoidAsync("downloadTextFile", fileName, content);
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            await _module.DisposeAsync();
        }
    }

    public async Task ReplaceUrlHashAsync(string? fragment)
    {
        var module = await GetModuleAsync();
        await module.InvokeVoidAsync("replaceUrlHash", fragment);
    }

    public async Task RegisterHashChangeListenerAsync<T>(DotNetObjectReference<T> dotNetRef) where T : class
    {
        var module = await GetModuleAsync();
        await module.InvokeVoidAsync("registerHashChangeListener", dotNetRef);
    }

    public async Task RegisterKeyboardShortcutsAsync<T>(DotNetObjectReference<T> dotNetRef) where T : class
    {
        var module = await GetModuleAsync();
        await module.InvokeVoidAsync("registerKeyboardShortcuts", dotNetRef);
    }
}

public sealed record DomRect(double Left, double Top, double Width, double Height);