using MSysEngineSharp.Actors;
using MSysEngineSharp.AI;
using MSysROMSharp.AI;

namespace MSysComponentSharp.AI;

// Nodes that choose one of their children. If that child runs already, some let it go on (trySetChildNode 0x710093d098 and 0x7100e48050), others begin it anew (0x7100f0b5c0).
public sealed partial class BasicNodes
{
    private static void AddSelectors()
    {
        // ---- by a value
        Selector("SelectorGenericMultiBool", n =>
        {
            var mode = n.PI("Mode"); var once = n.PB("IsOnlyEnter"); var a = n.Inputs(AIType.Bool, "MultiBool"); byte yes = n.At("True"), no = n.At("False"); return first => !first && once.Bool ? null : Together(a, mode.Int) ? yes : no;
        });
        Selector("SelectorMathCompareInt", n => { var a = n.I("ValueA"); var b = n.I("ValueB"); byte more = n.At("Bigger"), same = n.At("Equal"), less = n.At("Smaller"); return _ => b.Int < a.Int ? more : a.Int != b.Int ? less : same; });
        Selector("SelectorMathCompareFloat", n => { var a = n.F("ValueA"); var b = n.F("ValueB"); byte more = n.At("Bigger"), same = n.At("Equal"), less = n.At("Smaller"); return _ => b.F < a.F ? more : a.F != b.F ? less : same; });
        Again("SelectorMathCompareFloatWithPermissibleRange", n =>
        {
            var a = n.F("ValueA"); var b = n.F("ValueB"); var r = n.F("PermissibleRange"); byte more = n.At("Bigger"), same = n.At("Equal"), less = n.At("Smaller"); return _ => a.F < b.F - r.F ? less : b.F + r.F < a.F ? more : same;
        });
        Selector("SelectorMathLessF32", n => { var a = n.F("F32"); var b = n.F("F32Base"); byte yes = n.At("if_true"), no = n.At("if_false"); return _ => a.F < b.F ? yes : no; });
        Selector("SelectorMathLessOrEqualF32", n => { var a = n.F("F32"); var b = n.F("F32Base"); byte yes = n.At("if_true"), no = n.At("if_false"); return _ => a.F <= b.F ? yes : no; });
        Selector("SelectorMathLessS32", n => { var a = n.I("S32"); var b = n.I("S32Base"); byte yes = n.At("if_true"), no = n.At("if_false"); return _ => b.Int <= a.Int ? no : yes; });
        Selector("SelectorMathLessOrEqualS32", n => { var a = n.I("S32"); var b = n.I("S32Base"); byte yes = n.At("if_true"), no = n.At("if_false"); return _ => a.Int <= b.Int ? yes : no; });
        Selector("SelectorU32", n =>
        {
            var a = n.P("InputA"); var b = n.P("InputB"); byte more = n.At("Large"), same = n.At("Equal"), less = n.At("Small");
            return _ => a.Pointer is not AIValue<uint> x || b.Pointer is not AIValue<uint> y || y.Value < x.Value ? more : x.Value == y.Value ? same : less;
        });

        // ---- by a value and by what the child says
        Kinds.Add("SelectorBoolTrigger", (c, d) => new TriggerSelector(c, d)); Kinds.Add("SelectorBoolChangeChildOnChildResultSuccess", (c, d) => new SuccessSelector(c, d));
        Selector("SelectorGenericBoolWaitResultEnd", n => { var a = n.B("Bool"); byte yes = n.At("True"), no = n.At("False"); return first => !first && n.ChildResult is not (AIResult.Success or AIResult.Failure) ? null : a.Bool ? yes : no; });
        Again("SelectorGenericRepeatChild", n => { var force = n.PB("ForceChangeChild"); byte child = n.At("Child"); return first => first || force.Bool || n.ChildResult == AIResult.Success ? child : null; });
        Kinds.Add("SelectorChangeChildOnInputBoolTrue", (c, d) => new OnTrueSelector(c, d)); Kinds.Add("SelectorChangeChildOnInputBoolTrueHasNoTrue", (c, d) => new OnceTrueSelector(c, d));
        Kinds.Add("SelectorChangeChildOnResult", (c, d) => new ResultSelector(c, d)); Kinds.Add("SelectorChangeChildOnFinishResult", (c, d) => new FinishSelector(c, d));
        Kinds.Add("SelectorGenericSeqRepeatChild", (c, d) => new RepeatSelector(c, d)); Kinds.Add("SelectorStackNode", (c, d) => new StackSelector(c, d));

        // ---- another result than that of the child
        Kinds.Add("SelectorGenericForceResult", (c, d) => new ForcedSelector(c, d, n => { var r = n.PI("ForcedResult"); return () => (AIResult)r.Int; }));
        Kinds.Add("SelectorGenericBoolForceResult", (c, d) => new ForcedSelector(c, d, n => { var r = n.PI("ForcedResult"); var on = n.B("IsForce"); return () => on.Bool ? (AIResult)r.Int : n.ChildResult; }));
        Kinds.Add("SelectorGenericForceResultOneToOne", (c, d) => new ForcedSelector(c, d, n =>
        {
            AIRef[] to = [n.PI("ForceResultFromNone"), n.PI("ForceResultFromBusy"), n.PI("ForceResultFromSuccess"), n.PI("ForceResultFromFailure")]; return () => (AIResult)to[(int)n.ChildResult].Int;
        }));

        // ---- by time
        Kinds.Add("SelectorGenericFrameCounter", (c, d) => new FrameSelector(c, d)); Kinds.Add("SelectorGenericBoolContinueInput", (c, d) => new KeepingSelector(c, d));
        Kinds.Add("SelectorGenericChildResultTimeout", (c, d) => new TimeoutSelector(c, d)); Kinds.Add("SelectorGenericLoopChildSwitcher", (c, d) => new LoopSelector(c, d));

        // ---- by distance
        Kinds.Add("SelectorRangeAntiChattering", (c, d) => new RangeSelector(c, d)); Kinds.Add("SelectorRangeAndAltitudeDifferenceAntiChattering", (c, d) => new RangeAndHeightSelector(c, d));
        foreach (string s in (ReadOnlySpan<string>)["", "AndTimer", "AndForbidInToOut", "AndForbidOutToIn"]) Kinds.Add("SelectorTwoRange" + s, (c, d) => new TwoRangeSelector(c, d, s));
        Again("SelectorRangeFromOutToInSwitch", n =>
        {
            var range = n.F("Range"); var at = n.F("Distance"); var weapon = n.B("ConsiderWeaponRange"); byte inside = n.At("InsideRange"), outside = n.At("OutsideRange");
            return _ => n.Current == inside ? null : at.F <= n.WeaponRange(weapon) + range.F ? inside : n.Current == outside ? null : outside;
        });

        // ---- by direction
        Selector("SelectorActorIsFacingTargetDir", n =>
        {
            var to = n.V("TargetDir"); var min = n.F("MinAngleConsiderFacingDeg"); var choose = Facing(n, "Facing", "NotFacing"); return _ => choose(Vec.Angle(Front(n.Place), to.V), min.F * Real.ToRadians);
        });
        Kinds.Add("SelectorActorIsFacingTargetPos", (c, d) => new FacingSelector(c, d));
        Again("SelectorActorInFrontOfTarget", n =>
        {
            var at = n.V("TargetPos"); var rot = n.P("TargetRot"); var min = n.F("AngleConsiderInFront"); var choose = Facing(n, "InFront", "NotInFront");
            return _ => { Vec f = rot.M33 is { } m ? m.Column(2).Flat : new(0f, 0f, 1f), d = ((Vec)n.Place.Position - at.V).Flat; return choose(Vec.Angle(f.Normalized().Direction, d.Normalized().Direction), min.F * Real.ToRadians); };
        });
    }

