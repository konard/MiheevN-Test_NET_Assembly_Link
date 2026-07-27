using System.Net.Http.Json;

namespace TestNetAssemblyLink.PluginHost;

public sealed class HttpPluginPackageSource
    : IPluginPackageSource
{
    private static readonly System.Text.Json.JsonSerializerOptions JsonOptions =
        new(System.Text.Json.JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly Uri _indexUri;

    public HttpPluginPackageSource(HttpClient httpClient, Uri indexUri)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(indexUri);

        if (!indexUri.IsAbsoluteUri || !IsHttpScheme(indexUri))
        {
            throw new ArgumentException("URL индекса плагинов должен быть абсолютным HTTP(S) URL.", nameof(indexUri));
        }

        _httpClient = httpClient;
        _indexUri = indexUri;
    }

    public async Task<IReadOnlyList<PluginPackage>> DownloadPackagesAsync(
        CancellationToken cancellationToken = default)
    {
        using var indexResponse = await _httpClient.GetAsync(
            _indexUri,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        indexResponse.EnsureSuccessStatusCode();

        var feed = await indexResponse.Content.ReadFromJsonAsync<PluginFeedDocument>(
            JsonOptions,
            cancellationToken);
        if (feed?.Packages is null)
        {
            throw new InvalidDataException("HTTP feed должен содержать массив `packages`.");
        }

        var packageUris = ResolvePackageUris(feed.Packages);
        var packages = new List<PluginPackage>(packageUris.Count);
        foreach (var packageUri in packageUris)
        {
            using var packageResponse = await _httpClient.GetAsync(
                packageUri,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            packageResponse.EnsureSuccessStatusCode();

            var bytes = await packageResponse.Content.ReadAsByteArrayAsync(cancellationToken);
            packages.Add(new PluginPackage(GetPackageId(packageUri), packageUri.AbsoluteUri, bytes));
        }

        return packages;
    }

    private IReadOnlyList<Uri> ResolvePackageUris(IReadOnlyList<string> packageLocations)
    {
        var packageUris = new List<Uri>(packageLocations.Count);
        var uniqueUris = new HashSet<Uri>();

        foreach (var packageLocation in packageLocations)
        {
            if (string.IsNullOrWhiteSpace(packageLocation))
            {
                throw new InvalidDataException("HTTP feed содержит пустой URL пакета.");
            }

            var packageUri = new Uri(_indexUri, packageLocation);
            if (!IsHttpScheme(packageUri))
            {
                throw new InvalidDataException($"Пакет `{packageLocation}` должен использовать HTTP(S).");
            }

            if (!Uri.UnescapeDataString(packageUri.AbsolutePath)
                    .EndsWith(".plugin.dll", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"Пакет `{packageLocation}` должен иметь расширение `.plugin.dll`.");
            }

            if (!uniqueUris.Add(packageUri))
            {
                throw new InvalidDataException($"HTTP feed повторяет пакет `{packageUri}`.");
            }

            packageUris.Add(packageUri);
        }

        return packageUris;
    }

    private static string GetPackageId(Uri packageUri)
    {
        var fileName = Path.GetFileName(Uri.UnescapeDataString(packageUri.AbsolutePath));
        var withoutDll = Path.GetFileNameWithoutExtension(fileName);
        return Path.GetFileNameWithoutExtension(withoutDll);
    }

    private static bool IsHttpScheme(Uri uri) =>
        uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps;

    private sealed record PluginFeedDocument(IReadOnlyList<string>? Packages);
}
