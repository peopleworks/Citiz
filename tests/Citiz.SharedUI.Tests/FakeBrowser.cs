using Microsoft.JSInterop;

namespace Citiz.SharedUI.Tests;

/// <summary>
/// The part of <c>citiz.js</c> the learner's state relies on, over a dictionary. Two
/// <c>LearnerState</c> objects over one of these are two tabs of the same browser.
/// </summary>
internal sealed class FakeBrowser : IJSRuntime
{
    /// <summary>The site's localStorage.</summary>
    public Dictionary<string, string> Storage { get; } = new(StringComparer.Ordinal);

    /// <summary>Characters the store accepts in total, like the quota of a browser.</summary>
    public int Capacity { get; set; } = int.MaxValue;

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => new((TValue)Call(identifier, args ?? [])!);

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => InvokeAsync<TValue>(identifier, args);

    private object? Call(string identifier, object?[] args)
    {
        switch (identifier)
        {
            case "citiz.storage.get":
                return Storage.GetValueOrDefault((string)args[0]!);
            case "citiz.storage.set":
                var (key, value) = ((string)args[0]!, (string)args[1]!);
                if (Storage.Where(s => s.Key != key).Sum(s => s.Value.Length) + value.Length > Capacity)
                {
                    return false;
                }

                Storage[key] = value;
                return true;
            case "citiz.storage.remove":
                Storage.Remove((string)args[0]!);
                return null;
            case "citiz.browserLanguage":
                return "en";
            default:
                return null;
        }
    }
}
