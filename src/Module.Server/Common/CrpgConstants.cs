namespace Crpg.Module.Common;

// To synchronize with Crpg.Application.Common.Constants.
internal class CrpgConstants
{
    public int WeaponProficiencyPointsForAgility { get; set; }
    public float[] WeaponProficiencyPointsForWeaponMasterCoefs { get; set; } = Array.Empty<float>();
    public float[] WeaponProficiencyPointsForLevelCoefs { get; set; } = Array.Empty<float>();
    public float[] WeaponProficiencyCostCoefs { get; set; } = Array.Empty<float>();
    public float DefaultExperienceMultiplier { get; set; }
    public float ExperienceMultiplierByGeneration { get; set; }
    public float MaxExperienceMultiplierForGeneration { get; set; }
    public int RespecializePriceForLevel30 { get; set; }
    public float RespecializePriceHalfLife { get; set; }
    public int FreeRespecializeIntervalDays { get; set; }
    public int FreeRespecializePostWindowHours { get; set; }
    public int MinimumRetirementLevel { get; set; }
    public float BaseExperienceGainPerSecond { get; set; }
    public float MultipliedExperienceGainPerSecond { get; set; }
    public float BaseGoldGainPerSecond { get; set; }
    public float MultipliedGoldGainPerSecond { get; set; }
    public float ItemRepairCostPerSecond { get; set; }
    public float ItemBreakChance { get; set; }
    public int BrokenItemRepairPenaltySeconds { get; set; }
    public float ItemSellCostPenalty { get; set; }
    public float[] ItemReforgeCostPerRank { get; set; } = Array.Empty<float>();
    public int MinimumLevel { get; set; }
    public int MaximumLevel { get; set; }
    public int TournamentLevel { get; set; }
    public int NewUserStartingCharacterLevel { get; set; }
    public float[] ExperienceForLevelCoefs { get; set; } = Array.Empty<float>();
    public int HighLevelCutoff { get; set; }
    public int DefaultStrength { get; set; }
    public int DefaultAgility { get; set; }
    public int DefaultHealthPoints { get; set; }
    public int DefaultGeneration { get; set; }
    public int DefaultAttributePoints { get; set; }
    public int AttributePointsPerLevel { get; set; }
    public int DefaultSkillPoints { get; set; }
    public int SkillPointsPerLevel { get; set; }
    public int HealthPointsForStrength { get; set; }
    public int HealthPointsForIronFlesh { get; set; }
    public float DamageFactorForPowerStrike { get; set; }
    public float DamageFactorForPowerDraw { get; set; }
    public float DamageFactorForPowerThrow { get; set; }
    public float[] HandlingFactorForWeaponMaster { get; set; } = Array.Empty<float>();
    public float[] DurabilityFactorForShieldRecursiveCoefs { get; set; } = Array.Empty<float>();
    public float InfantryCoverageFactorForShieldCoef { get; set; }
    public float CavalryCoverageFactorForShieldCoef { get; set; }
    public float[] MountedRangedSkillInaccuracy { get; set; } = Array.Empty<float>();
    public float[] ShieldDefendStunMultiplierForSkillRecursiveCoefs { get; set; } = Array.Empty<float>();
    public float ArmorSetRequirementPowerMeanPValue { get; set; }
    public float BotLowAmmoShare { get; set; }
    public float BotLowAmmoDistanceMultiplier { get; set; }
    public int CaptainMaxUnspentPoints { get; set; }
    public int CaptainBotsCount { get; set; }
    public float CaptainGoldMultiplier { get; set; }
    public int CaptainDeploymentReadyPercentage { get; set; }
    public float CaptainDeploymentMinTeamsDistance { get; set; }
    public float CaptainDeploymentMinTeamsDistanceRatio { get; set; }
    public float CaptainFlagSpawnTime { get; set; }
    public float CaptainFlagHoldDuration { get; set; }
    public int[] CaptainShootingDistances { get; set; } = Array.Empty<int>();
    public float CaptainBotStrengthPerArmor { get; set; }
    public float CaptainMainWeaponMinWorth { get; set; }
    public float CaptainWeaponWorthWithoutDamageSkill { get; set; }
    public int CaptainWeaponFullDamageSkill { get; set; }
    public float CaptainWeaponWorthWithoutProficiency { get; set; }
    public int CaptainWeaponFullProficiency { get; set; }
    public Dictionary<string, float[]> CaptainBotStrengthByFightingStyle { get; set; } = new();
    public float DefaultRating { get; set; }
    public float DefaultRatingDeviation { get; set; }
    public float DefaultRatingVolatility { get; set; }
    public int DefaultGold { get; set; }
    public int DefaultHeirloomPoints { get; set; }
    public int ClanTagMinLength { get; set; }
    public int ClanTagMaxLength { get; set; }
    public string ClanTagRegex { get; set; } = string.Empty;
    public int ClanNameMinLength { get; set; }
    public int ClanNameMaxLength { get; set; }
    public int ClanDescriptionMinLength { get; set; }
    public int ClanDescriptionMaxLength { get; set; }
    public uint ClanColorMinValue { get; set; }
    public int ClanBannerKeyMaxLength { get; set; }
    public int ClanBannerKeyMaxIcons { get; set; }
    public string ClanBannerKeyRegex { get; set; } = string.Empty;
    public double CampaignMapWidth { get; set; }
    public double CampaignMapHeight { get; set; }
    public double CampaignEquivalentDistance { get; set; }
    public double CampaignInteractionDistance { get; set; }
    public double CampaignViewDistance { get; set; }
    public double[] CampaignSpawningPositionCenter { get; set; } = Array.Empty<double>();
    public double CampaignSpawningPositionRadius { get; set; }
    public float CampaignTroopRecruitmentPerHour { get; set; }
    public int CampaignMinPartyTroops { get; set; }
    public int CampaignMaxPartyTroops { get; set; }
    public int CampaignBattleInitiationDurationHours { get; set; }
    public int CampaignBattleHiringDurationHours { get; set; }
    public int CampaignMercenaryMaxWage { get; set; }
    public int CampaignMercenaryNoteMaxLength { get; set; }
}