    // the one that it is now holds on to its place by a part of the angle
    internal static Func<Real, Real, byte?> Facing(SelectorBase n, string towards, string away)
    {
        var ratioIn = n.PF("AntiChatteringRatioIn"); var ratioOut = n.PF("AntiChatteringRatioOut"); byte yes = n.FindChild(towards), no = n.FindChild(away);
        return (angle, min) => n.Child == yes ? angle * (1f - ratioIn.F) >= min ? no : null : n.Child == no ? angle * (ratioOut.F + 1f) <= min ? yes : null : angle <= min ? yes : no;
    }
}

/// <summary>One child until the input becomes true, then the other one until that has done its work.</summary>
internal sealed class TriggerSelector(AIContext context, AINode data) : SelectorBase(context, data)
{
    private AIRef _resets, _every, _on; private byte _yes, _no;
    protected override void Bind() { _resets = PB("ResetWhenChildResultSuccess"); _every = PB("ExecuteTriggeredChildOnEveryTrigger"); _on = B("Input"); _yes = FindChild("Triggered"); _no = FindChild("NotTriggered"); }
    protected override void Select(bool first)
    {
        byte now = Child; bool on = _on.Bool; if (now == NoChild) { ChooseAgain(on ? _yes : _no); return; }
        if (on) { if (now == _no) Choose(_yes); } else if (_resets.Bool && now == _yes) { if (ChildResult != AIResult.Success) return; Choose(_no); }
        if (_every.Bool && now == _yes && on) ChooseAgain(now);
    }
}

