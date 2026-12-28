using System.Numerics;
using MSysROMSharp.Actor;
using MSysEngineSharp.Actors;
using MSysEngineSharp.Game.Actors;
using MSysComponentSharp.AI;
using static MSysComponentSharp.LevelOfDetail.LodFlags;

namespace MSysComponentSharp.LevelOfDetail;

/// <summary>
/// How much of an actor is calculated (engine::component::LODComponent): what is known about it, and what comes out of that.
/// <see cref="LodCalculation"/> works on all of them once per frame.
/// </summary>
public abstract class LodState(LodParameters? parameters)
{
    /// <summary>+0x18. Null: the actor has none, and then it is as with the defaults in most places.</summary>
    public LodParameters? Parameters { get; } = parameters;

    // ---- the actor ----
    public abstract int Id { get; }
    /// <summary>It is there and calculates (state 4), or is paused (5).</summary>
    public abstract bool IsCalculating { get; } public abstract bool IsPaused { get; }
    public abstract Transform Transform { get; } public abstract Vector3 Scale { get; } public abstract BoundingBox Bounds { get; }
    public abstract bool IsDrawable { get; }
    /// <summary>The low bits of +0x4b0: each part of the frame has run at least once.</summary>
    public abstract bool HasCalculated { get; }
    public abstract uint PauseMask { get; }
    /// <summary>+0x440, bits 12, 13 and 24.</summary>
    public abstract bool PauseMaskChanged { get; } public abstract void WaitForPauseMask(); public abstract void SetSkipsEffects(bool on);
    /// <summary>Takes back a pause for reason 0 (<see cref="LodParameters.IsAutoPause"/>).</summary>
    public abstract void RequestPause();
    /// <summary>How often the job runs: 0 never, 1 in every frame. Null: there is no such job.</summary>
    public abstract byte? GetInterval(int job); public abstract void SetInterval(int job, byte interval); public abstract byte GetOffset(int job);
    /// <summary>The time of this frame, with the rate of the actor.</summary>
    public abstract float FrameTime { get; }
    /// <summary>The components of the actors that it waits for in the frame. Null: one has none.</summary>
    public abstract IEnumerable<LodState?> Dependents { get; }
    /// <summary>What it hangs on (+0x60), or what its model is bound to. Null: nothing. The state is null if that one has no LOD component, or is no actor that can calculate.</summary>
    public abstract LodLink? Own { get; } public abstract LodLink? Bound { get; }

    // ---- other components ----
    public abstract ILodPhysics? Physics { get; } public abstract ILodModel? Model { get; } public abstract ILodXLink? XLink { get; } public abstract ILodEventMember? Event { get; }

    /// <summary>engine::lod::OcclusionQuery::initialize.</summary>
    protected abstract ILodOcclusion MakeOcclusion();
    /// <summary>+0x2e of component 77. 1: it calculates only the least, 2: it does not. Other: the rules decide. Null: there is no such component.</summary>
    public abstract int? SimpleMode { get; }

    // ---- its own ----
    /// <summary>+0xb0.</summary>
    public LodFlags Flags { get; set; }
    public LodGameFlags GameFlags { get; set; }
    /// <summary>+0xbc.</summary>
    public LodSkips Skips { get; internal set; }
    /// <summary>+0xbe and +0xbf: for each <see cref="LodTurn"/> whether it was its turn, and whether it waits for it.</summary>
    public byte HadTurn { get; internal set; } public byte WaitsForTurn { get; internal set; }
    /// <summary>+0xac. 5 is near, 4 to 1 are further and further away. 0: not looked at.</summary>
    public byte Area { get; internal set; }
    /// <summary>+0xad. 1: not in the picture. 2: behind something. 3: visible.</summary>
    public byte View { get; internal set; }
    /// <summary>+0x84: the square of how far away it is. NaN: not known.</summary>
    public float Distance { get; internal set; } = float.NaN;
    /// <summary>+0x58: how far away it can be seen, from the table of the actors.</summary>
    public float DisplayDistance { get; internal set; }
    /// <summary>+0xae and +0xaf.</summary>
    public byte Interval { get; internal set; } = 1; public byte DefaultInterval { get; internal set; }
    /// <summary>+0x82 and +0x83.</summary>
    public byte Jobs { get; internal set; } public byte DefaultJobs { get; internal set; }
    /// <summary>+0x90. Bits 1 and 2 count frames in which it calculates fully. The others are reasons for that, which stay (<see cref="KeepCalculating"/>). They are set from any thread.</summary>
    public uint Demand { get => _demand; internal set => _demand = value; } private uint _demand;
    /// <summary>+0x88 and +0x8c: for how long it has been there, and for how long its jobs were not off.</summary>
    public float Time { get; internal set; } public float CalcTime { get; internal set; }
    /// <summary>+0x98.</summary>
    public ILodOcclusion? Occlusion { get; internal set; }
    /// <summary>+0xa0, +0xa4 and +0xa8: how far it was in the picture when the graphics chip was asked last, and the frame of the last answer.</summary>
    public float OcclusionSide { get; internal set; } public float OcclusionTop { get; internal set; } public int OcclusionFrame { get; internal set; }
    /// <summary>+0xb8.</summary>
    public virtual uint PushedPause { get; internal set; }
    /// <summary>+0x78: what carries it, or what that one hangs on, and so on up to the last one.</summary>
    public LodState? Parent { get; internal set; }
    internal bool IsLinked;

