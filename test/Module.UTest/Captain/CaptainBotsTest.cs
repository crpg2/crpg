using Crpg.Module.Modes.Captain;
using NUnit.Framework;

namespace Crpg.Module.UTest.Captain;

public class CaptainBotsTest
{
    [TestCase("Archers", "Archers")]
    [TestCase("123456789012345678901234", "123456789012345678901234", Description = "Longest name")]
    [TestCase("1234567890123456789012345", "123456789012345678901...")]
    [TestCase("Heavy infantry of the North", "Heavy infantry of the...", Description = "No space before the dots")]
    [TestCase("<img src=\"a\">{=80yneKQy}", "img src=\"a\"=80yneKQy", Description = "The game would interpret them")]
    [TestCase("Line\r\nbreak", "Linebreak")]
    [TestCase("{ }", "")]
    [TestCase("\U0001F3F9 Archers", "Archers", Description = "Emoji")]
    [TestCase("\U0001F3F9 \U0001F6E1\uFE0F", "", Description = "Only emojis, with an invisible selector")]
    [TestCase("\u2665\u2665", "", Description = "No letter")]
    [TestCase("Preset 3", "", Description = "Never renamed")]
    [TestCase(" Preset 3 ", "")]
    [TestCase("Preset 3 archers", "Preset 3 archers")]
    public void NameShouldFitAndBePlainText(string presetName, string expected)
    {
        Assert.That(CaptainBots.GetName(presetName), Is.EqualTo(expected));
    }

    [Test]
    public void DefaultNamesOfTheWebsiteShouldBeKnown()
    {
        DirectoryInfo directory = new(TestContext.CurrentContext.TestDirectory);
        while (!Directory.Exists(Path.Combine(directory.FullName, "src", "WebUI")))
        {
            directory = directory.Parent!;
        }

        string[] defaultNames = Directory.GetFiles(Path.Combine(directory.FullName, "src", "WebUI", "i18n", "locales"), "*.yml")
            .Select(f => File.ReadLines(f).Single(l => l.TrimStart().StartsWith("defaultName:")))
            .Select(l => l.Split(':')[1].Trim().Replace("{number}", "12"))
            .ToArray();
        Assert.That(defaultNames, Is.Not.Empty);
        Assert.That(defaultNames.Select(CaptainBots.GetName), Is.All.Empty);
    }
}