internal sealed class SuccessSelector(AIContext context, AINode data) : SelectorBase(context, data)
{
    private AIRef _whenTrue, _whenFalse, _on; private byte _yes, _no;
    protected override void Bind() { _whenTrue = PB("IsChangeChildTrue"); _whenFalse = PB("IsChangeChildFalse"); _on = B("Bool"); _yes = FindChild("True"); _no = FindChild("False"); }
    protected override void Select(bool first)
    {
        bool on = _on.Bool; if (Child == NoChild) { ChooseAgain(on ? _yes : _no); return; } bool done = ChildResult == AIResult.Success;
        if (on) { if (done && _whenTrue.Bool) ChooseAgain(_yes); else Choose(_yes); } else if (done && _whenFalse.Bool) ChooseAgain(_no); else if (Child == _yes) Choose(_no);
    }
}

/// <summary>Has one child, but gives a result of its own.</summary>
internal sealed class ForcedSelector(AIContext context, AINode data, Func<ForcedSelector, Func<AIResult>> bind) : SelectorBase(context, data)
{
    private byte _child; private Func<AIResult> _result = null!;
    protected override void Bind() { _result = bind(this); _child = FindChild("Execute"); }
    protected override void Select(bool first) => Choose(_child);
    protected override AIResult GetResult() => _result();
}

internal sealed class FacingSelector(AIContext context, AINode data) : SelectorBase(context, data)
{
    private AIRef _to, _min; private byte _away; private Func<Real, Real, byte?> _choose = null!;
    protected override void Bind() { _to = V("TargetPos"); _min = F("MinAngleConsiderFacingDeg"); _choose = BasicNodes.Facing(this, "Facing", "NotFacing"); _away = FindChild("NotFacing"); }
    protected override void Select(bool first)
    {
        Vec d = (_to.V - (Vec)Place.Position).Flat.Normalized().Direction, f = BasicNodes.Front(Place).Flat.Normalized().Direction; if (_choose(Vec.Angle(f, d), _min.F * Real.ToRadians) is { } c) Choose(c);
    }
    protected override AIResult GetResult() => ChildResult is var r && Child == _away && r == AIResult.Busy ? AIResult.None : r;
}

/// <summary>Begins its child each time the input becomes true.</summary>
internal sealed class OnTrueSelector(AIContext context, AINode data) : SelectorBase(context, data)
{
    private AIRef _on; private byte _child; private bool _last;
    protected override void Bind() { _on = B("Bool"); _child = FindChild("Child"); }
    protected override bool ChoosesWhileBusy => true;
    protected override void Select(bool first) { if (first) ChooseAgain(_child); if (!(KeepsBusyChild && Child != NoChild && IsChildBusy) && _on.Bool && !_last) ChooseAgain(_child); _last = _on.Bool; }
}

internal sealed class OnceTrueSelector(AIContext context, AINode data) : SelectorBase(context, data)
{
    private AIRef _on; private byte _once, _never; private bool _last;
    protected override void Bind() { _on = B("Bool"); _once = FindChild("TrueOnce"); _never = FindChild("NoTrue"); }
    protected override void Select(bool first)
    {
        if (!_on.Bool) { if (first) ChooseAgain(_never); } else if (first || !(KeepsBusyChild && IsChildBusy) && !_last) ChooseAgain(_once);
        _last = _on.Bool;
    }
}

/// <summary>Goes on to another child when the first one says something.</summary>
internal sealed class ResultSelector(AIContext context, AINode data) : SelectorBase(context, data)
{
    private AIRef _on; private byte _watched, _after;
    protected override void Bind() { _on = PI("ChangeChildResult"); _watched = FindChild("ObservedChild"); _after = FindChild("AfterChangeChild"); }
    protected override void Select(bool first) { if (!IsEntered) ChooseAgain(_watched); else if (Child == _watched && (int)ChildResult == _on.Int) ChooseAgain(_after); }
    protected override AIResult GetResult() => Child == _watched && (int)ChildResult == _on.Int ? AIResult.Busy : ChildResult;
}

