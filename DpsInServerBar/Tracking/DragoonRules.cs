using System;

namespace DpsInServerBar.Tracking;

/// <summary>
/// Dragoon errors beyond the combos and the buffs run out unused: Life of the Dragon (on the job gauge) ending without
/// Stardiver (level 80). Pure logic, no game access.
/// </summary>
public sealed class DragoonRules
{
    public const uint JobId = 22;
    public const uint Geirskogul = 3555, MirageDive = 7399, Nastrond = 7400, Stardiver = 16480;
    public const uint RaidenThrust = 16479, DraconianFury = 25770, RiseOfTheDragon = 36953, Starcross = 36956;
    public const ushort LifeOfTheDragon = 3177;
    public const int StardiverLevel = 80;

    private bool lifeUp;
    private bool stardiverUsed;
    private bool deadInLife;

    /// <summary>Life of the Dragon ended without Stardiver (time it ended).</summary>
    public event Action<double>? StardiverMissed;

    /// <summary>Every frame in combat: your level, Life of the Dragon up (job gauge), whether you are dead.</summary>
    public void Update(int level, bool life, bool dead, double now)
    {
        if (life && !lifeUp)
        {
            stardiverUsed = false;
            deadInLife = false;
        }

        deadInLife |= dead;
        if (!life && lifeUp && !stardiverUsed && !deadInLife && level >= StardiverLevel)
            StardiverMissed?.Invoke(now);
        lifeUp = life;
    }

    /// <summary>One of your actions landed.</summary>
    public void OnAction(uint actionId)
    {
        if (actionId == Stardiver)
            stardiverUsed = true;
    }

    /// <summary>A new fight.</summary>
    public void Reset()
    {
        lifeUp = false;
        stardiverUsed = false;
    }
}