    protected bool Is(LodFlags f) => (Flags & f) != 0;
    private void Put(LodFlags f, bool on) => Flags = on ? Flags | f : Flags & ~f;

    /// <summary>It may leave out its calculation, and nothing speaks against it.</summary>
    internal bool IsFree => (Flags & (Needed | CanSkipCalc | ChildNeedsCalc)) == CanSkipCalc;
    internal bool IsFreeNow => (Flags & (Needed | CanSkipCalc | ChildNeedsCalc | CalcsNow)) == CanSkipCalc;

    /// <summary>0: not known. 1: near. 2: visible. 3: behind something. 4: visible, but very far. 5: not in the picture. 6: that, and far.</summary>
    public int Class => Area == 0 || View == 0 ? 0 : Area == 5 ? 1 : View == 1 ? Area < 3 ? 6 : 5 : View == 2 ? 3 : Area == 1 ? 4 : 2;

    /// <summary>setUserFlag (0x71006858a4): from now on it calculates, for this reason (0 to 28).</summary>
    public void KeepCalculating(int reason) => Interlocked.Or(ref _demand, 1u << (reason + 3 & 0x1f));
    /// <summary>unsetUserFlag (0x7100e79014): that reason is gone.</summary>
    public void StopCalculating(int reason) => Interlocked.And(ref _demand, ~(1u << (reason + 3 & 0x1f)));
    /// <summary>disableModelOnlyLOD (0x7100842d10): it calculates for two frames at least.</summary>
    public void CalculateNow() => Demand = Demand & ~6u | 4;

    // ---- set up ----
    /// <summary>postInitialize (0x7100a2a604).</summary>
    /// <param name="hasPlacementGroup">+0xac of the PreActor is not -1: its map says that it stands on something and moves with it.</param>
    public void Initialize(float displayRadius, ApplyScaleType scale, bool hasPlacementGroup, ActorComponents game)
    {
        if (Parameters is not { } p) return; DisplayDistance = LodScale.Apply(displayRadius, Scale, scale);
        if (Model?.Bones is not { } bones) Flags |= HasNoBones; else Put(HasMoreBones, bones >= 1);
        var body = Physics is { HasBodies: true } set ? set : null; bool character = false;
        if (body == null) Flags &= ~(IsCharacter | IsConst | HasCloth);
        else
        {
            Put(HasCloth, body.HasCloth); Put(HasSupportBones, body.HasSupportBones); character = body.Character != null; Put(IsCharacter, character);
            bool still = !character && (body.MainBody is { } main ? main.IsFixed : body.IsFixed);
            if (!still) Flags &= ~IsConst; else if (!body.HasCloth) Flags |= IsConst; else { Flags &= ~IsConst; if (!Is(HasMoreBones)) Flags |= CanRescueCloth; }
        }
        void Choose(int value, LodFlags f) { if (value != 0) Put(f, value == 2); }
        Choose(p.IsCharacter, IsCharacter); Choose(p.IsConstActor, IsConst); Put(UsesPhysicsPause, p.UsePhysicsPause == 2 || p.UsePhysicsPause != 1 && character);
        Put(ActiveIsMoving, p.UseActiveAsMoving); Put(ChecksTrackingBone, p.CheckMainRigidBodyTrackingBone); Choose(p.EnableClothSkipRescue, CanRescueCloth);
        Put(SkipsClothIfFar, p.IsClothSkipForceIfDistant == 2 || p.IsClothSkipForceIfDistant != 1 && !Is(CanRescueCloth));
        if (p.UseAreaJudge && p.UseOcclusionQuery != 1 && (p.UseOcclusionQuery == 2 || Model?.IsDrawn == true)) Occlusion = MakeOcclusion();
        Put(CanSkipCalc, p.EnableCalcSkip == 2 || p.EnableCalcSkip != 1 && !hasPlacementGroup); Put(CanSkipCloth, p.EnableClothSkip != 1); Put(CanSkipDraw, p.EnableDrawSkip == 2); Put(CalcsInEvent, p.IsAlwaysDisableInEventMember);
        Jobs = p.Jobs; DefaultJobs = p.DefaultJobs; DefaultInterval = (byte)Math.Clamp(p.DefaultBlank, 0, 0x40); SetGameFlags(game);
    }

