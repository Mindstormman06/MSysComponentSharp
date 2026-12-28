using MSysEngineSharp.Actors;
using MSysComponentSharp.Blackboards;
using MSysEngineSharp.AI;
using MSysROMSharp.AI;

namespace MSysComponentSharp.AI;

// The nodes of the logic of maps that need nothing but the logic itself. Those that look at the game or change it (game data, sensors, challenges, weather ...) belong to the libraries that have these things.
public sealed partial class BasicNodes
{
    private static void Hold(string name, Func<LogicNode, LogicWork> bind) => Kinds.Add(name, (c, d) => new LogicNode(c, d, bind, false));
    private static void Operate(string name, Func<LogicNode, Action> bind) => Kinds.Add(name, (c, d) => new LogicNode(c, d, n => new(bind(n)), false));
    private static void Trigger(string name, Func<LogicNode, LogicWork> bind) => Kinds.Add(name, (c, d) => new LogicNode(c, d, bind, true));

    private static void AddLogic()
    {
        foreach (bool all in new[] { true, false })
        {
            string name = all ? "OperateAND" : "OperateOR";
            Gate(name, all, (n, v) => v, null);
            // 0x71027ecdb4, 0x71027eeab4: once it is true it stays so for the first round of a step
            Gate(name + "FixInputTrue", all, (n, v) =>
            {
                switch (n.Phase) { case 0: if (v) n.Phase = 1; return v; case 1: if (n.IsFirstRound) { n.Phase = 2; return null; } if (!v) n.Phase = 0; return v; case 2: return null; default: return v; }
            }, false);
            // 0x71027ed084: true for one step
            Gate(name + "Pulse", all, (n, v) =>
            {
                switch (n.Phase)
                {
                    case 0: if (v) n.Phase = 1; return v;
                    case 1: if (n.IsFirstRound) { n.Phase = 2; return false; } if (!v) n.Phase = 0; return v;
                    case 2: if (!v) n.Phase = 3; return false;
                    case 3: if (n.IsFirstRound) { n.Phase = 0; return v; } if (v) n.Phase = 2; return false;
                    default: return false;
                }
            }, true);
        }
        Operate("OperateAddInt", n => { var a = n.I("Int_A"); var b = n.I("Int_B"); var o = n.OI("Int"); return () => o.Set(b.Int + a.Int); });
        Operate("OperateAddIntMulti", n => { var a = n.Inputs(AIType.Int, "IntMulti"); var o = n.OI("Total"); return () => { int sum = 0; foreach (var i in a) sum += i.Int; o.Set(sum); }; });
        Operate("OperateBoolCount", n => { var a = n.Inputs(AIType.Bool, "BoolMulti"); var o = n.OI("Int"); return () => o.Set(a.Count(b => b.Bool)); });
        Operate("OperateCheckNullptr", n => { var p = n.P("ConstVoidPointer"); var no = n.OB("EqualNullptr"); var yes = n.OB("NotEqualNullptr"); return () => { no.Set(p.Pointer == null); yes.Set(p.Pointer != null); }; });
        Operate("OperateCompareF32", n => { var a = n.F("F32_A"); var b = n.F("F32_B"); var o = Order(n); return () => { float x = a.Float, y = b.Float; if (x < y) o(-1); else if (x == y) o(0); else if (x > y) o(1); }; });
        Operate("OperateCompareInt", n => { var a = n.I("Int_A"); var b = n.I("Int_B"); var o = Order(n); return () => o(a.Int.CompareTo(b.Int)); });
        Operate("OperateConditionalF32", n => { var c = n.B("Bool"); var yes = n.F("TrueValue"); var no = n.F("FalseValue"); var o = n.OF("F32"); return () => o.Set(c.Bool ? yes.Float : no.Float); });
        Operate("OperateIsInTimeRange", n =>
        {
            var ha = n.I("HourA"); var ma = n.I("MinA"); var hb = n.I("HourB"); var mb = n.I("MinB"); var hc = n.I("HourC"); var mc = n.I("MinC"); var o = n.OB("Bool");
            return () => { float from = TimeOfDay(Time(ha, ma)), to = TimeOfDay(TimeOfDay(Time(hc, mc)) - from), at = TimeOfDay(TimeOfDay(Time(hb, mb)) - from); o.Set(at < to); };
        });

        // 0x71018eb688
        Hold("HoldGeneralDelayBool", n =>
        {
            var b = n.B("Bool"); var frames = n.F("Frame"); var only = n.I("DelayBoolValue"); var o = n.OB("Bool");
            return new(() =>
            {
                if (n.Value != b.Bool) { n.Count = 0; n.Value = b.Bool; }
                if (!(n.Value ? only.Int == 2 : only.Int == 1) && n.Count < frames.Float) { n.CountUp(); return; }
                o.Set(n.Value);
            }, () => { n.Count = 0; o.Set(false); });
        });
        // 0x71018eb9b4
        Hold("HoldGeneralTimerSwitch", n =>
        {
            var on = n.B("BootUp"); var frames = n.F("Frame"); var reset = n.B("ResetTimerOnShutDown"); var o = n.OB("Bool");
            return new(() =>
            {
                if (!on.Bool) { if (reset.Bool) { n.Count = 0; n.Value = false; } }
                else if (frames.Float <= n.Count) { n.Count = 0; n.Value = !n.Value; }
                else n.CountUp();
                o.Set(n.Value);
            }, () => n.Count = 0);
        });
        Trigger("TriggerGeneralCreateRandomF32", n => { var o = n.OF("F32"); return new(() => o.Set(n.Random.GetF32()), () => o.Set(0f)); });

        // 0x710119364c. The game keeps the hash of the name from the start
        Hold("HoldBlackboardGetBool", n =>
        {
            var key = n.S("BlackboardKey"); var board = n.I("LogicBlackboardType"); var o = n.OB("Bool");
            void Get() { if (board.Int == 0) o.Set(n.Context.Blackboard[AIType.Bool, key.String]?.Bool ?? false); else if (board.Int == 1 && n.GroupBoard?.Find(BlackboardType.Bool, n.Key)?.Value is bool b) o.Set(b); }
            return new(Get, Get, () => n.Key = key.String);
        });
        // 0x7101900ab4, 0x71016a06bc: what is written for the group waits until its blackboard is brought up to date
        foreach (bool v in new[] { true, false }) Trigger("TriggerBlackBoardSetBool" + v, n =>
        {
            var key = n.S("BlackboardKey"); var board = n.I("LogicBlackboardType");
            return new(() => { if (board.Int == 1) n.GroupBoard?.WriteShared(BlackboardType.Bool, n.Key, v); else if (board.Int == 0 && n.Context.Blackboard.Target(AIType.Bool, key.String) is { } c) c.Bool = v; }, null, () => n.Key = key.String);
        });
        // these do nothing in the exe
        Hold("HoldBlackboardGetToBase", _ => new(() => { })); Trigger("TriggerBlackboardSetToBase", _ => new(() => { }));
    }