/// <summary>Goes on to one of two others when the first one is done, and still in the same step.</summary>
internal sealed class FinishSelector(AIContext context, AINode data) : SelectorBase(context, data)
{
    private byte _watched, _good, _bad;
    protected override void Bind() { _watched = FindChild("ObservedChild"); _good = FindChild("ChildOnSuccess"); _bad = FindChild("ChildOnFailure"); }
    protected override void Select(bool first)
    {
        if (!IsEntered) { Choose(_watched); return; } if (Child != _watched) return; if (ChildResult == AIResult.Success) Choose(_good); else if (ChildResult == AIResult.Failure) Choose(_bad);
    }
    protected override AIResult GetResult() => Child == _watched && IsChildDone ? AIResult.Busy : ChildResult;
    protected override void UpdateUpdateStatus() { if (IsChildDone && Ask(this) is not (AIResult.Success or AIResult.Failure)) Flags |= AIElementFlags.UpdatesAgain; }
}

internal sealed class RepeatSelector(AIContext context, AINode data) : SelectorBase(context, data)
{
    private AIRef _times; private Out _done; private byte _child, _end; private int _count;
    protected override void Bind() { _times = I("RepeatNum"); _done = OI("FinishNum"); _child = FindChild("RepeatChild"); _end = FindChild("AllFinish"); }
    protected override void Select(bool first)
    {
        if (first) { _count = 0; _done.Set(0); ChooseAgain(_child); } if (Child != _child || !IsChildDone) return;
        _done.Set(++_count); if (_count < _times.Int) ChooseAgain(_child); else { ChooseAgain(_end); Succeed(); }
    }
    protected override AIResult GetResult() => Child == _end ? AIResult.Success : AIResult.None;
    protected override void UpdateUpdateStatus() { if (Child == _child && IsChildDone) Flags |= AIElementFlags.UpdatesAgain; }
}

/// <summary>Runs its first child, and each other one for as long as all before it say what they should.</summary>
internal sealed class StackSelector(AIContext context, AINode data) : SelectorBase(context, data)
{
    private AIRef _on, _policy; private ulong _running;
    protected override void Bind() { _on = PI("StackTriggerResult"); _policy = PI("ResultPolicy"); }
    protected override bool ChoosesWhileBusy => true;
    protected override bool IsNoCalcChildren => true;
    protected override void Select(bool first)
    {
        int all = Data.Children.Count, last = all, on = _on.Int; if (all == 0) return; AIStep step = new(Step.Frames, Step.Seconds);
        for (int k = 0; k < all; k++)
        {
            if (ChildAt(k) is not { } c) continue; if ((_running >> k & 1) == 0) { c.DoEnter(step); _running |= 1ul << k; }
            c.DoUpdate(step); if ((int)Ask(c) != on) { last = k; break; }
        }
        for (int k = all - 1; k > last; k--) LeaveChild(k, step);
    }
    private void LeaveChild(int k, in AIStep step) { if ((_running >> k & 1) == 0) return; ChildAt(k)?.DoLeave(step); _running &= ~(1ul << k); }
    protected override void Leave(in AIStep step) { AIStep s = new(step.Frames, step.Seconds); for (int k = Data.Children.Count - 1; k >= 0; k--) LeaveChild(k, s); }
    protected override AIResult GetResult()
    {
        int n = System.Numerics.BitOperations.PopCount(_running); if (n == 0 || ChildAt(n - 1) is not { } top) return AIResult.None;
        return _policy.Int switch { 0 => Ask(top), 1 => n == Data.Children.Count && Ask(top) == AIResult.Success ? AIResult.Success : AIResult.None, _ => AIResult.None };
    }
}

