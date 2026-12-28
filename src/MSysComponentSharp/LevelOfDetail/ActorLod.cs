using System.Numerics;
using MSysROMSharp.Actor;
using MSysEngineSharp.Actors;
using MSysEngineSharp.Game.Actors;
using MSysEngineSharp.Modules;
using MSysEngineSharp.Processes;
using MSysComponentSharp.AI;
using MSysComponentSharp.GameParameters;

namespace MSysComponentSharp.LevelOfDetail;

/// <summary>
/// engine::component::LODComponent of an actor: how much of it is calculated. <see cref="LodModule"/> decides that once per frame for all of them.
/// What it asks of physics, models and effects comes from the interfaces in LodData.cs, if the components of the actor have them. A component without them counts as one that has nothing to say, and is noted as a stand-in.
/// </summary>
public class ActorLod(ActorBase actor, ActorComponent? data) : LODComponent(actor, data)
{
    private const uint GameParameters = 0x52e3e0b8;       // game::lod::GameLODParam
    private ActorState? _state; private bool _simple;
    /// <summary>What is known, and what came out. Null until the actor is made.</summary>
    public LodState? State => _state;
    /// <summary>+0x60: what carries this actor, if somebody said so. Without it, what its model is bound to counts.</summary>
    public ActorBase? CarriedBy { get; set; }
    private LodCalculation? Module => (Actor.Actors.System.Modules[LODModuleBase.Slot].Module as LodModule)?.Calculation;

    /// <summary>postInitialize (0x7100a2a604) is the last step. An actor without an LODParam is not made.</summary>
    protected override bool Initialize(int? step)
    {
        if (step != null) return true; if (Data?.Document is not { } document) return false;
        var s = _state = new(this, LodParameters.Of(document)); var info = Actor.PreActor?.Info; var ranges = info == null ? null : PlacementRanges.Of(info, Actor.Actors.Infos);
        bool Has(int slot) => Actor.GetComponent(slot) != null; T? Ask<T>(int slot) where T : class => this.Ask<T>(slot);
        s.Initialize(ranges?.HasRow == true ? ranges.DisplayRadius : -1, ranges?.HasRow == true ? ranges.Scale : ApplyScaleType.ScaleMax, Actor.PreActor?.PlacementGroup != null,
            new(GameLodParameters.Of(Actor.Get<GameParameterTable>(ComponentSlots.GameParameterTable)?.Find(GameParameters)), Has(9), Has(31), Has(43), Has(60), Has(117),
                Ask<ILodHolder>(136)?.IsHeld == true, Ask<ILodAttention>(38)?.HasAttention == true, Actor.PreActor?.Links.Any(l => l.Name == "ForSale") == true));
        return true;
    }

    private T? Ask<T>(int slot) where T : class
    {
        var c = Actor.GetComponent(slot); if (c == null) return null; if (c is T t) return t; Actor.Actors.System.StandIns.Report($"level of detail: {typeof(T).Name} of \"{c.Type}\""); return null;
    }

    public override bool ForbidsSleepJob => _state?.Parameters?.AlwaysForbidCalcOnSleepJob == true;
    protected override bool FixesPostCalcInterval => _state?.Parameters?.IsFixPostCalcJobInterval == true;
    private bool Is(LodFlags f) => _state is { } s && (s.Flags & f) != 0; private bool Is(LodGameFlags f) => _state is { } s && (s.GameFlags & f) != 0; private bool Is(LodSkips f) => _state is { } s && (s.Skips & f) != 0;
    private void Put(LodFlags f, bool on) { if (_state is { } s) s.Flags = on ? s.Flags | f : s.Flags & ~f; }

    protected override bool SkipsCalc => Is(LodFlags.SkipsThisCalc);
    protected override bool RunsEveryFrame => _state is null or { Interval: 1, DefaultJobs: 0 };
    protected override bool KeepsPostCalc => Is(LodGameFlags.KeepsPostCalc);
    protected override bool KeepsNear => Is(LodGameFlags.Bit17);
    public override bool LaterJobsAreOff { get => Is(LodFlags.LaterJobsAreOff); set => Put(LodFlags.LaterJobsAreOff, value); }
    protected override bool DrawSkipRequested { get => Is(LodFlags.DrawSkipRequested); set => Put(LodFlags.DrawSkipRequested, value); }
    protected override uint PushedPause { get => _state?.PushedPause ?? 0; set { if (_state is { } s) s.PushedPause = value; } }
    protected override bool SkipsEffects => Is(LodSkips.Effects);
    protected override bool SkipsDraw => Is(LodSkips.Draw);
    protected override bool IsKeptAwake => Is(LodFlags.CalcsNow);
    protected override uint GetPauseMask() { if (_state is not { } s) return 0; uint m = s.GetPauseMask(out bool stops); if (stops) s.Physics?.Character?.Stop(); return m; }

