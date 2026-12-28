using MSysComponentSharp.LevelOfDetail;
using MSysComponentSharp.Blackboards;
using MSysEngineSharp.Actors;
using MSysEngineSharp.AI;
using MSysROMSharp.AI;

namespace MSysComponentSharp.AI;

// Things that take time, and things done to the actor and to blackboards.
public sealed partial class BasicNodes
{
    private static void AddActions()
    {
        // ---- a result that never changes
        Kinds.Add("ExecuteGenericDummyAction", (c, d) => new ResultNode(c, d, AIResult.Success)); Kinds.Add("ExecuteGenericSetResultSuccess", (c, d) => new ResultNode(c, d, AIResult.Success));
        Kinds.Add("ExecuteGenericSetResultNone", (c, d) => new ResultNode(c, d, AIResult.None)); Kinds.Add("ExecuteGenericSetResultBusy", (c, d) => new ResultNode(c, d, AIResult.Busy));
        Kinds.Add("ExecuteGenericSetResultFailure", (c, d) => new ResultNode(c, d, AIResult.Failure));
        Kinds.Add("ExecuteGenericSetSuccess", (c, d) => new SetSuccessNode(c, d));

        // ---- time
        Kinds.Add("ExecuteGenericCounter", (c, d) => new CounterNode(c, d)); Kinds.Add("ExecuteGenericCounterByPlug", (c, d) => new CounterNode(c, d, true)); Kinds.Add("ExecuteGenericCounterAnytimeRset", (c, d) => new CounterWithReset(c, d));
        Kinds.Add("ExecuteGenericCounterNoResetUntilFinish", (c, d) => new CounterThatGoesOn(c, d)); Kinds.Add("ExecuteGenericCounterWithCondition", (c, d) => new CounterWithCondition(c, d, false));
        Kinds.Add("ExecuteGenericCounterWithConditionAndAnytimeReset", (c, d) => new CounterWithCondition(c, d, true)); Kinds.Add("ExecuteGenericCounterWithObservedFlag", (c, d) => new CounterWithObservedFlag(c, d));
        Kinds.Add("ExecuteGenericCounterWithIncreaseAndDecrease", (c, d) => new CounterUpAndDown(c, d)); Kinds.Add("ExecuteGenericCounterWithSetRate", (c, d) => new CounterWithRate(c, d));
        Kinds.Add("ExecuteGenericCounterDisableLOD", (c, d) => new CounterWithoutLod(c, d));
        Kinds.Add("ExecuteGenericWaitFramByPlug", (c, d) => new WaitNode(c, d, "S32", null)); Kinds.Add("ExecuteGenericWaitFramByPlugWithStepRate", (c, d) => new WaitNode(c, d, "Frame", "StepRate"));
        Kinds.Add("ExecuteGenericWaitFrame", (c, d) => new WaitFrameNode(c, d)); Kinds.Add("ExecuteGenericVFRCounter", (c, d) => new FrameCounterNode(c, d)); Kinds.Add("ExecuteGenericPIDController", (c, d) => new PidNode(c, d));

        // ---- the actor
        OneShot("OneshotDoNothing", n => n.Succeed); OneShot("OneShotGenericSceneBGMEnable", n => n.Succeed);
        OneShot("OneShotGenericDeleteThisActor", n => Delete(n, 0)); OneShot("OneShotGenericFarDeleteThisActor", n => Delete(n, 3));
        static Action Delete(OneShotNode n, int reason) { var fades = n.PB("IsFade"); return () => Tell(n, a => fades.Bool ? a.RequestFadeOutDelete(reason) : a.RequestDelete(reason)); }
        OneShot("OneShotGenericResetThisActor", n => () => Tell(n, a => a.RequestReset()));
        static void Tell(OneShotNode n, Func<ActorBase, bool> what) { if (n.Actor is ActorBase a && what(a)) n.Succeed(); else n.Fail(); }
        OneShot("OneShotGenericActorErasePauseMask", n => { var name = n.S("MaskName"); return () => { (n.Actor as ActorBase)?.ErasePauseMask(MSysROMSharp.Hashing.Murmur3.Hash(name.String)); n.Succeed(); }; });
        OneShot("OneShotGenericActorPushPauseMask", n =>
        {
            (AIRef At, uint Bit)[] parts = [(n.B("IsPreCalc"), 4), (n.B("IsPostCalc"), 8), (n.B("IsPostSensor"), 0x10), (n.B("IsFrameEndCalc"), 0x20), (n.B("IsAI"), 0x80), (n.B("IsPhysics"), 0x200), (n.B("IsXLink"), 0x400), (n.B("IsCloth"), 0x800), (n.B("IsClothCalc"), 0x1000), (n.B("IsHelperBone"), 0x8000), (n.B("IsAS"), 0x40000)];
            var name = n.S("MaskName"); return () => { uint mask = 0; foreach (var (at, bit) in parts) if (at.Bool) mask |= bit; (n.Actor as ActorBase)?.PushPauseMask(name.String, mask); n.Succeed(); };
        });

        // ---- how much of the actor is calculated
        Kinds.Add("ExecuteLODHoldDisableCounter", (c, d) => new LodNode(c, d, (l, on) => { if (on) l.KeepCalculating(1); else l.StopCalculating(1); }));
        Kinds.Add("ExecuteLODHoldForbidPushJobDisable", (c, d) => new LodNode(c, d, (l, on) => l.Flags = on ? l.Flags | LodFlags.IsLifted : l.Flags & ~LodFlags.IsLifted));
        Lod("ExecuteLODForbidModelOnlyLODForAI", LodGameFlags.Bit16); Lod("ExecuteLODForbidModelOnlyLODForZonauGolemServant", LodGameFlags.Bit16); Lod("ExecuteGameBalanceAllowModelOnlyLOD", LodGameFlags.Bit14);
        static void Lod(string kind, LodGameFlags f) => Kinds.Add(kind, (c, d) => new LodNode(c, d, (l, on) => l.GameFlags = on ? l.GameFlags | f : l.GameFlags & ~f));
        Kinds.Add("ExecuteDisableModelOnlyLODInDelayForNotice", (c, d) => new LodNoticeNode(c, d));

        // ---- the logic of the map
        Kinds.Add("ExecuteLogicSetBool", (c, d) => new LogicSetNode(c, d, (n, l) => l.Set(n.Name, n.B("Bool").Bool)));
        Kinds.Add("ExecuteLogicSetContraryBool", (c, d) => new LogicSetNode(c, d, (n, l) => { bool v = n.B("Bool").Bool; l.Set(n.Name, v); l.Set(n.Contrary, !v); }));
        Kinds.Add("ExecuteLogicSetS32", (c, d) => new LogicSetNode(c, d, (n, l) => l.Set(n.Name, n.I("S32").Int))); Kinds.Add("ExecuteLogicSetF32", (c, d) => new LogicSetNode(c, d, (n, l) => l.Set(n.Name, n.F("F32").Float)));
        Kinds.Add("ExecuteLogicSetVoidPtr", (c, d) => new LogicSetNode(c, d, (n, l) => l.SetPointer(n.Name, n.P("VoidPtr").Pointer), (n, l) => l.SetPointer(n.Name, null)));

        // ---- blackboards. Which of the four it is: 0 that of the AI, 1 that of the actor, 2 that of its group, 3 that of its animations
        Setting("Bool", "Bool", AIType.Bool, BlackboardType.Bool, r => r.Bool); Setting("F32", "F32", AIType.Float, BlackboardType.F32, r => r.Float); Setting("S32", "S32", AIType.Int, BlackboardType.S32, r => r.Int);
        Setting("Vec3fToBlackBoard", "Vector", AIType.Vector3, BlackboardType.Vec3f, r => r.Vector); Setting("String", "String", AIType.String, BlackboardType.String, r => r.String); Setting("VoidPtr", "VoidPtr", AIType.Pointer, BlackboardType.Pointer, r => r.Pointer);
        Setting("U8", "U8", AIType.Pointer, BlackboardType.U8, r => ((AIValue<byte>)r.Pointer!).Value); Setting("U32", "U32", AIType.Pointer, BlackboardType.U32, r => ((AIValue<uint>)r.Pointer!).Value);
        Kinds.Add("ExecuteBlackboardSetActor", (c, d) => new BlackboardSetNode(c, d, "Actor", AIType.Pointer, BlackboardType.Pointer, r => r.Pointer) { Boards = 0b1001 });
        Kinds.Add("ExecuteBlackboardSetBoolToShared", (c, d) => new BlackboardSetNode(c, d, "Bool", AIType.Bool, BlackboardType.Bool, r => r.Bool) { Only = 2 });
        static void Setting(string kind, string input, AIType from, BlackboardType to, Func<AIRef, object?> value) =>
            Kinds.Add("ExecuteBlackboardSet" + kind, (c, d) => new BlackboardSetNode(c, d, input, from, to, value) { Boards = to is BlackboardType.U8 or BlackboardType.U32 ? 0b0110 : 0b1111 });
    }
}

