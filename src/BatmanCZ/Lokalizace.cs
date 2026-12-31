using System.Text.RegularExpressions;

namespace BatmanCZ;

/// <summary>Downloads from lokalizace.net. Finds the current file on the game's page.</summary>
static class Lokalizace
{
    static readonly HttpClient Http = CreateClient();

    static HttpClient CreateClient()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("PS5-jl-cestiny/1.0 (personal use)");
        return http;
    }

    /// <summary>Reads the game page and returns its "Stáhnout ZIP" link, or the known one.</summary>
    public static async Task<string> ResolveAsync(string pageUrl, int fallbackId)
    {
        try
        {
            var html = await Http.GetStringAsync(pageUrl);
            var m = Regex.Match(html, @"https://lokalizace\.net/api/download/(\d+)");
            if (m.Success) return m.Value;
        }
        catch (HttpRequestException) { }
        return $"https://lokalizace.net/api/download/{fallbackId}";
    }

    public static async Task DownloadAsync(string url, string target)
    {
        using var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        resp.EnsureSuccessStatusCode();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(target)));
        var tmp = target + ".part";
        await using (var fs = File.Create(tmp))
            await resp.Content.CopyToAsync(fs);
        File.Move(tmp, target, overwrite: true);
    }
}
