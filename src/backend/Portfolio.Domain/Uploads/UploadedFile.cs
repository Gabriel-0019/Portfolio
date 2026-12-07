namespace Portfolio.Domain.Uploads;

/// <summary>
/// A file uploaded from the admin panel (image or PDF), stored in the database so the API can run
/// on hosts without a persistent disk. Served publicly at /uploads/{FileName}.
/// </summary>
public sealed class UploadedFile
{
    public const int FileNameMaxLength = 64;
    public const int ContentTypeMaxLength = 100;

    /// <summary>Random name plus extension, e.g. "3f9c…e1.png". Also the primary key.</summary>
    public required string FileName { get; set; }

    public required string ContentType { get; set; }
    public long Size { get; set; }
    public required byte[] Content { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
