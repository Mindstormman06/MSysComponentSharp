using System.Numerics;
using MSysEngineSharp.Actors;
using MSysComponentSharp.AI;
using static MSysComponentSharp.LevelOfDetail.LodFlags;

namespace MSysComponentSharp.LevelOfDetail;

/// <summary>
/// Decides once per frame for all actors how much of each is calculated (engine::lod::LODModule::calc, 0x710077fa74), with the rules that the game adds (game::lod::LODCallback).
/// </summary>
public sealed partial class LodCalculation
{
    private List<LodState> _states = [];
    /// <summary>In the order in which they are looked at. Those that took over something for what they hang on come first in the next frame, then others that hang on something.</summary>
    public IReadOnlyList<LodState> States => _states;
    /// <summary>In onReset: at the end of the list.</summary>
    public void Add(LodState s) { _states.Remove(s); _states.Add(s); }
    public bool Remove(LodState s) => _states.Remove(s);

    /// <summary>+0x38: the cameras that count.</summary>
    public IList<LodView> Views { get; } = [];
    /// <summary>+0x158.</summary>
    public LodModes Modes { get; set; } = LodModes.Off;
    /// <summary>+0x88.</summary>
    public int Frame { get; internal set; }
    /// <summary>+0x8c: for how many actors the cloth moves, of those that are nearest. Outside of 0 to 6 it is 6.</summary>
    public int ClothCount { get; set; } = 3;
    /// <summary>+0x90: and for how many more it does in turns.</summary>
    public int ClothTurns { get; set; } = 6;
    /// <summary>+0x94.</summary>
    public float NearScale { get; set; } = 1;
    /// <summary>+0x9c: for each kind of turn and its two priorities, who is next.</summary>
    internal readonly int[] Next = new int[6];

    /// <summary>Makes what asks the graphics chip about an actor. Without it there is never an answer, and nothing counts as hidden.</summary>
    public Func<ActorBase, ILodOcclusion>? MakeOcclusion { get; set; }
    /// <summary>What another module or an event does before and after (+0xc8 and +0xe8).</summary>
    public event Action? Before; public event Action? After;

    private readonly List<LodState> _near0 = [], _near1 = [], _near2 = [];
    private readonly Turns[] _turns = new Turns[6]; private readonly int[] _calculating = new int[6];
    private int _processFrame;

    /// <param name="processFrame">Of the processes.</param><param name="paused">The actors do not calculate (the pause target "Custom_ActorCalc").</param>
    public void Calc(int processFrame, bool paused)
    {
        Before?.Invoke(); _processFrame = processFrame;
        if (_states.Count > 0 && Views.Count > 0)      // without a camera nothing at all changes
        {
            _near0.Clear(); _near1.Clear(); _near2.Clear(); List<LodState> alone = [], linked = [], reporting = [];
            foreach (var s in _states)
            {
                FindParent(s); Look(s); (s.IsLinked ? s.Parent is { } p && Is(p, TakesOver) ? reporting : linked : alone).Add(s);
            }
            foreach (var s in reporting)
            {
                var p = s.Parent!; p.Area = Math.Max(p.Area, s.Area); p.View = Math.Max(p.View, s.View);
                if (!float.IsNaN(s.Distance) && !((Real)p.Distance <= s.Distance)) p.Distance = s.Distance;
                TakeOver(p, s); ApplyParent(p, s); if (Is(p, HasCloth)) AddNear(p);
            }
            foreach (var s in linked) if (s.Parent is { } p) { TakeOver(p, s); ApplyParent(p, s); }
            if (!paused)
            {
                for (int k = 0; k < 6; k++) { _turns[k] = new(Next[k], (LodTurn)(k / 2) switch { LodTurn.Cloth => ClothTurns, LodTurn.Calc => 5, _ => SimpleTurns }); _calculating[k] = 0; }
                foreach (var s in alone) Judge(s);
                foreach (var s in reporting) JudgeLinked(s);
                foreach (var s in linked) JudgeLinked(s);
                for (int k = 0; k < 3; k++) TakeTurns((LodTurn)k);
                foreach (var s in reporting) Follow(s, OwnSkips(s));
                foreach (var s in linked) Follow(s, OwnSkips(s));
            }
            _states = [.. reporting, .. linked, .. alone]; Modes &= ~LodModes.ForgetOcclusion;
        }
        Frame++; After?.Invoke();
    }