/// <summary>Runs one child for a time and then the other one, and may begin anew when that is done.</summary>
internal sealed class FrameSelector(AIContext context, AINode data) : SelectorBase(context, data)
{
    private AIRef _frames, _loop, _random, _counts; private AICell? _now, _end; private byte _before, _after; private Real _value;
    protected override void Bind()
    {
        _frames = PF("CountFrames"); _loop = PB("IsLoop"); _random = PF("RandomAddCountFrames"); _counts = PB("IsCountUpdateOnReset"); _now = Output(AIType.Float, "CurrentFrame"); _end = Output(AIType.Float, "FinishFrame"); _before = FindChild("NotFinish"); _after = FindChild("Finish");
    }
    protected override bool ChoosesWhileBusy => true;
    // 0x71010b6a20
    private void Reset() { Real more = _random.F, add = 0f < more ? more * (Real)Random.GetF32() : 0f; _value = 0f; new Out(_now).Set(0f); new Out(_end).Set(_frames.F + add); }
    // 0x71010b66c4
    protected override void Select(bool first)
    {
        if (first) { Skips &= 0xc0; Reset(); Choose(_before); return; }
        if (Child == _before) { _value += Frames; new Out(_now).Set(_value); }
        if (KeepsBusyChild && Child != NoChild && IsChildBusy) return;
        if (Child == _before) { if (!(_value < (_end?.Float ?? 0f))) Choose(_after); return; }
        if (Child != _after || !IsChildDone) return;
        if (!_loop.Bool) { StaysAsItIs(); return; }
        Choose(_before); Reset(); if (_counts.Bool) { _value += Frames; new Out(_now).Set(_value); }
    }
}

/// <summary>Follows its input, but only after a time.</summary>
internal sealed class KeepingSelector(AIContext context, AINode data) : SelectorBase(context, data)
{
    private AIRef _on, _keepTrue, _keepFalse; private byte _yes, _no; private Real _left, _time;
    protected override void Bind() { _keepTrue = PI("KeepTimeToTrue"); _keepFalse = PI("KeepTimeToFalse"); _on = B("Bool"); _yes = FindChild("True"); _no = FindChild("False"); }
    protected override void Select(bool first)
    {
        bool yes;
        if (Child == _yes) { if (_on.Bool) { _left = _time; return; } _left -= Frames; if (0f < _left) return; yes = false; }
        else if (Child == _no) { if (!_on.Bool) { _left = _time; return; } _left -= Frames; if (0f < _left) return; yes = true; }
        else yes = _on.Bool;
        _left = _time = (Real)(yes ? _keepFalse : _keepTrue).Int; Choose(yes ? _yes : _no);
    }
}

internal sealed class TimeoutSelector(AIContext context, AINode data) : SelectorBase(context, data)
{
    private AIRef _seconds; private byte _child, _late; private Real _left;
    protected override void Bind() { _seconds = PF("TimeoutTimeInSeconds"); _child = FindChild("Execute"); _late = FindChild("Timeout"); }
    protected override void Select(bool first) { if (!IsEntered) { Choose(_child); _left = _seconds.F * 30f; } _left -= Frames; if (!(Real.Epsilon < _left)) Choose(_late); }
}

/// <summary>Takes one child after the other. The first one has a time of its own.</summary>
internal sealed class LoopSelector(AIContext context, AINode data) : BasicNode(context, data)
{
    private AIRef _first, _other; private Real _left;
    protected override void Bind() { _first = F("Frame1"); _other = F("Frame2"); }
    protected override void Enter(in AIStep step) { _left = _first.F; ChooseChild(0); Succeed(); }
    protected override void Update(in AIStep step)
    {
        Time(step); _left -= Frames; if (!(_left <= Real.Epsilon)) return; bool last = Data.Children.Count - 1 == Child; _left = (last ? _first : _other).F; if (last) ChooseChild(0); else if ((byte)(Child + 1) is var next and not NoChild) TrySetChild(next);
    }
}

/// <summary>Near or far. It stays with what it chose for a time, and for a part of the way.</summary>
internal class RangeSelector(AIContext context, AINode data) : SelectorBase(context, data)
{
    private AIRef _ratioIn, _ratioOut, _outMin, _outMax, _inMin, _inMax, _range, _at; protected AIRef Weapon; private byte _inside, _outside; private Real _left = 0f, _time = 0f;
    protected override void Bind()
    {
        _ratioIn = PF("AntiChatteringRatioIn2Out"); _ratioOut = PF("AntiChatteringRatioOut2In"); _outMin = PI("KeepTimeInOutMin"); _outMax = PI("KeepTimeInOutMax"); _inMin = PI("KeepTimeOutInMin"); _inMax = PI("KeepTimeOutInMax");
        _range = F("Range"); _at = F("Distance"); Weapon = B("ConsiderWeaponRange"); _inside = FindChild("InsideRange"); _outside = FindChild("OutsideRange");
    }
    protected override bool ChoosesWhileBusy => _time < -Real.Epsilon || Real.Epsilon < _time;
    protected bool IsIn => Child == _inside;
    protected bool IsOut => Child == _outside;
    protected Real RatioIn => _ratioIn.F;
    protected Real RatioOut => _ratioOut.F;
    /// <summary>+0x120</summary>
    protected virtual bool IsNear() { Real r = this.WeaponRange(Weapon) + _range.F; return IsIn ? _at.F < r * (RatioIn + 1f) : _at.F <= (IsOut ? r * (1f - RatioOut) : r); }
    // 0x71011c8684
    private bool MayChange => !KeepsBusyChild || Child == NoChild || !IsChildBusy;
    private Real Keep(AIRef min, AIRef max) { int a = min.Int, b = max.Int; return (Real)(a < b ? a + (int)Random.GetU32((uint)(b - a)) : a); }