/// <summary>Changes something for as long as it runs.</summary>
internal sealed class LodNode(AIContext context, AINode data, Action<LodState, bool> set) : BasicNode(context, data)
{
    protected override void Bind() { }
    protected override void Enter(in AIStep step)
    {
        if (Lod is { } l) set(l, true);
        // 0x71010e5780: from now on there is nothing to do in a step, apart from its attachments and transitions. It has no result
        bool a = !Has(AIElementFlags.HasAttachments), t = !Has(AIElementFlags.HasTransitions); Skips = (byte)(Skips & 0xc0 | 0x26 | (a ? 8 : 0) | (t ? 16 : 0) | (a && t ? 1 : 0));
    }
    protected override void Leave(in AIStep step) { if (Lod is { } l) set(l, false); }
}

/// <summary>game::ai::execute::ExecuteDisableModelOnlyLODInDelayForNotice: calculates fully, but not on account of its second step (0x7101322c20, 0x7101322c50).</summary>
internal sealed class LodNoticeNode(AIContext context, AINode data) : BasicNode(context, data)
{
    private bool _goesOn;
    protected override void Bind() { }
    protected override void Enter(in AIStep step) { Lod?.CalculateNow(); _goesOn = false; }
    protected override void Update(in AIStep step) { if (_goesOn) Lod?.CalculateNow(); else _goesOn = true; }
}