    /// <summary>In GameActor::frameStartLOD_: a character whose bodies go on stands still.</summary>
    protected override uint SimplePause
    {
        get
        {
            const LodSkips all = LodSkips.Simple1 | LodSkips.Simple2; if (_state is not { } s || (s.Skips & all) != all) return 0; if (Is(LodFlags.UsesPhysicsPause) || s.Bound != null) return 0x101;
            if (Is(LodFlags.IsCharacter)) s.Physics?.Character?.Stop(); return 1;
        }
    }

    protected override void OnLogicChanged() => _state?.CalculateNow();
    protected override void ResetFlags() { if (_state is not { } s) return; Module?.Add(s); s.Reset(); }
    protected override void RemoveFromList() { if (_state is { } s) Module?.Remove(s); }

    private sealed class ActorState(ActorLod lod, LodParameters p) : LodState(p), ILodXLink
    {
        private ActorBase A => lod.Actor;
        public override int Id => (int)A.Id; public override bool IsCalculating => A.State == ProcessState.Calc; public override bool IsPaused => A.State == ProcessState.Pause;
        public override Transform Transform => A.Transform; public override Vector3 Scale => A.Scale; public override BoundingBox Bounds => A.Bounds; public override bool IsDrawable => A.IsDrawable;
        public override bool HasCalculated => lod.HasCalculated; public override uint PauseMask => A.PauseMask; public override bool PauseMaskChanged => lod.PauseMaskChanged;
        public override void WaitForPauseMask() => lod.WaitForPauseMask(); public override void SetSkipsEffects(bool on) => lod.SetSkipsEffects(on); public override void RequestPause() => A.RequestPause(0);
        public override byte? GetInterval(int job) => lod.GetJobInterval(job); public override void SetInterval(int job, byte interval) => lod.SetJobInterval(job, interval); public override byte GetOffset(int job) => lod.GetJobOffset(job);
        public override float FrameTime { get { var t = A.Actors.System.Time; return (Real)t.RawDeltaFrame * t.Rates[lod.TimeRateIndex].Current * t.Multiplier; } }
        public override IEnumerable<LodState?> Dependents => lod.GetDependents().Select(Of);
        private static LodState? Of(ActorBase a) => a.Get<ActorLod>(ComponentSlots.LOD)?._state;
        private static LodLink? To(ActorBase? a) => a == null || a.IsDeleting ? null : new(Of(a), a.State is ProcessState.Calc or ProcessState.Pause);
        public override LodLink? Own => To(lod.CarriedBy); public override LodLink? Bound => To(lod.Ask<ILodBind>(ComponentSlots.ModelBind)?.BoundTo);
        public override ILodPhysics? Physics => lod.Ask<ILodPhysics>(ComponentSlots.Physics) ?? (A.GetComponent(ComponentSlots.Physics) != null ? NoBodies.Instance : null);
        public override ILodModel? Model => lod.Ask<ILodModel>(ComponentSlots.Model); public override ILodEventMember? Event => A.GetComponent(ComponentSlots.EventMember) is EventMemberComponent m ? new InEvents(m) : null;
        private readonly record struct InEvents(EventMemberComponent M) : ILodEventMember
        {
            public bool IsInEvent => M.IsInEvent; public bool NeedsAll => M.Member?.Events.Any(p => p.Event != null && (p.Roles & (EventRoles.First | EventRoles.Second)) != 0) == true;
            public bool CannotSkip => M is EventPerformerComponent { IsPerforming: true, EndsActions: true };
        }
        private ILodXLink? Effects => lod.Ask<ILodXLink>(ComponentSlots.XLink);
        public override ILodXLink? XLink => Effects == null ? null : this; bool ILodXLink.IsIgnored => lod.EffectsNeedCalc || Effects!.IsIgnored; bool ILodXLink.IsBusy => Effects!.IsBusy;
        public override int? SimpleMode => lod.Ask<ILodSimpleMode>(77)?.Mode;
        protected override ILodOcclusion MakeOcclusion() => lod.Module?.MakeOcclusion?.Invoke(A) ?? new NoAnswer();
    }

    /// <summary>A component for physics that is not built: it is there, and has no bodies yet.</summary>
    private sealed class NoBodies : ILodPhysics
    {
        public static readonly NoBodies Instance = new(); public bool HasBodies => false; public ILodCharacter? Character => null; public ILodBody? MainBody => null; public IReadOnlyList<IReadOnlyList<ILodBody>> Bodies => []; public bool FollowsBone(int group, int body) => false;
        public bool IsFixed => false; public bool HasCloth => false; public bool HasSupportBones => false; public bool HasBit6 => false; public bool IsTied => false; public void PauseForLod() { }
    }
    /// <summary>Without graphics no answer ever comes, as in the first frames in the exe.</summary>
    private sealed class NoAnswer : ILodOcclusion { public void SubmitBox(Vector3 center, float width, float height) { } public void SubmitBall(Vector3 center, float radius) { } public bool? Calc() => null; }
}
