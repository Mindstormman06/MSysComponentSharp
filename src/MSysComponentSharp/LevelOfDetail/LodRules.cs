using static MSysComponentSharp.LevelOfDetail.LodFlags;

namespace MSysComponentSharp.LevelOfDetail;

// What the game adds to the engine (game::lod::LODCallback)
public sealed partial class LodCalculation
{
    /// <summary>+0x9 of it: a fight with many (EnemyMgr, BattleLODMgr). Cloth and shadows of all but the most important ones stand still then.</summary>
    public bool IsCrowded { get; private set; }
    /// <summary>+0x98: what goes by the rules of the game alone. Only these three are ever set.</summary>
    public LodSkips Overruled { get; private set; }
    /// <summary>+0x8: how many get their turn.</summary>
    public byte SimpleTurns { get; set; } = 1;

    /// <summary>0x71017a6288.</summary>
    public void SetCrowded(bool on, bool supportBones)
    {
        if (IsCrowded == on) return; IsCrowded = on; Overruled = !on ? 0 : LodSkips.Cloth | LodSkips.Coarse | (supportBones ? LodSkips.SupportBones : 0);
    }

    /// <summary>isCalcLOD (0x710276f998).</summary>
    private static bool IsLookedAt(LodState s)
    {
        var f = s.GameFlags; bool stops = (f & LodGameFlags.IsInHiddenArea) != 0 && ((f & (LodGameFlags.IgnoresAreaCulling | LodGameFlags.StopsInHiddenArea)) != 0 || (s.Flags & CalcsNow) == 0 || s.Demand == 0x4000);
        s.GameFlags = stops ? f | LodGameFlags.Bit13 : f & ~LodGameFlags.Bit13; return (f & LodGameFlags.AlwaysJudged) != 0 || s.IsCalculating;
    }

    /// <summary>applyParentLODComponent (0x710276fa04).</summary>
    private static void ApplyParent(LodState parent, LodState s) { if ((s.GameFlags & LodGameFlags.Bit13) == 0) parent.GameFlags &= ~LodGameFlags.Bit13; }

    /// <summary>getSkipFlags (0x710276fbec): for one that has to calculate. That changes nothing for one that does so only for the reasons 5 and 6, or for one of the four of <see cref="Needed"/>.</summary>
    private LodSkips GetSkips(LodState s)
    {
        uint d = s.Demand; uint why = d >> 3 | ((d & 7) != 0 ? 0x80000000 : 0);
        return (why & 0xffffff9f) != 0 || (why & 0x60) == 0 && (s.Flags & Needed) == 0 ? Always(s) : GetSkipsWhenFree(s);
    }
    private LodSkips Always(LodState s)
        => (IsCrowded && (s.Flags & ClothCalcsNow) == 0 && (s.Parent == null || (s.Parent.GameFlags & LodGameFlags.Has117) == 0) ? (LodSkips)0x1a0 : 0) | ((s.GameFlags & LodGameFlags.Bit13) != 0 ? LodSkips.Area : 0);

    /// <summary>getSkipFlagsForceSkip (0x710276fa1c).</summary>
    private LodSkips GetSkipsWhenFree(LodState s)
    {
        var f = s.GameFlags; bool Has(LodGameFlags x) => (f & x) != 0; bool simple = false;
        if (!Has(LodGameFlags.NeverSimple))
            simple = s.SimpleMode switch
            {
                1 => true, 2 => false,
                _ => !Has(LodGameFlags.IgnoresAreas) && (Has(LodGameFlags.SimpleInFront | LodGameFlags.Bit15) || s.Class != 1 && (!Has(LodGameFlags.IsEnemy) || s.Area < 4 || s.View != 3))
                    && ((s.Flags & IsCharacter) == 0 ? (s.Flags & (BodyMoves | OwnConst)) != BodyMoves : (s.Flags & CharacterMoves) == 0),
            };
        var r = LodSkips.MaySimple;
        if (simple)
        {
            r |= LodSkips.Simple1; const LodGameFlags keeps = LodGameFlags.Bit16 | LodGameFlags.Bit17 | LodGameFlags.Bit18 | LodGameFlags.Bit19 | LodGameFlags.Bit20;
            if ((f & (LodGameFlags.Bit14 | LodGameFlags.HasBrain)) != LodGameFlags.HasBrain && !Has(keeps) && !(Has(LodGameFlags.SimpleInTurns) && (uint)_processFrame % 30 == (uint)s.Id % 30)
                && ((s.Flags & HasCloth) == 0 || (s.Skips & LodSkips.Cloth) != 0 && (s.WaitsForTurn & 4) == 0)) r |= LodSkips.Simple2;
        }
        return r | Always(s);
    }

    // the rules of the game go on top of what the engine found
    private void Ask(LodState s, LodSkips game)
    {
        s.Skips = s.Skips & ~(LodSkips)0xf | game & (LodSkips)0xf; Clear(s, LodTurn.Simple);
        if ((Overruled & LodSkips.Cloth) != 0) { if ((s.Flags & ClothWaits) != 0 || (game & LodSkips.Cloth) != 0) s.Skips |= LodSkips.Cloth; else { s.Skips &= ~LodSkips.Cloth; _calculating[4]++; } s.HadTurn &= 0xfa; }
        var rest = Overruled & (LodSkips.SupportBones | LodSkips.Coarse); s.Skips = s.Skips & ~rest | game & rest;
        if ((s.GameFlags & LodGameFlags.HasBrain) == 0) return;       // getCalcSkipRescuePriority (0x7101709068)
        if ((s.Skips & LodSkips.MaySimple) == 0) _calculating[0]++; else Wait(s, LodTurn.Simple, 0);
    }

    // 0x710276fe28
    private static void OnTurn(LodState s, LodTurn kind)
    {
        if (kind == LodTurn.Simple) { if ((s.GameFlags & LodGameFlags.Bit11) == 0) return; s.GameFlags &= ~LodGameFlags.Bit11; } else if (kind != LodTurn.Cloth) return;
        s.Skips &= ~LodSkips.Simple2; s.HadTurn |= 4;
    }

    /// <summary>0x710276fe8c.</summary>
    private static LodSkips OwnSkips(LodState s) => (s.GameFlags & LodGameFlags.Bit21) != 0 ? LodSkips.Simple1 | LodSkips.Simple2 : 0;
}
