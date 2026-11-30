using System;
using System.Collections.Generic;

namespace DpsInServerBar.Tracking;

/// <summary>
/// Monk errors beyond the buffs run out unused: a weaponskill of one form used while another form is up (its bonus is
/// lost and the form chain breaks). Perfect Balance and Formless Fist (Form Shift, Fire's Reply) allow any form, so
/// nothing counts under them. Pure logic, no game access.
/// </summary>
public sealed class MonkRules
{
    public const uint JobId = 20, ClassId = 2;
    public const ushort OpoOpoForm = 107, RaptorForm = 108, CoeurlForm = 109, PerfectBalance = 110, FormlessFist = 2513;
    public const ushort WindsRumination = 3842, FiresRumination = 3843;
    public const uint PerfectBalanceAction = 69, WindsReply = 36949, FiresReply = 36950;

    // Bootshine, Leaping Opo, Dragon Kick, Arm / Shadow of the Destroyer.
    public static readonly uint[] OpoOpo = [53, 36945, 74, 62, 25767];

    // True Strike, Rising Raptor, Twin Snakes, Four-point Fury.
    public static readonly uint[] Raptor = [54, 36946, 61, 16473];

    // Snap Punch, Pouncing Coeurl, Demolish, Rockbreaker.
    public static readonly uint[] Coeurl = [56, 36947, 66, 70];

    private static readonly Dictionary<uint, ushort> FormOf = Build();

    // The form statuses change about when the hit shows: a change this recent is the action's own, judged on the form
    // before it.
    private const double Settle = 0.5;

    private ushort form;
    private ushort formBefore;
    private double formChangedAt = double.MinValue;
    private double freeUntil = double.MinValue;

    /// <summary>A weaponskill used in the wrong form: time, the action, the form that was up (status id).</summary>
    public event Action<double, uint, ushort>? WrongForm;

    private static Dictionary<uint, ushort> Build()
    {
        var map = new Dictionary<uint, ushort>();
        foreach (var id in OpoOpo) map[id] = OpoOpoForm;
        foreach (var id in Raptor) map[id] = RaptorForm;
        foreach (var id in Coeurl) map[id] = CoeurlForm;
        return map;
    }

    /// <summary>Every frame in combat: your statuses (id, time left, param).</summary>
    public void Update(IReadOnlyList<(ushort Id, float Remaining, int Param)> statuses, double now)
    {
        ushort current = 0;
        foreach (var (id, _, _) in statuses)
        {
            switch (id)
            {
                case OpoOpoForm or RaptorForm or CoeurlForm: current = id; break;
                case PerfectBalance or FormlessFist: freeUntil = now + Settle; break;
            }
        }

        if (current != form)
        {
            formBefore = form;
            form = current;
            formChangedAt = now;
        }
    }

    /// <summary>One of your actions landed.</summary>
    public void OnAction(uint actionId, double now)
    {
        if (!FormOf.TryGetValue(actionId, out var needed) || now <= freeUntil)
            return;

        var up = now - formChangedAt < Settle ? formBefore : form;
        if (up != 0 && up != needed)
            WrongForm?.Invoke(now, actionId, up);
    }

    /// <summary>A new fight.</summary>
    public void Reset()
    {
        form = formBefore = 0;
        formChangedAt = freeUntil = double.MinValue;
    }
}
