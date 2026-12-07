using Microsoft.Extensions.Options;
using Portfolio.Application.Admin.Content;

namespace Portfolio.Infrastructure.Storage;

public sealed class FileStorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>Uploads kept in PostgreSQL (works on hosts without a persistent disk, e.g. Render free).</summary>
    public const string DatabaseProvider = "Database";

    /// <summary>Uploads written to <see cref="RootPath"/> (needs a persistent disk).</summary>
    public const string FileSystemProvider = "FileSystem";

    /// <summary>"Database" (default) or "FileSystem".</summary>
    public string Provider { get; set; } = DatabaseProvider;

    /// <summary>FileSystem provider only: absolute folder where uploaded files are written.</summary>
    public string RootPath { get; set; } = string.Empty;

    /// <summary>Public URL prefix uploads are served under.</summary>
    public string RequestPath { get; set; } = "/uploads";

    public long MaxBytes { get; set; } = 10 * 1024 * 1024;

    public bool UsesDatabase => !string.Equals(Provider, FileSystemProvider, StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Decides the file type from its signature (magic bytes), never from the client's file name or
/// Content-Type. Only images (PNG, JPEG, GIF, WebP) and PDF are accepted; SVG/HTML never are.
/// </summary>
internal static class FileSignatures
{
    public const int HeaderLength = 12;

    private static readonly (string Extension, string ContentType, Func<byte[], bool> Matches)[] Known =
    [
        (".png", "image/png", h => h is [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, ..]),
        (".jpg", "image/jpeg", h => h is [0xFF, 0xD8, 0xFF, ..]),
        (".gif", "image/gif", h => h is [0x47, 0x49, 0x46, 0x38, ..]),
        (".webp", "image/webp", h => h is [0x52, 0x49, 0x46, 0x46, _, _, _, _, 0x57, 0x45, 0x42, 0x50, ..]),
        (".pdf", "application/pdf", h => h is [0x25, 0x50, 0x44, 0x46, 0x2D, ..]),
    ];

    /// <summary>Reads the header from <paramref name="content"/>; returns null when the type is not allowed.</summary>
    public static async Task<(byte[] Header, int Length, string Extension, string ContentType)?> DetectAsync(
        Stream content, CancellationToken cancellationToken)
    {
        var header = new byte[HeaderLength];
        var length = await content.ReadAtLeastAsync(header, HeaderLength, throwOnEndOfStream: false, cancellationToken);
        if (length < 4)
        {
            return null;
        }

        var match = Known.FirstOrDefault(s => s.Matches(header));
        return match.Extension is null ? null : (header, length, match.Extension, match.ContentType);
    }

    public static string NewFileName(string extension) => $"{Guid.NewGuid():N}{extension}";
}

/// <summary>Stores uploads on the local disk under random names.</summary>
internal sealed class LocalFileStorage(IOptions<FileStorageOptions> options) : IFileStorage
{
    public async Task<StoredFile?> SaveAsync(Stream content, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (await FileSignatures.DetectAsync(content, cancellationToken) is not { } detected)
        {
            return null;
        }

        Directory.CreateDirectory(settings.RootPath);
        var fileName = FileSignatures.NewFileName(detected.Extension);
        var path = Path.Combine(settings.RootPath, fileName);

        long size = detected.Length;
        try
        {
            await using (var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await target.WriteAsync(detected.Header.AsMemory(0, detected.Length), cancellationToken);

                var buffer = new byte[81920];
                int read;
                while ((read = await content.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    size += read;
                    if (size > settings.MaxBytes)
                    {
                        throw new FileTooLargeException();
                    }

                    await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
            }
        }
        catch
        {
            File.Delete(path);
            throw;
        }

        return new StoredFile($"{settings.RequestPath.TrimEnd('/')}/{fileName}", detected.ContentType, size);
    }
}

public sealed class FileTooLargeException() : Exception("The uploaded file exceeds the maximum allowed size.");
