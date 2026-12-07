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

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            await _module.DisposeAsync();
        }
    }
}

public sealed record DomRect(double Left, double Top, double Width, double Height);