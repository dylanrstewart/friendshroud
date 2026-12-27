using Kiln;

namespace SoloPenalty;

public sealed class SoloPenaltyConfig
{
    [Comment("Master switch. false = never penalize.")]
    public bool Enabled { get; set; } = true;

    [Comment("Penalty applies while 1..MinPlayers-1 players are in game."), Range(2, 16)]
    public int MinPlayers { get; set; } = 2;

    [Comment("Seconds to wait before penalizing after the count drops (0 = immediately)."), Range(0, 600)]
    public int GraceSeconds { get; set; } = 0;

    public CombatSection Combat { get; set; } = new();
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
    [Range(0.2, 5, SoftMax = true)] public double BossDamageMultiplier { get; set; } = 1.5;
    [Range(0.2, 5, SoftMax = true)] public double BossHealthMultiplier { get; set; } = 1.5;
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
