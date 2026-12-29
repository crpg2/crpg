using Crpg.Application.Captains.Models;
using Crpg.Application.Characters.Models;
using Crpg.Application.Common;
using Crpg.Application.Common.Files;
using Crpg.Application.Common.Services;
using Crpg.Application.Items.Models;
using Crpg.Domain.Entities.Items;
using Moq;

namespace Crpg.Application.UTest.Captains;

internal static class CaptainTestHelper
{
    public static readonly Constants Constants = new FileConstantsSource().LoadConstants();

    /// <summary>30 attribute points and 32 skill points: exactly what a level 30 character has.</summary>
    public static readonly CharacterCharacteristicsViewModel FullBuild = new()
    {
        Attributes = new CharacterAttributesViewModel { Strength = 18, Agility = 18 },
        Skills = new CharacterSkillsViewModel { IronFlesh = 6, PowerStrike = 6, PowerDraw = 5, Athletics = 6, WeaponMaster = 6, Shield = 3 },
        WeaponProficiencies = new CharacterWeaponProficienciesViewModel { OneHanded = 150 },
    };

    public static ICaptainPresetService CreatePresetService() => new CaptainPresetService(
        new CharacterService(new ExperienceTable(Constants), Mock.Of<ICompetitiveRatingModel>(), Constants),
        Constants);

    public static CaptainPresetUpdateViewModel CreateUpdate(CharacterCharacteristicsViewModel? characteristics = null,
        params (ItemSlot slot, int userItemId)[] items) => new()
    {
        Name = "Swordsmen",
        Characteristics = characteristics ?? FullBuild,
        Items = items.Select(i => new EquippedItemIdViewModel { Slot = i.slot, UserItemId = i.userItemId }).ToArray(),
    };
}