    private static bool Is(LodState s, LodFlags f) => (s.Flags & f) != 0;
    private static void Put(LodState s, LodFlags f, bool on) => s.Flags = on ? s.Flags | f : s.Flags & ~f;

    // ---- what it hangs on ----
    private readonly HashSet<LodState> _seen = [];
    // The last one of the chain counts. Something that has no LOD component, or a chain that goes round, gives none, but it is linked all the same.
    private void FindParent(LodState s)
    {
        _seen.Clear(); _seen.Add(s); s.Parent = null; s.IsLinked = false;
        for (var at = s; ;)
        {
            var link = at.Own ?? at.Bound; if (link is { State.Parameters.IsNoAutoParentOnModelBind: true }) link = null;
            if (link is not { } l) { if (at != s) { s.Parent = at; s.IsLinked = true; } return; }
            s.IsLinked = true; if (!l.Counts || l.State == null || !_seen.Add(l.State)) return;
            at = l.State;
        }
    }

    // copyFromParent (0x710078582c): what is true for one that hangs on it is true for all of it
    private static void TakeOver(LodState p, LodState s)
    {
        var c = s.Flags; var f = p.Flags; bool Has(LodFlags x) => (c & x) != 0;
        if (Has(OwnCharacter)) f |= WithCharacter; else if (Has(WithCharacter)) f = f & ~OwnCharacter | WithCharacter; else f &= ~OwnCharacter;
        if (Has(OwnConst)) f |= WithConst; else if (Has(WithConst)) f = f & ~OwnConst | WithConst; else f &= ~OwnConst;
        f |= c & HasBodies; if (!Has(IsAttached)) f |= c & (BodyIsActive | BodyMoves | CharacterMoves);
        if (Has(CalcsNow) && (f & LeftOutInEvent) == 0) f |= CalcsNow;
        f |= c & (RunsEveryFrame | ClothWaits); if (Has(IsLifted | ChildIsLifted)) f |= ChildIsLifted; if ((c & (Needed | CanSkipCalc | ChildNeedsCalc)) != CanSkipCalc) f |= ChildNeedsCalc;
        p.Flags = f;
    }

