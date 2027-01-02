using Crpg.Module.Common;
using Crpg.Module.Modes.Captain;
using Newtonsoft.Json;
using NUnit.Framework;

namespace Crpg.Module.UTest.Captain;

public class CaptainBotStrengthTest
{
    private static readonly string[] Styles = Enum.GetNames<CaptainFightingStyle>();
    private static readonly CaptainBotStrength Strength = new(LoadConstants());

    [Test]
    public void BetterEquipmentShouldNeverMakeABotWeaker([ValueSource(nameof(Styles))] string styleName)
    {
        var style = Enum.Parse<CaptainFightingStyle>(styleName);
        double strength = Strength.Compute(style, 50, 5f, 5f);
        Assert.That(Strength.Compute(style, 150, 5f, 5f), Is.GreaterThan(strength));
        for (float tier = 0f; tier < 10f; tier += 1f)
        {
            Assert.That(Strength.Compute(style, 50, tier + 1f, 5f), Is.GreaterThanOrEqualTo(Strength.Compute(style, 50, tier, 5f)));
            Assert.That(Strength.Compute(style, 50, 5f, tier + 1f), Is.GreaterThanOrEqualTo(Strength.Compute(style, 50, 5f, tier)));
        }
    }

    [Test]
    public void TierShouldBeLimited([ValueSource(nameof(Styles))] string styleName)
    {
        var style = Enum.Parse<CaptainFightingStyle>(styleName);
        Assert.That(Strength.Compute(style, 50, 14f, 14f), Is.EqualTo(Strength.Compute(style, 50, 10f, 10f)));
        Assert.That(Strength.Compute(style, 50, -1f, -1f), Is.EqualTo(Strength.Compute(style, 50, 0f, 0f)));
    }

    /// <summary>Otherwise a captain could get a huge army. The worst is a pikeman without armor or sidearm.</summary>
    [Test]
    public void BestBotShouldNotBeMuchStrongerThanTheWorst()
    {
        var styles = Enum.GetValues<CaptainFightingStyle>();
        double worst = styles.Min(s => Strength.Compute(s, 0, 0f, 0f));
        double best = styles.Max(s => Strength.Compute(s, 250, 10f, 10f));
        Assert.That(best / worst, Is.LessThan(10));
    }

    private static CrpgConstants LoadConstants()
    {
        DirectoryInfo directory = new(TestContext.CurrentContext.TestDirectory);
        while (!File.Exists(Path.Combine(directory.FullName, "data", "constants.json")))
        {
            directory = directory.Parent!;
        }

        return JsonConvert.DeserializeObject<CrpgConstants>(File.ReadAllText(Path.Combine(directory.FullName, "data", "constants.json")))!;
    }
}
