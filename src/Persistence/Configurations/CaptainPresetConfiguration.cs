using Crpg.Domain.Entities.Captains;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crpg.Persistence.Configurations;

public class CaptainPresetConfiguration : IEntityTypeConfiguration<CaptainPreset>
{
    public void Configure(EntityTypeBuilder<CaptainPreset> builder)
    {
        builder.OwnsOne(p => p.Characteristics, CharacterCharacteristicsConfiguration.Configure);

        builder.HasOne(p => p.User)
            .WithMany()
            .HasForeignKey(p => p.UserId)
            .IsRequired();
    }
}