    // ---- what is known about it ----
    private void Look(LodState s)
    {
        uint demand = s.Demand; bool counting = (demand & 6) != 0, busy; if (counting) { s.Demand = demand - 2; busy = true; } else busy = demand != 0;
        int why = 0; bool waits = counting; bool effects = HasBusyEffects(s);
        if (s.Event is { IsInEvent: true } e && (Is(s, CalcsInEvent) || e.CannotSkip))
        {
            if (e.NeedsAll) { s.Demand = s.Demand & ~6u | 4; waits = false; }
            why = 2; Put(s, LeftOutInEvent, false);
        }
        else
        {
            Put(s, LeftOutInEvent, s.Event is { IsInEvent: true });
            why = busy ? (demand & 1) != 0 ? 2 : 1 : !s.HasCalculated || s.Physics?.IsTied == true ? 1 : 0;
        }
        bool keepsCloth = !Is(s, CanSkipCloth) || Is(s, KeepsCloth) || Is(s, KeepsClothNear) && s.Area > 3;
        if (why != 0) { s.Flags |= CalcsNow; Put(s, ClothCalcsNow, keepsCloth || why == 2); s.Flags &= ~(ChildNeedsCalc | RunsEveryFrame | ChildIsLifted | HasEffects); }
        else
        {
            if (Is(s, PausesByItself)) { s.RequestPause(); s.Flags &= ~PausesByItself; }
            s.Flags &= ~(CalcsNow | ChildIsLifted | ChildNeedsCalc); Put(s, ClothCalcsNow, keepsCloth); Put(s, RunsEveryFrame, Is(s, IsLifted) || effects || s.Bound != null); Put(s, HasEffects, effects);
        }
        if (Is(s, ClothWaits)) Put(s, ClothWaits, waits);
        Put(s, WithCharacter | OwnCharacter, Is(s, IsCharacter)); Put(s, WithConst | OwnConst, Is(s, IsConst)); LookAtBodies(s);
        if (!IsLookedAt(s)) return;
        var shape = Shape.Of(s); if (!shape.IsKnown) { AddNearest(s); return; }
        Place(s, shape); AddNearest(s);
    }
    private void AddNearest(LodState s)
    {
        if (!Is(s, HasCloth) || s.Parameters?.IsAlwaysClothSkip == true || Is(s, ClothWaits)) return;
        if ((s.Flags & (SkipsClothIfFar | ClothCalcsNow)) == SkipsClothIfFar && (Real)s.Distance >= 3600f) return;
        if (s.IsDrawable && (s.PauseMask >> 5 & 1) == 0 && s.Physics?.HasBit6 != true) AddNear(s);
    }

    private static bool HasBusyEffects(LodState s) => s.Parameters?.IgnoreProhibitionByXLink != true && s.XLink is { IsIgnored: false, IsBusy: true };

    // 0x7100786f8c and what is written out in calc: 3 cm or 0.3 degrees per frame, or away from the actor by more than 1 cm
    // What is not a number counts as outside.
    private static bool Outside(float v, float by) => !((Real)v >= -by && (Real)v <= by);
    private static bool Outside(Vector3 v, float by) => Outside(v.X, by) || Outside(v.Y, by) || Outside(v.Z, by);
    private static bool IsAway(ILodBody b, LodState s)
    {
        var x = b.Transform; var y = s.Transform; static bool D(float a, float b) => Outside((Real)a - b, 0.01f);
        return D(x.R00, y.R00) || D(x.R01, y.R01) || D(x.R02, y.R02) || D(x.R10, y.R10) || D(x.R11, y.R11) || D(x.R12, y.R12) || D(x.R20, y.R20) || D(x.R21, y.R21) || D(x.R22, y.R22)
            || D(x.Position.X, y.Position.X) || D(x.Position.Y, y.Position.Y) || D(x.Position.Z, y.Position.Z);
    }
    private static bool HasSpeed(ILodBody b) => b.IsActive && (Outside(b.Velocity, 0.03f) || Outside(b.AngularVelocity, 0.005f));
    private static bool Moves(ILodBody b, LodState s, bool withPlace) => HasSpeed(b) || withPlace && IsAway(b, s);

    private static void LookAtBodies(LodState s)
    {
        var set = s.Physics is { HasBodies: true } p ? p : null; var character = set?.Character; var body = character?.Body; bool byActive = Is(s, ActiveIsMoving);
        bool moves = false;
        if (body != null && Is(s, IsCharacter) && !Is(s, CharacterStands))
            moves = character!.IsPlainBody ? byActive ? body.IsActive : Moves(body, s, true)
                : (Real)character.Speed > 0f || Outside(character.Velocity, 0.005f) || character.IsInFirstState && !body.IsFixed && !body.IsKeyframed;
        Put(s, CharacterMoves, moves);
        bool any = false, active = false, moved = false;
        if (!Is(s, IsCharacter | IsConst) && set != null)
        {
            if (body != null) { any = true; active = body.IsActive; moved = byActive ? active : Moves(body, s, true); }
            var main = set.MainBody; bool keyframed = s.Parameters?.IsCheckKinematicRigidBodyMove != false;
            for (int g = 0; g < set.Bodies.Count && !(active && moved); g++)
                for (int i = 0; i < set.Bodies[g].Count && !(active && moved); i++)
                {
                    var b = set.Bodies[g][i]; bool free = !b.IsFixed && !b.IsKeyframed; if (free) { active |= b.IsActive; any = true; } else if (!keyframed) continue;
                    if (moved) continue;
                    moved = byActive ? b.IsActive : !Is(s, ChecksTrackingBone) ? HasSpeed(b) || b == main && IsAway(b, s) : Moves(b, s, b == main && (free || !set.FollowsBone(g, i)));
                }
        }
        Put(s, HasBodies, any); Put(s, BodyIsActive, active); Put(s, BodyMoves, moved);
    }