/// <summary>game::ai::execute::ExecuteGenericCounterDisableLOD (0x7101c90638, 0x7101c90678).</summary>
internal sealed class CounterWithoutLod(AIContext context, AINode data) : CounterNode(context, data)
{
    protected override void Update(in AIStep step) { base.Update(step); Lod?.KeepCalculating(1); }
    protected override void Leave(in AIStep step) => Lod?.StopCalculating(1);
}

/// <summary>Always gives the same result.</summary>
internal sealed class ResultNode(AIContext context, AINode data, AIResult result) : BasicNode(context, data)
{
    protected override void Bind() { }
    // 0x7101c928bc: without attachments there is nothing to do when it is entered (unless it stands for a state) and left; without transitions nothing after a step
    protected override void Initialize()
    {
        bool a = Has(AIElementFlags.HasAttachments), t = Has(AIElementFlags.HasTransitions); int none = !a && !t ? 1 : 0;
        Skips = (byte)((a ? none | 6 : ((none != 0 && !Has(AIElementFlags.IsState) ? 0x40 : 0) | (t ? 0x80 : 0) | none) ^ 0x8e) | (t ? 0x20 : 0x30));
    }
    protected override AIResult GetResult() => result;
}

internal sealed class SetSuccessNode(AIContext context, AINode data) : BasicNode(context, data)
{
    private AIRef _busy, _end;
    protected override void Bind() { _busy = PB("IsBusy"); _end = B("IsEnd"); }
    protected override void Enter(in AIStep step) => Result = _end.Bool ? AIResult.Success : _busy.Bool ? AIResult.Busy : AIResult.None;
    protected override void Update(in AIStep step) { if (Has(AIElementFlags.Updated)) Enter(step); }
}

/// <summary>game::ai::execute::ExecuteGenericCounter: counts down from a time in frames.</summary>
internal class CounterNode(AIContext context, AINode data, bool byInput = false) : BasicNode(context, data)
{
    private Out _percent, _left, _gone; private AIRef _base, _random, _before, _after;
    /// <summary>What is left, and the time that it began with.</summary>
    protected Real Value = 0f, Total = 0f;
    protected override void Bind()
    {
        _percent = OF("PercentComplete"); _left = OF("RemainingFrameTime"); _gone = OF("ElapsedFrameTime"); _base = byInput ? F("BaseFrameTime") : PF("BaseFrameTime"); _random = byInput ? F("RandomTimeMax") : PF("RandomTimeMax");
        _before = byInput ? I("ResultBeforeFinish") : PI("ResultBeforeFinish"); _after = byInput ? I("ResultOnFinish") : PI("ResultOnFinish");
    }
    /// <summary>+0x110: how fast it goes, and which way.</summary>
    protected virtual Real Speed => -1f;
    protected bool IsDone => Value <= Real.Epsilon;
    protected override AIResult GetResult() => (AIResult)(IsDone ? _after : _before).Int;
    protected override void Enter(in AIStep step) { Time(step); Reset(); Count(); }
    protected override void Update(in AIStep step) { if (!Has(AIElementFlags.Updated)) return; Time(step); Count(); }

