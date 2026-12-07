using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Portfolio.Application.Admin.Content;
using Portfolio.Domain.Uploads;
using Portfolio.Infrastructure.Persistence;

namespace Portfolio.Infrastructure.Storage;

/// <summary>
/// Stores uploads in PostgreSQL (table "UploadedFiles"). Same validation as the disk storage: the type
/// comes from the file signature, names are random and the size is capped while reading.
/// </summary>
public sealed class DatabaseFileStorage(
    PortfolioDbContext db,
    IOptions<FileStorageOptions> options,
    TimeProvider timeProvider) : IFileStorage
{
    public async Task<StoredFile?> SaveAsync(Stream content, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (await FileSignatures.DetectAsync(content, cancellationToken) is not { } detected)
        {
            return null;
        }

        using var buffer = new MemoryStream();
        buffer.Write(detected.Header, 0, detected.Length);

        var chunk = new byte[81920];
        int read;
        while ((read = await content.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > settings.MaxBytes)
            {
                throw new FileTooLargeException();
            }

            buffer.Write(chunk, 0, read);
        }

        var file = new UploadedFile
        {
            FileName = FileSignatures.NewFileName(detected.Extension),
            ContentType = detected.ContentType,
            Size = buffer.Length,
            Content = buffer.ToArray(),
            CreatedAt = timeProvider.GetUtcNow(),
        };

        db.UploadedFiles.Add(file);
        await db.SaveChangesAsync(cancellationToken);

        return new StoredFile($"{settings.RequestPath.TrimEnd('/')}/{file.FileName}", file.ContentType, file.Size);
    }

    /// <summary>Returns the file to serve, or null when it does not exist.</summary>
    public Task<UploadedFile?> FindAsync(string fileName, CancellationToken cancellationToken) =>
        db.UploadedFiles.AsNoTracking().SingleOrDefaultAsync(f => f.FileName == fileName, cancellationToken);
}