    // ---- where it is ----
    // a ball, and a cylinder that stands. Both are a little larger than the box of the actor.
    private readonly record struct Shape(Vector3 Center, float Radius, Vector3 Middle, float Side, float Height)
    {
        public bool IsKnown => !float.IsNaN(Center.X) && !float.IsNaN(Center.Y) && !float.IsNaN(Center.Z);
        public static Shape Of(LodState s)
        {
            var (min, max) = s.Bounds; var t = s.Transform; Vector3 at = t.Position, scale = s.Scale;
            if ((Real)max.X < min.X || (Real)max.Y < min.Y || (Real)max.Z < min.Z) return new(at, 0, at, 0, 0);
            var p = s.Parameters; Real wide = p?.ActorRadiusScale ?? 1, high = p?.ActorHeightScale ?? 1; var offset = p?.ActorPositionOffset ?? default; if (float.IsNaN(t.R00)) t = Transform.Identity;
            Real cx = ((Real)min.X + max.X) * 0.5f, cy = ((Real)min.Y + max.Y) * 0.5f, cz = ((Real)min.Z + max.Z) * 0.5f, ox = offset.X, oy = offset.Y, oz = offset.Z;
            Vector3 middle = ox == 0f && oy == 0f && oz == 0f ? new(cx, cy, cz)
                : new(cx + (ox * t.R00 + oy * t.R01 + oz * t.R02), cy + (ox * t.R10 + oy * t.R11 + oz * t.R12), cz + (ox * t.R20 + oy * t.R21 + oz * t.R22));
            middle = new((Real)at.X + (Real)middle.X * scale.X, (Real)at.Y + (Real)middle.Y * scale.Y, (Real)at.Z + (Real)middle.Z * scale.Z); var center = middle;
            if (s.Occlusion == null || p?.UseOcclusionQuerySphere == true)
            {
                Real x = cx + ox, y = cy + oy, z = cz + oz;
                center = new((Real)at.X + (Real)scale.X * (x * t.R00 + y * t.R01 + z * t.R02), (Real)at.Y + (Real)scale.Y * (x * t.R10 + y * t.R11 + z * t.R12), (Real)at.Z + (x * t.R20 + y * t.R21 + z * t.R22) * scale.Z);
            }
            Real hx = ((Real)max.X - min.X) * 0.5f * scale.X, hz = ((Real)max.Z - min.Z) * 0.5f * scale.Z, flat = hx * hx + hz * hz, dy = (Real)max.Y - min.Y, hy = (Real)scale.Y * dy * 0.5f;
            bool tight = Is(s, TightBox); Real height = high * (dy * scale.Y); if (!tight) height += 1.4f;
            return new(center, (wide <= high ? high : wide) * Real.Sqrt(flat + hy * hy), middle, wide * Real.Sqrt(flat) + (tight ? 0.555f : 1.4f), height);
        }
    }

    private static Real Square(Vector3 a, Vector3 b) { Real x = (Real)a.X - b.X, y = (Real)a.Y - b.Y, z = (Real)a.Z - b.Z; return x * x + y * y + z * z; }
    private static Real Larger(Real a, Real b) => a <= b ? b : a;

