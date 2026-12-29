using Crpg.Domain.Entities.Captains;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crpg.Persistence.Configurations;

public class CaptainFormationConfiguration : IEntityTypeConfiguration<CaptainFormation>
{
    public void Configure(EntityTypeBuilder<CaptainFormation> builder)
    {
        builder.HasKey(f => new { f.UserId, f.Number });

        builder.HasOne(f => f.User)
            .WithMany()
            .HasForeignKey(f => f.UserId)
            .IsRequired();

        builder.HasOne(f => f.CaptainPreset)
            .WithMany()
            .HasForeignKey(f => f.CaptainPresetId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
