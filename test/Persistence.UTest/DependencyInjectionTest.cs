using Crpg.Sdk.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;

namespace Crpg.Persistence.UTest;

public class DependencyInjectionTest
{
    [Test]
    public void Should_use_the_same_column_types_at_runtime_as_in_the_migrations()
    {
        // Arrange
        using var migrationsDb = new CrpgDbContextFactory().CreateDbContext([]);
        using var services = CreateDefaultServices();
        using var scope = services.CreateScope();

        // Act
        var runtimeDb = scope.ServiceProvider.GetRequiredService<CrpgDbContext>();

        // Assert
        Assert.That(GetColumnTypes(runtimeDb), Is.EquivalentTo(GetColumnTypes(migrationsDb)));
    }

    private static ServiceProvider CreateDefaultServices()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Crpg"] = "Host=localhost;Database=crpg",
            })
            .Build();
        var appEnv = Mock.Of<IApplicationEnvironment>(e => e.Environment == HostingEnvironment.Production);

        return new ServiceCollection()
            .AddPersistence(configuration, appEnv)
            .BuildServiceProvider();
    }

    private static string[] GetColumnTypes(CrpgDbContext db) => db.Model
        .GetEntityTypes()
        .SelectMany(entity => entity.GetProperties())
        .Select(property => $"{property.DeclaringType.DisplayName()}.{property.Name}: {property.GetColumnType()}")
        .ToArray();
}