    private void Place(LodState s, in Shape shape)
    {
        var p = s.Parameters; Real outside = p?.ForbidPushJobRadiusOutsideView ?? 0; bool isOutside = true, asks = true, areas = p?.UseAreaJudge == true; byte area = 0, view = 0;
        float distance = float.NaN; Real side = 0f, top = 0f, size = 0f, seen = (Real)s.DisplayDistance * s.DisplayDistance, r = shape.Radius;
        foreach (var v in Views)
        {
            Real d = 0f; if (!float.IsNaN(v.Position.X)) { d = Square(v.Position, shape.Center); if (!((Real)distance <= d)) distance = d; }
            if (0f < outside && v.Frustum is { } f) isOutside &= !f.IsInside(shape.Center, outside);
            if (!areas) continue;
            if ((Modes & LodModes.AllNear) != 0) { asks = false; area = 5; view = 3; continue; }
            if (Is(s, AlwaysFar)) { area = view = 1; continue; }
            Real near = p!.AreaNearDistance; if (Is(s, ScalesNear)) near *= NearScale; near = r + near; near *= near; Real middle = r + (Real)p.AreaNearDistance * (float)p.AreaMiddle0DistanceScale;
            area = Math.Max(area, d < near ? (byte)5 : d < middle * middle ? (byte)4 : !(seen <= d) ? (byte)3 : !(seen + seen + seen + seen <= d) ? (byte)2 : (byte)1);
            bool inside = v.Frustum == null; if (v.Frustum is { } frustum) { inside = frustum.IsInside(shape.Center, r); view = inside ? (byte)3 : Math.Max(view, (byte)1); }
            asks = asks && (inside || !v.IsLayerCamera) && (!v.IsLayerCamera || near <= d) && s.Occlusion != null && Reaches(v, shape, p.UseOcclusionQuerySphere, near, ref side, ref top, ref size);
        }
        s.SetInterval(GetInterval(s, outside, isOutside, distance, out bool always), always, (uint)_processFrame);
        if (!areas) return;
        if ((Modes & LodModes.AllNear) == 0 && s.Occlusion is { } query && shape.Side != 0)
        {
            bool may = !Is(s, NoOcclusion), submits = asks && may;
            if (submits) { if (p!.UseOcclusionQuerySphere) query.SubmitBall(shape.Center, shape.Radius); else query.SubmitBox(shape.Middle, shape.Side, shape.Height); }
            UpdateOcclusion(s, query.Calc(), side, top, size); if (submits) { s.OcclusionSide = side; s.OcclusionTop = top; }
            if (may && view == 3 && area != 5) view = Is(s, Seen) || (uint)(Frame - s.OcclusionFrame) >= 3 ? (byte)3 : (byte)2;
        }
        s.Area = area; s.View = view; s.Distance = distance;
    }

    // Whether it is worth to ask the graphics chip, and how far the actor goes into the picture.
    private static bool Reaches(LodView v, in Shape shape, bool ball, Real near, ref Real side, ref Real top, ref Real size)
    {
        void Take((Real Side, Real Top, Real Size) d, ref Real a, ref Real b, ref Real c) { a = Larger(d.Side, a); b = Larger(d.Top, b); c = Larger(d.Size, c); }
        if (ball)
        {
            if (float.IsNaN(v.LayerPosition.X)) v.LayerPosition = default; Real d = Square(v.LayerPosition, shape.Center); if (!v.IsLayerCamera && d < near) return false;
            if (v.LayerFrustum is not { } f) return true; if ((Real)shape.Radius * (1f / Real.Sqrt(d)) / f.Scale >= 1.3f || f.Depths(shape.Center, (Real)shape.Radius + -0.01f) is not { } depths) return false;
            Take(depths, ref side, ref top, ref size); return true;
        }
        if (!v.IsLayerCamera && !float.IsNaN(v.LayerPosition.X) && !(near <= Square(v.LayerPosition, shape.Middle))) return false;
        if (v.LayerFrustum is not { } frustum) return true; Real w = shape.Side, h = shape.Height; var m = shape.Middle;
        if (!(w + w <= h)) { if (frustum.Depths(m, h * 0.5f + -0.01f) is not { } all) return false; Take(all, ref side, ref top, ref size); return true; }
        Real up = h * 0.5f - w + -0.01f, by = w + -0.01f; var upper = frustum.Depths(m with { Y = up + m.Y }, by); var lower = frustum.Depths(m with { Y = (Real)m.Y - up }, by);
        if (upper == null && lower == null) return false; Take(upper ?? default, ref side, ref top, ref size); Take(lower ?? default, ref side, ref top, ref size); return true;
    }