    /// <summary>What the game asks the actor for (updateUserFlags).</summary>
    /// <param name="IsHeld">Component 136 has something, or is in its state 3.</param><param name="HasAttention">Component 38 has a kind other than 0x10000000000000.</param><param name="IsForSale">A link with that name.</param>
    public readonly record struct ActorComponents(GameLodParameters Parameters, bool Has9, bool Has31, bool HasBrain, bool Has60, bool Has117, bool IsHeld, bool HasAttention, bool IsForSale);

    /// <summary>game::lod::LODCallback::updateUserFlags (0x7101708844).</summary>
    public void SetGameFlags(in ActorComponents c)
    {
        var p = c.Parameters; LodGameFlags f = (c.Has117 ? LodGameFlags.Has117 : 0) | (c.HasBrain ? LodGameFlags.HasBrain : 0);
        bool never = p.CalcSkipInFrontEnable switch
        {
            0 => c.Has117 || Physics == null || (!Physics.HasBodies || Physics.MainBody == null) && c.Has9 && Model?.IsDrawn != true, 1 => true, _ => false,
        };
        if (never) f |= LodGameFlags.NeverSimple;
        else
        {
            bool front = p.AlwaysCalcSkipInFront switch { 0 => !(c.HasBrain || c.Has9 || c.IsHeld || c.HasAttention) || c.IsForSale, 2 => true, _ => false };
            if (front) f |= LodGameFlags.SimpleInFront; if (p.UseCalcSkipInFrontInterval) f |= LodGameFlags.SimpleInTurns;
        }
        Put(ScalesNear, c.Has31); if (c.Has31 || c.Has60) f |= LodGameFlags.AlwaysJudged;
        if (p.IsEnemyForCalcSkipInFront == 2 || p.IsEnemyForCalcSkipInFront == 0 && c.HasBrain && !c.Has31) f |= LodGameFlags.IsEnemy;
        if (p.IsNoBgUpdateEntityWorld) f |= LodGameFlags.KeepsPostCalc; if (p.IgnoreLODDisableOnAreaCulling) f |= LodGameFlags.IgnoresAreaCulling; GameFlags = f;
    }

    /// <summary>onReset (0x7100d39708), without the list.</summary>
    public void Reset()
    {
        Flags &= (LodFlags)0xbffdfffeffffbbf0; Put(PausesByItself, Parameters?.IsAutoPause == true); CalcTime = Time = 0; Distance = float.NaN; Area = View = 0;
        Put(OwnJobsAreOff, Is(NoOwnJobs)); Put(IntervalIsOld, DefaultJobs != 0); Interval = 1; PushedPause = 0; Skips = 0; HadTurn = WaitsForTurn = 0;
        bool waits = Parameters?.IsClothSkipKeepAtInit == 2 && Is(CanSkipCloth); if (waits) Skips |= LodSkips.Cloth | LodSkips.SupportBones;
        Put(ClothWaits, waits); Demand = Demand & ~6u | 2;
    }

    // ---- in which frames its jobs run ----
    /// <summary>isForbidPushJob (0x710074f524): it is so far away that they do not run in every frame.</summary>
    internal bool IsFar(float square)
    {
        if (Parameters is not { } p) return false; if (p.AlwaysForbidPushJob) return true; if ((Real)p.ForbidPushJobDistance <= 0f) return false;
        return float.IsNaN(square) || Real.Sqrt(square) > (Real)LodScale.Apply(p.ForbidPushJobDistance, Scale, p.ForbidPushJobScale);
    }

