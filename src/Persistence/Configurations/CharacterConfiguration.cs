using System.Reflection.Emit;
using Crpg.Domain.Entities.Characters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crpg.Persistence.Configurations;

public class CharacterConfiguration : IEntityTypeConfiguration<Character>
{
    public void Configure(EntityTypeBuilder<Character> builder)
    {
        builder.HasQueryFilter(c => c.DeletedAt == null);
        builder.Property(c => c.Version).IsRowVersion();
        builder.OwnsOne(c => c.Characteristics, CharacterCharacteristicsConfiguration.Configure);
        builder.OwnsMany(c => c.Statistics, ConfigureCharacterStatistics);
    }

    private static void ConfigureCharacterStatistics(OwnedNavigationBuilder<Character, CharacterStatistics> builder)
    {
        // Default names are prefixed with character_statistics.
        builder.OwnsOne(s => s.Rating, ConfigureCharacterRating);
        builder.Property(s => s.Kills).HasColumnName("kills");
        builder.Property(s => s.Deaths).HasColumnName("deaths");
        builder.Property(s => s.Assists).HasColumnName("assists");
        builder.Property(s => s.PlayTime).HasColumnName("play_time");
        builder.Property(s => s.GameMode).HasColumnName("game_mode");
    }

    private static void ConfigureCharacterRating(OwnedNavigationBuilder<CharacterStatistics, CharacterRating> builder)
    {
        builder.Property(r => r.Value).HasColumnName("rating");
        builder.Property(r => r.CompetitiveValue).HasColumnName("competitive_rating");
    }
}