    // updateOcclusion (0x710248c1cc). Once something comes much further into the picture, an answer from before does not count any more.
    private void UpdateOcclusion(LodState s, bool? answer, Real side, Real top, Real size)
    {
        bool Grew(Real now, Real before) => !(now <= before) && !((now - before) * size <= 0.05f);
        if ((Modes & LodModes.ForgetOcclusion) != 0 || Grew(side, s.OcclusionSide) || Grew(top, s.OcclusionTop)) { s.OcclusionFrame = 0; return; }
        if (answer is { } seen) { s.OcclusionFrame = Frame; Put(s, Seen, seen); }
    }

    private byte GetInterval(LodState s, Real outside, bool isOutside, float distance, out bool always)
    {
        always = (Modes & LodModes.NoInterval) != 0 || Is(s, CalcsNow | RunsEveryFrame); if (always || Is(s, IsLifted | ChildIsLifted)) return 1;
        if (!Is(s, NoOwnInterval) && outside > 0f && isOutside || Is(s, NoJobs)) return 0; if (Is(s, NoOwnInterval) || !s.IsFar(distance)) return 1;
        int n = s.Parameters!.ForbidPushJobBlank; return n == 0 ? (byte)0 : n is >= 2 and <= 0xff ? (byte)n : (byte)2;
    }

    // ---- the nearest ones, whose cloth moves ----
    private (List<LodState> List, int Room) NearOf(LodState s) => s.Parameters?.ClothSkipNearestPriority switch { 1 => (_near1, 1), 2 => (_near2, 1), _ => (_near0, ClothCount is >= 0 and <= 6 ? ClothCount : 6) };
    // those that have to move it come first, the furthest ones of them before the others
    private static float Rank(LodState s) => !Is(s, ClothCalcsNow) ? s.Distance : float.IsNaN(s.Distance) || s.Distance == 0 ? float.MinValue : -1f / (Real)s.Distance;

    // 0x7100786d30
    private void AddNear(LodState s)
    {
        var (list, room) = NearOf(s); Real rank = Rank(s); if (room == 0 || float.IsNaN(rank)) return; static Real Known(LodState o) => float.IsNaN(Rank(o)) ? 0 : Rank(o);
        if (list.Count == room && Known(list[^1]) <= rank) return;
        int place = list.Count, old = list.IndexOf(s); if (old == 0) return; int end = old < 0 ? list.Count : old; for (int i = 0; i < end; i++) if (rank < Known(list[i])) { place = i; break; }
        if (old >= 0) { if (place == list.Count) return; list.RemoveAt(old); } else if (list.Count == room) list.RemoveAt(list.Count - 1);
        list.Insert(place, s);
    }

    // ---- what it leaves out ----
    private bool OnlySome(LodState s, int every) => every > 1 && (uint)(s.Id - _processFrame) % (uint)every != 0;