    /// <summary>The kinds of OperateAND and OperateOR. With UpdateOnce such a node still works in the step in which that comes, and then no more.</summary>
    /// <param name="work">What becomes of the value. Null: the outputs stay as they are.</param>
    /// <param name="starts">What <see cref="LogicNode.Phase"/> has to do with it when it is entered: null, nothing.</param>
    private static void Gate(string name, bool all, Func<LogicNode, bool, bool?> work, bool? starts) => Kinds.Add(name, (c, d) => new LogicNode(c, d, n =>
    {
        var a = n.Inputs(AIType.Bool, "BoolMulti"); var once = n.B("UpdateOnce"); var yes = n.OB("True"); var no = n.OB("False");
        bool Together() { foreach (var b in a) if (b.Bool != all) return !all; return all; }
        void Set(bool v) { yes.Set(v); no.Set(!v); }
        return new(() =>
        {
            if (!once.Bool) n.Once = 0;
            else
            {
                if (n.Once == 0) n.Once = 1; else if (n.Once is 1 or 2 && n.IsFirstRound) n.Once++;
                if (n.Once == 3) return;
            }
            if (work(n, Together()) is { } v) Set(v);
        }, () => { Set(Together()); n.Once = 0; if (starts != null) n.Phase = 0; });
    }, false));

    private static Action<int> Order(LogicNode n) { var a = n.OB("A_Smaller"); var e = n.OB("Equal"); var b = n.OB("A_Bigger"); return s => { a.Set(s < 0); e.Set(s == 0); b.Set(s > 0); }; }

    // 0x71027ee004, in seconds; 0x7103812960 is a day. The exe brings each number into the day twice.
    private static float Time(AIRef hour, AIRef minute) => hour.Int * 3600f + minute.Int * 60f + 0f;
    private static float TimeOfDay(float t) => IntoDay(IntoDay(t));
    private static float IntoDay(float t) { float days = t / 86400f; int whole = (int)days; if (days <= 0f && days != whole) whole--; float less = whole * 86400f; return t - less; }
}

/// <param name="Update">onUpdate: in each round. For a trigger only when IsDrive becomes true.</param>
/// <param name="Enter">onEnter</param>
/// <param name="Start">initializeParametersImpl_: only the first time.</param>
internal sealed record LogicWork(Action Update, Action? Enter = null, Action? Start = null);

/// <summary>A node of the logic of maps (game::logic::NodeBaseHold, NodeBaseOperate and NodeBaseTrigger).</summary>
internal sealed class LogicNode(AIContext context, AINode data, Func<LogicNode, LogicWork> bind, bool isTrigger) : BasicNode(context, data)
{
    private LogicWork _work = null!; private AIRef _drive; private bool _on;
    public int Once, Phase; public bool Value; public float Count; public string Key = "";
    protected override void Bind() { _work = bind(this); if (isTrigger) _drive = B("IsDrive"); }
    protected override void Initialize() => _work.Start?.Invoke();
    // enterImpl_ (0x71027ec074, 0x71027ec1e4, 0x71027ec354)
    protected override void Enter(in AIStep step) { _on = false; _work.Enter?.Invoke(); }
    protected override void Update(in AIStep step)
    {
        if (!isTrigger) { _work.Update(); return; }
        if (!_drive.Bool) _on = false; else if (!_on) { _on = true; _work.Update(); }
    }
    public bool IsFirstRound => Context.Controller.Logic?.IsFirstRound ?? true;
    /// <summary>util::VFRCounter::countup (0x7100ec98cc): by the time of the frame, not by that of the step.</summary>
    public void CountUp() => Count += Context.Controller.Logic?.FrameTime ?? 0;
    /// <summary>The blackboard that the actors of the group share.</summary>
    public Blackboard? GroupBoard => Context.Controller.Logic?.Owner switch { ActorAIGroup g => (g.Shared as GroupBlackboard)?.Values, IBlackboardHolder h => h.Group, _ => null };
}