    // 0x71011c8538
    protected override void Select(bool first)
    {
        bool was = IsOut, near;
        if (!IsIn)
        {
            near = IsNear();
            if (was) { if (!near) { _left = _time; return; } _left -= Frames; if (0f < _left || !MayChange) return; }
            if (near) { _left = _time = Keep(_outMin, _outMax); Choose(_inside); return; }
        }
        else { if (IsNear()) { _left = _time; return; } _left -= Frames; if (0f < _left || !MayChange) return; }
        _left = _time = Keep(_inMin, _inMax); ChooseAgain(_outside);
    }
}

internal sealed class RangeAndHeightSelector(AIContext context, AINode data) : RangeSelector(context, data)
{
    private AIRef _up, _low, _height;
    protected override void Bind() { base.Bind(); _up = F("UpperRange"); _low = F("LowerRange"); _height = F("AltitudeDifference"); }
    protected override bool IsNear()
    {
        if (!base.IsNear()) return false; Real more = this.WeaponRange(Weapon), up = more + _up.F, low = _low.F - more, h = _height.F;
        if (IsIn) { Real k = RatioIn + 1f; return h < up * k && low * k < h; } if (IsOut) { Real k = 1f - RatioOut; return h <= up * k && low * k <= h; } return h <= up && low <= h;
    }
}

/// <summary>Near below one distance, far above another one.</summary>
internal sealed class TwoRangeSelector(AIContext context, AINode data, string kind) : SelectorBase(context, data)
{
    private AIRef _byResult, _in, _out, _firstIn, _at, _weapon, _timer, _forbid; private byte _inside, _outside; private Real _left = 0f;
    protected override void Bind()
    {
        // the two names end with a space
        _byResult = PB("IsChangeToInsideByChildResult"); _in = F("InThreshold "); _out = F("OutThreshold "); _firstIn = B("IsFirstInsideRange"); _at = F("Distance"); _weapon = B("ConsiderWeaponRange"); _inside = FindChild("InsideRange"); _outside = FindChild("OutsideRange");
        if (kind == "AndTimer") _timer = I("Timer"); else if (kind != "") _forbid = B(kind[3..]);
    }
    protected override void Select(bool first)
    {
        if (kind == "AndForbidInToOut" && _forbid.Bool && Child == _inside || kind == "AndForbidOutToIn" && _forbid.Bool && Child == _outside) return; SelectByRange(); if (kind != "AndTimer") return;
        // the game compares the distance with the number of the child
        if (first) _left = (Real)_timer.Int; if (Child != _inside) { if (Child != _outside) return; if (_at.F < (Real)(int)Child) { _left -= Frames; return; } } _left = (Real)_timer.Int;
    }
    // 0x71021b093c
    private void SelectByRange()
    {
        Real more = this.WeaponRange(_weapon), at = _at.F, near = more + _in.F, far = more + _out.F;
        if (Child == _inside) { if (at >= far) Choose(_outside); }
        else if (Child == _outside) { if (!(at <= near) && (!_byResult.Bool || !IsChildDone || !(at < far)) && !(kind == "AndTimer" && _left <= 0f)) return; Choose(_inside); }
        else Choose(at >= far ? _outside : at <= near || _firstIn.Bool ? _inside : _outside);
    }
}

internal static class Weapons
{
    /// <summary>What the weapon in the hand adds to a range (component::EquipmentUser). That component is not built.</summary>
    public static Real WeaponRange(this BasicNode n, AIRef wanted) { if (wanted.Bool && n.Actor is ActorBase a && a.GetComponent(EquipmentUser) != null) n.Context.Controller.Report("AI: the range of the weapon in the hand"); return 0f; }
    private const int EquipmentUser = 70;
}