    private void Judge(LodState s)
    {
        if (!Begin(s)) { SetSupportBones(s); SetCloth(s); WaitForCalc(s); Ask(s, GetSkips(s)); return; }
        var p = s.Parameters; int c = s.Class; var f = s.Flags; bool skips, all;
        bool still = c switch
        {
            0 or 1 => true, 4 when (f & WithCharacter) != 0 => true,
            2 => (~f & (OwnConst | HasNoBones)) != 0 || p is { } q && (Real)q.ForbidCalcSkipInFrontViewDist > 0f && (Real)s.Distance <= (Real)q.ForbidCalcSkipInFrontViewDist * q.ForbidCalcSkipInFrontViewDist, _ => false,
        };
        if (still || c != 2 && (f & (BodyIsActive | OwnConst | IsCharacter)) == BodyIsActive && (f & BodyMoves) != 0) skips = all = OnlySome(s, p?.CalcIntervalOnCalcSkipForce ?? 0);
        else { skips = true; all = c == 2 || (f & (BodyIsActive | OwnConst | IsCharacter)) != BodyIsActive; }
        var k = s.Skips & ~(LodSkips.Calc | LodSkips.Physics | LodSkips.Effects | LodSkips.Coarse | LodSkips.Draw);
        if (skips) k |= LodSkips.Calc; if (all) k |= LodSkips.Physics; if (p?.EnableXLinkSkip != false && (f & HasEffects) == 0 && skips && c is 4 or 6 && OnlySome(s, 5)) k |= LodSkips.Effects;
        if (c != 1) k |= LodSkips.Coarse; if ((f & CanSkipDraw) != 0 && c is 5 or 6) k |= LodSkips.Draw;
        s.Skips = k; Clear(s, LodTurn.Calc); SetSupportBones(s); WaitForCalc(s); SetCloth(s); Ask(s, GetSkipsWhenFree(s));
    }
    // what hangs on another one goes by that one for its calculation
    private void JudgeLinked(LodState s) { bool free = Begin(s); SetSupportBones(s); SetCloth(s); Ask(s, free ? GetSkipsWhenFree(s) : GetSkips(s)); }

    // False: it is clear already, since it has to calculate, or since all leave out what they can
    private bool Begin(LodState s)
    {
        if ((Modes & LodModes.AllSkip) != 0 && s.IsFree) s.Skips |= (LodSkips)0x1d9f; else if ((Modes & LodModes.Off) != 0 || !s.IsFreeNow) s.Skips &= (LodSkips)0xe260; else return true;
        s.HadTurn = s.WaitsForTurn = 0; return false;
    }
    private void SetSupportBones(LodState s)
    {
        bool on = !Is(s, ClothCalcsNow) && (Is(s, ClothWaits) || s.Class != 1 && Is(s, HasSupportBones)); s.Skips = on ? s.Skips | LodSkips.SupportBones : s.Skips & ~LodSkips.SupportBones;
    }
    private void SetCloth(LodState s)
    {
        if (!Is(s, HasCloth)) return; if ((Modes & LodModes.Off) != 0) { s.Skips &= ~LodSkips.Cloth; s.HadTurn &= 0xfb; return; }
        if ((Overruled & LodSkips.Cloth) != 0) return;
        s.HadTurn &= 0xfb;
        if ((s.Skips & LodSkips.Calc) == 0 && (Is(s, ClothCalcsNow) || NearOf(s).List.Contains(s))) { s.Skips = Is(s, ClothWaits) ? s.Skips | LodSkips.Cloth : s.Skips & ~LodSkips.Cloth; _calculating[4]++; return; }
        bool calcs = (s.Skips & LodSkips.Calc) == 0; s.Skips |= LodSkips.Cloth; if (calcs && !Is(s, ClothWaits) && Is(s, CanRescueCloth) && s.Class is 1 or 2) Wait(s, LodTurn.Cloth, 0);
    }
    private void WaitForCalc(LodState s)
    {
        if (Is(s, NoCalcRescue) || s.Parameters is not { } p || (uint)p.CalcSkipRescuePriority >= 4) return; int priority = p.CalcSkipRescuePriority > 1 ? 0 : p.CalcSkipRescuePriority;
        if ((s.Skips & LodSkips.Calc) == 0) { _calculating[2 + priority]++; return; }
        if (!(s.Class is 3 or 5 || s.Class == 6 && p.EnableRescueInOutsideViewFar)) return;
        if (!Is(s, NoDistanceRescue) && p.EnableRescueDistanceLimit && !((Real)s.Distance < (Real)p.CalcSkipRescueDistance * p.CalcSkipRescueDistance)) return;
        Wait(s, LodTurn.Calc, priority);
    }