    // 0x7100f5c9f8
    protected void Reset()
    {
        Real more = _random.F, add = 0f; more = Real.Max(more, 0f); if (more >= 0f) add = more * (Real)Random.GetF32() + 0f;
        Total = _base.F + add; Total = Real.Max(Total, 0f); Value = Total; _percent.Set(0f); _left.Set(Total); _gone.Set(0f);
    }
    // 0x7100e8a7c0
    protected void Count()
    {
        Value += Frames * Speed; Real p = (Total - Value) / Total; _percent.Set(Real.Between(0f, p, 1f)); _left.Set(0f < Value ? Value : 0f); _gone.Set(Total - Value);
    }
}

internal sealed class CounterWithReset(AIContext context, AINode data) : CounterNode(context, data)
{
    private AIRef _reset;
    protected override void Bind() { base.Bind(); _reset = B("IsReset"); }
    protected override void Update(in AIStep step) { if (_reset.Bool) Reset(); base.Update(step); }
}

/// <summary>Entering it again does not begin anew.</summary>
internal sealed class CounterThatGoesOn(AIContext context, AINode data) : CounterNode(context, data)
{
    private AIRef _again;
    protected override void Bind() { base.Bind(); _again = PB("IsResetOnEnd"); }
    protected override void Enter(in AIStep step) { if (!(Real.Epsilon < Value)) Reset(); }
    protected override void Update(in AIStep step) { if (_again.Bool && IsDone) Reset(); Time(step); Count(); }
}

internal sealed class CounterWithCondition(AIContext context, AINode data, bool anytime) : CounterNode(context, data)
{
    private AIRef _resets, _runs, _reset;
    protected override void Bind() { base.Bind(); _resets = PB("IsResetWithCondition"); _runs = B("IsUpdateCounter"); if (anytime) _reset = B("IsResetCounter"); }
    protected override Real Speed => _runs.Bool ? -1f : 0f;
    protected override void Update(in AIStep step) { if (_resets.Bool && !_runs.Bool || anytime && _reset.Bool) Reset(); base.Update(step); }
}

internal sealed class CounterWithObservedFlag(AIContext context, AINode data) : CounterNode(context, data)
{
    private AIRef _back, _over, _flag;
    protected override void Bind() { base.Bind(); _back = PB("AddTimeOnFalse"); _over = PI("ResultIfExceedOriginalTime"); _flag = B("ObservedFlag"); }
    protected override Real Speed => _flag.Bool ? -1f : _back.Bool ? 1f : 0f;
    protected override AIResult GetResult() => Has(AIElementFlags.Updated) && !(Value <= Total) ? (AIResult)_over.Int : base.GetResult();
}

internal sealed class CounterUpAndDown(AIContext context, AINode data) : CounterNode(context, data)
{
    private AIRef _down;
    protected override void Bind() { base.Bind(); _down = B("IsIncrease"); }
    protected override Real Speed => _down.Bool ? -1f : Total <= Value ? 0f : 1f;
}

internal sealed class CounterWithRate(AIContext context, AINode data) : CounterNode(context, data)
{
    private AIRef _rate;
    protected override void Bind() { base.Bind(); _rate = F("Rate"); }
    protected override Real Speed => _rate.F;
}

internal sealed class WaitNode(AIContext context, AINode data, string frames, string? rate) : BasicNode(context, data)
{
    private AIRef _busy, _frames, _rate; private Real _value;
    protected override void Bind() { _frames = I(frames); if (rate != null) _rate = F(rate); else _busy = PB("IsBusy"); }
    protected override void Enter(in AIStep step) { _value = 0f; if (rate == null && _busy.Bool) Result = AIResult.Busy; }
    protected override void Update(in AIStep step) { Time(step); _value += rate != null ? _rate.F : Frames; if ((Real)_frames.Int <= _value) Succeed(); }
}

/// <summary>It succeeds in the one step in which the time comes.</summary>
internal sealed class WaitFrameNode(AIContext context, AINode data) : BasicNode(context, data)
{
    private AIRef _frame; private Real _value, _last;
    protected override void Bind() => _frame = PI("Frame");
    protected override void Enter(in AIStep step) => _value = _last = 0f;
    protected override void Update(in AIStep step) { Time(step); _last = _value; _value += Frames; }
    // VFRCounter::checkTime
    protected override AIResult GetResult() { Real t = (Real)_frame.Int; return _value == t || (_value - t) * (_last - t) < 0f ? AIResult.Success : AIResult.None; }
}

