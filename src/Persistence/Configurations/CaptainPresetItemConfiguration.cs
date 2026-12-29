using Crpg.Domain.Entities.Captains;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crpg.Persistence.Configurations;

public class CaptainPresetItemConfiguration : IEntityTypeConfiguration<CaptainPresetItem>
{
    public void Configure(EntityTypeBuilder<CaptainPresetItem> builder)
    {
        builder.HasKey(i => new { i.CaptainPresetId, i.Slot });

        builder.HasOne(i => i.CaptainPreset)
            .WithMany(p => p.Items)
            .HasForeignKey(i => i.CaptainPresetId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(i => i.UserItem)
            .WithMany()
            .HasForeignKey(i => i.UserItemId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
