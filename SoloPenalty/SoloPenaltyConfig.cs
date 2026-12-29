using Kiln;

namespace SoloPenalty;

public sealed class SoloPenaltyConfig
{
    [Comment("Master switch. false = never penalize.")]
    public bool Enabled { get; set; } = true;

    [Comment("Kept so an existing config still loads. Solo penalty now applies only with exactly 1 player online, and only when that player is the highest level recorded on the server."), Range(2, 16)]
    public int MinPlayers { get; set; } = 2;

    [Comment("Seconds to wait before penalizing after the count drops (0 = immediately)."), Range(0, 600)]
    public int GraceSeconds { get; set; } = 0;

    public CombatSection Combat { get; set; } = new();
    public GroupBossDamageSection GroupBossDamage { get; set; } = new();
    public ShroudTimerSection ShroudTimer { get; set; } = new();
    public LootSection Loot { get; set; } = new();
    public XpSection Xp { get; set; } = new();
    public ChatSection Chat { get; set; } = new();
}

public sealed class CombatSection
{
    public bool Enabled { get; set; } = true;
    [Comment("Multiplies the world's current enemyDamageFactor."), Range(0.25, 5, SoftMax = true)]
    public double EnemyDamageMultiplier { get; set; } = 1.5;
    [Comment("Multiplies the world's current enemyHealthFactor."), Range(0.25, 4, SoftMax = true)]
    public double EnemyHealthMultiplier { get; set; } = 1.5;
    public bool IncludeBosses { get; set; } = true;
    [Comment("Solo only (1 player). Multiplies the captured bossDamageFactor baseline."), Range(0.2, 5, SoftMax = true)]
    public double BossDamageMultiplier { get; set; } = 2.0;
    [Comment("Solo only (1 player). Multiplies the captured bossHealthFactor baseline. 4x a baseline above 1.25 can land past the game's 0.2-5 range; Kiln still accepts a mod's value."), Range(0.2, 5, SoftMax = true)]
    public double BossHealthMultiplier { get; set; } = 4.0;
}

public sealed class GroupBossDamageSection
{
    [Comment("When true, bosses deal more damage as more players are online (2+). Does not stack with the solo boss-damage penalty.")]
    public bool Enabled { get; set; } = true;
    [Comment("Added to the multiplier for each player after the first. 0.15 = about 15% more per extra player."), Range(0, 1, SoftMax = true)]
    public double PerPlayerStep { get; set; } = 0.15;
    [Comment("Maximum group boss-damage multiplier."), Range(1, 5, SoftMax = true)]
    public double Cap { get; set; } = 2.0;
}

public sealed class ShroudTimerSection
{
    [Comment("When true, cap shroudTimeFactor while exactly 1 player is in game. At 0 or 2+ players the captured baseline is restored. The setting is a factor, not minutes.")]
    public bool Enabled { get; set; } = true;
    [Comment("Maximum Shroud time in minutes. Default 1. Converted to a shroudTimeFactor using the documented flame-base seconds."), Range(0.25, 30, SoftMax = true)]
    public double MaxMinutes { get; set; } = 1.0;
}

public sealed class LootSection
{
    public bool Enabled { get; set; } = true;
    [Comment("Multiplies the world's current resourceDropStackAmountFactor (Loot Amount)."), Range(0, 1)]
    public double LootMultiplier { get; set; } = 0.5;
}

public sealed class XpSection
{
    public bool Enabled { get; set; } = true;
    [Range(0, 1)] public double CombatXpMultiplier { get; set; } = 0.5;
    [Range(0, 1)] public double MiningXpMultiplier { get; set; } = 0.5;
    [Range(0, 1)] public double ExplorationQuestsXpMultiplier { get; set; } = 0.5;
}

public sealed class ChatSection
{
    public bool Enabled { get; set; } = true;
    public string SoloMessage { get; set; } =
        "Solo penalty active: enemies are stronger, loot and XP are reduced. Normal rates return when another player joins.";
    public string RestoredMessage { get; set; } = "Normal rates restored.";
}