    // ---- those that are left out calculate in turns ----
    private sealed class Turns(int start, int room)
    {
        public int Start => start; public int Room => room; public int Count; public readonly LodState?[] First = new LodState?[6], FromStart = new LodState?[6];
        public void Add(LodState s) { if (Count < room) First[Count > 5 ? 0 : Count] = s; int k = Count - start; if (Count >= start && Count < room + start) FromStart[k > 5 ? 0 : k] = s; Count++; }
    }
    private void Wait(LodState s, LodTurn kind, int priority) { s.WaitsForTurn |= (byte)(1 << (int)kind); _turns[(int)kind * 2 + priority].Add(s); }
    private static void Clear(LodState s, LodTurn kind) { byte bit = (byte)~(1 << (int)kind); s.HadTurn &= bit; s.WaitsForTurn &= bit; }

    private void TakeTurns(LodTurn kind)
    {
        int calculating = _calculating[(int)kind * 2] + _calculating[(int)kind * 2 + 1];
        for (int priority = 0; priority < 2; priority++)
        {
            int k = (int)kind * 2 + priority; var t = _turns[k]; if (t.Room == 0) continue; int room = Math.Max(t.Room - calculating, 1), taken = 0;
            for (int i = 0; i < t.Count - t.Start && taken < room; i++, taken++) Give(t.FromStart[i > 5 ? 0 : i]!, kind);
            for (int i = 0; i < Math.Min(t.Count, t.Start) && taken < room; i++, taken++) Give(t.First[i > 5 ? 0 : i]!, kind);
            Next[k] = t.Count < 1 ? 0 : (Next[k] + taken) % t.Count; calculating += taken;
        }
    }
    private void Give(LodState s, LodTurn kind)
    {
        s.Skips &= ~(kind switch { LodTurn.Simple => LodSkips.MaySimple, LodTurn.Calc => LodSkips.Calc | LodSkips.Effects | LodSkips.Physics, _ => LodSkips.Cloth }); s.HadTurn |= (byte)(1 << (int)kind); OnTurn(s, kind);
    }

    // 0x71007850c8: what hangs on another one calculates if that one does
    private static void Follow(LodState s, LodSkips own)
    {
        const LodSkips calc = LodSkips.Calc | LodSkips.Physics; if (s.Parent is not { } p) { Clear(s, LodTurn.Calc); s.Skips &= ~(calc | LodSkips.Simple1 | LodSkips.Simple2 | LodSkips.Area); return; }
        bool apart = Is(p, LeftOutInEvent) || Is(s, FollowsParent) && Is(p, IsRidden); var mask = apart ? LodSkips.Area : LodSkips.Area | LodSkips.Simple1 | LodSkips.Simple2; Clear(s, LodTurn.Calc); s.Skips &= ~calc;
        if (!apart || s.IsFreeNow) { if ((p.Skips & LodSkips.Calc) != 0) s.Skips |= calc; s.HadTurn |= (byte)(p.HadTurn & 2); s.WaitsForTurn |= (byte)(p.WaitsForTurn & 2); }
        s.Skips = s.Skips & ~(mask & ~own) | p.Skips & mask & ~own; s.Skips &= ~(mask & own & ~p.Skips);
    }
}
