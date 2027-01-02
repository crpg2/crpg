using Crpg.Module.Api.Models.Characters;
using Crpg.Module.Common;
using Crpg.Module.Modes.Captain;
using NUnit.Framework;

namespace Crpg.Module.UTest.Captain;

public class CaptainUnfitFormationsTest
{
    private static readonly CrpgConstants Constants = new() { CaptainMaxUnspentPoints = 10 };

    [TestCase(0, 0, true)]
    [TestCase(5, 5, true)]
    [TestCase(6, 5, false)]
    [TestCase(30, 32, false)]
    public void AFewPointsCanBeLeft(int attributePoints, int skillPoints, bool expected)
    {
        CrpgCharacterCharacteristics characteristics = new()
        {
            Attributes = new CrpgCharacterAttributes { Points = attributePoints },
            Skills = new CrpgCharacterSkills { Points = skillPoints },
            WeaponProficiencies = new CrpgCharacterWeaponProficiencies { Points = 289 },
        };
        Assert.That(CaptainUnfitFormations.HasSpentPoints(characteristics, Constants), Is.EqualTo(expected));
    }
}
