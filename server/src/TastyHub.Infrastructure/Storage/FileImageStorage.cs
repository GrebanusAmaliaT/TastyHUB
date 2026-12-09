using Microsoft.Extensions.Options;
using TastyHub.Application.Common;

namespace TastyHub.Infrastructure.Storage;

public class ImageStorageOptions
{
    public const string Section = "Images";
    /// <summary>Folderul (volumul Docker „images”) în care se salvează fotografiile.</summary>
    public string Path { get; set; } = "images";
    public string UrlPrefix { get; set; } = "/images";
}

/// <summary>Salvează fotografia pe sistemul de fișiere, fără prelucrare; în baza de date rămâne doar photo_key.</summary>
public class FileImageStorage(IOptions<ImageStorageOptions> options) : IImageStorage
{
    private string Root
    {
        get
        {
            var p = System.IO.Path.GetFullPath(options.Value.Path);
            Directory.CreateDirectory(p);
            return p;
        }
    }

    public async Task<string> SaveAsync(Stream content, string extension, CancellationToken ct = default)
    {
        var key = $"{Guid.NewGuid():N}{extension}";
        await using var fs = File.Create(System.IO.Path.Combine(Root, key));
        await content.CopyToAsync(fs, ct);
        return key;
    }

    public Task DeleteAsync(string key, CancellationToken ct = default)
    {
        var safe = System.IO.Path.GetFileName(key);
        var path = System.IO.Path.Combine(Root, safe);
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }

    public string UrlFor(string key) => $"{options.Value.UrlPrefix.TrimEnd('/')}/{key}";
}