internal sealed class FrameCounterNode(AIContext context, AINode data) : BasicNode(context, data)
{
    private AIRef _from, _rate; private Out _counter; private Real _value;
    protected override void Bind() { _from = F("InitValue"); _rate = F("Rate"); _counter = OF("Counter"); }
    protected override void Enter(in AIStep step) { _value = _from.F; _counter.Set(_value); Succeed(); }
    protected override void Update(in AIStep step) { Time(step); _value += Frames * _rate.F; _counter.Set(_value); }
}

/// <summary>util::PIDController (0x7100f5f0e4).</summary>
internal sealed class PidNode(AIContext context, AINode data) : BasicNode(context, data)
{
    private AIRef _error, _p, _i, _d, _clamp, _reduce, _lerp; private Out _output; private Real _sum, _last, _slope;
    protected override void Bind() { _error = F("Error"); _p = F("Kp"); _i = F("Ki"); _d = F("Kd"); _clamp = F("IClamp"); _reduce = F("IReduceRatio"); _lerp = F("DLerpRatio"); _output = OF("Output"); }
    protected override void Enter(in AIStep step) => _sum = _last = _slope = 0f;
    protected override void Update(in AIStep step)
    {
        Time(step); Real e = _error.F, ki = _i.F, kd = _d.F, i = 0f, d = 0f;
        if (0f < ki)
        {
            Real old = 0f < _sum * e ? Real.Pow(1f - _reduce.F, Frames) * _sum : 0f; _sum = Frames * e + old;
            if (0f < _clamp.F) { Real most = _clamp.F / ki; _sum = _sum < -most ? -most : most < _sum ? most : _sum; }
            i = ki * _sum;
        }
        if (0f < kd) { Real k = Real.Pow(1f - _lerp.F, Frames), last = _last; _last = e; _slope += (1f - k) * (e - last - _slope); if (0f < Seconds) d = kd * _slope / Seconds; }
        _output.Set(_p.F * e + i + d); Succeed();
    }
}

/// <summary>game::ai::execute::ExecuteBlackboardSetToBase</summary>
internal sealed class BlackboardSetNode(AIContext context, AINode data, string input, AIType from, BlackboardType to, Func<AIRef, object?> value) : BasicNode(context, data)
{
    private AIRef _once, _key, _board, _value; private BlackboardEntry? _place; private AICell? _cell; private string? _name; private bool _nowhere;
    /// <summary>The blackboards that it knows, a bit for each.</summary>
    public int Boards { get; init; } = 0b1111;
    /// <summary>It goes to this one, whatever the file says.</summary>
    public int Only { get; init; } = -1;

    protected override void Bind() { _once = PB("ExecuteOnce"); _key = PS("BlackboardKey"); _board = PI("BlackboardType"); _value = Input(from, input); }
    // 0x710289a184, 0x710289a220
    protected override void Enter(in AIStep step) { if (_once.Bool) RunsOnce(); else Skips &= 0xc0; Write(); Succeed(); }
    protected override void Update(in AIStep step) { if (Has(AIElementFlags.Updated)) Write(); }

    // the place is looked up until it is found once
    private void Write()
    {
        int board = Only >= 0 ? Only : _board.Int; if ((uint)board > 3 || (Boards >> board & 1) == 0) return;
        switch (board)
        {
            case 0:
                if (BlackboardEntry.AITypeOf(to) is { } t && (_cell = Boards == 0b1001 ? Context.Blackboard.Target(t, _key.String) : _cell ?? Context.Blackboard.Target(t, _key.String)) is { } cell) cell.Value = value(_value);
                break;
            case 1:
                if (Own is not { } own) return;
                // these two go through the blackboard, which knows which entries may be written
                if (to is BlackboardType.U8 or BlackboardType.U32) { if ((_place ??= own.Find(to, _key.String)) != null) own.Set(to, _place.Name, value(_value)); return; }
                if (_place == null && !_nowhere)
                {
                    _place = own.Find(to, _key.String); if (_place?.Flags.HasFlag(BlackboardEntryFlags.Instance) == true) _place = null;
                    if (_place == null) { _nowhere = true; RunsOnce(); }
                }
                if (_place != null) { _place.Value = value(_value); _place.Changes++; }
                break;
            case 2:
                if (Group is not { } group) return; if (_name == null) { if (group.Find(to, _key.String) == null) return; _name = _key.String; }
                if (group.IsShared) group.WriteShared(to, _name, value(_value));
                break;
            default: Context.Controller.Report("AI: the blackboard of the animations"); break;
        }
    }
}