    /// <summary>setCalcInterval (0x7100dde8e0).</summary>
    /// <param name="interval">0: never. 1: in every frame.</param><param name="always">All jobs run, also those that the actor mostly leaves out.</param><param name="frame">Of the processes.</param>
    internal void SetInterval(byte interval, bool always, uint frame)
    {
        const LodFlags Changes = LodFlags.LaterJobsAreOff | SkipsThisCalc | IntervalIsOld; bool own = !Is(NoOwnJobs) && !always; int mostly = own ? DefaultJobs : 0;
        if (Is(Changes) || !Is(OwnJobsAreOff) != own || Interval != interval)
        {
            Interval = interval; Set(Jobs, interval); if (Is(LodFlags.LaterJobsAreOff)) Set(~Jobs, 1);
            if (mostly != 0 && interval != 0 && (DefaultInterval == 0 || interval < DefaultInterval)) Set(mostly, DefaultInterval);
        }
        Flags &= ~Changes; Put(OwnJobsAreOff, !own); var before = Skips; bool first = false, judged = true;
        if (Interval == 0) { first = (Jobs & 1) != 0; JobsAreOff(); }
        else if (mostly == 0 && Interval == 1) { Skips &= ~LodSkips.Jobs; judged = false; }
        else if (mostly != 0 && DefaultInterval == 0) { first = (mostly & 1) != 0; JobsAreOff(); }
        else
        {
            int mask = Jobs | mostly; bool all = true; for (int k = 0; k < 4 && all; k++) if ((mask >> k & 1) != 0) all = RunsIn(k, frame + 1);
            first = (mask & 1) != 0 && !RunsIn(0, frame + 1);
            if (!all) JobsAreOff();
            else { if (!Is(IsCharacter) && !IsConstWithAll()) Flags |= BodyIsActive | BodyMoves; Skips &= ~LodSkips.Jobs; }
        }
        if (judged && first && PauseMaskChanged) { SetInterval(0, 1); Flags |= SkipsThisCalc; }
        if (!Is(KeepTime))
        {
            if (Is(ClearTime)) Time = 0; if (Is(ClearCalcTime)) CalcTime = 0; Real t = FrameTime; Time = t + Time;
            if ((PushedPause & 0x100) == 0 && (before & LodSkips.Jobs) == 0) CalcTime = t + CalcTime; Flags &= ~(ClearTime | ClearCalcTime);
        }
        else Flags &= ~KeepTime;
        SetSkipsEffects((Skips & LodSkips.Effects) != 0);
    }
    private void Set(int jobs, byte interval) { for (int k = 0; k < 4; k++) if ((jobs >> k & 1) != 0) SetInterval(k, interval); }
    private bool RunsIn(int job, uint frame) => GetInterval(job) is not { } n || n == 1 || n != 0 && (frame - GetOffset(job)) % n == 0;
    private void JobsAreOff() { if ((Skips & LodSkips.Jobs) != 0) return; Physics?.PauseForLod(); Skips |= LodSkips.Jobs; WaitForPauseMask(); }

    /// <summary>checkIsConstActorRecursive (0x710074eda8): neither it nor one that it waits for ever moves.</summary>
    public bool IsConstWithAll() { if (!Is(IsConst)) return false; foreach (var d in Dependents) if (d != null && !d.IsConstWithAll()) return false; return true; }

    /// <summary>In ActorBase::frameStartCalc_ (0x71008a9378): what the actor stops for that.</summary>
    /// <param name="stops">A character that calculates no more but can still be seen stands still.</param>
    public uint GetPauseMask(out bool stops)
    {
        uint s = (uint)Skips, m = (s & (uint)LodSkips.Calc) != 0 ? 0xe040u : 0; stops = false;
        if ((s & (uint)LodSkips.Physics) != 0) { if (Is(UsesPhysicsPause) || Bound != null) m |= 0x100; else stops = Is(IsCharacter) && Physics?.Character != null; }
        m |= s >> 5 & 0x100; if ((s & (uint)LodSkips.Cloth) != 0 && !Is(IgnoresCloth)) m |= (WaitsForTurn & 4) != 0 ? 0x1000u : 0x800;
        return m | (s & (uint)LodSkips.SupportBones) << 6 | (s >> 8 & 1) << 17;
    }
}

/// <summary>A link to another actor that is there.</summary>
/// <param name="State">Null: it has no LOD component.</param><param name="Counts">It calculates or is paused.</param>
public readonly record struct LodLink(LodState? State, bool Counts);

internal static class LodScale
{
    private static Real Larger(Real a, Real b) => a <= b ? b : a;
    /// <summary>0x7100a2b590.</summary>
    public static float Apply(float radius, Vector3 s, ApplyScaleType type)
    {
        Real x = s.X, y = s.Y, z = s.Z, r = radius, max = x <= y ? Larger(y, z) : Larger(x, z); Real Length() => Real.Sqrt(x * x + y * y + z * z); static Real Limit(Real v, float to) => Real.Min(v, to);
        return type switch
        {
            ApplyScaleType.ScaleMaxLimit100 => r * Limit(max, 100), ApplyScaleType.ScaleMaxLimit10 => r * Limit(max, 10), ApplyScaleType.ScaleMaxLimit2 => r * Limit(max, 2), ApplyScaleType.ScaleLength => r * Length(),
            ApplyScaleType.AddMax => r + max, ApplyScaleType.AddLength => r + Length(), ApplyScaleType.AddXY => r + x + y, ApplyScaleType.Ignore => r, _ => r * max,
        };
    }
}
