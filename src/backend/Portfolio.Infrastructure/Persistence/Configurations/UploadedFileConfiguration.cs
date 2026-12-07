using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Portfolio.Domain.Uploads;

namespace Portfolio.Infrastructure.Persistence.Configurations;

internal sealed class UploadedFileConfiguration : IEntityTypeConfiguration<UploadedFile>
{
    public void Configure(EntityTypeBuilder<UploadedFile> builder)
    {
        builder.HasKey(f => f.FileName);
        builder.Property(f => f.FileName).HasMaxLength(UploadedFile.FileNameMaxLength);
        builder.Property(f => f.ContentType).HasMaxLength(UploadedFile.ContentTypeMaxLength).IsRequired();
        builder.Property(f => f.Content).IsRequired(); // bytea
    }
}
