using MSysComponentSharp.LevelOfDetail;
using System.Numerics;
using MSysComponentSharp.Blackboards;
using MSysEngineSharp.Actors;
using MSysEngineSharp.AI;
using MSysEngineSharp.Processes;
using MSysEngineSharp.Systems;
using MSysROMSharp.AI;

namespace MSysComponentSharp.AI;

/// <summary>A value that a pointer of an AI leads to, if it is not a class of its own: a uint, a Vector2, a Quaternion.</summary>
public sealed class AIValue<T>(T value) where T : struct { public T Value { get; set; } = value; }

/// <summary>For an actor that is not an <see cref="ActorBase"/> but has blackboards.</summary>
public interface IBlackboardHolder { Blackboard? Blackboard { get; } Blackboard? Group { get; } Vector3 Scale => Vector3.One; }

/// <summary>Where a node writes. Without such an output nothing happens.</summary>
internal readonly struct Out(AICell? cell, bool isRead = false)
{
    public bool Is => cell != null;
    /// <summary>The file says that another node reads it. Some nodes write a pointer only then.</summary>
    public bool IsRead => isRead;
    public void Set(Real v) { if (cell != null) cell.Float = v; }
    public void Set(Vec v) { if (cell != null) cell.Vector = v; }
    public void Set(int v) { if (cell != null) cell.Int = v; }
    public void Set(bool v) { if (cell != null) cell.Bool = v; }
    public void Set(string v) { if (cell != null) cell.String = v; }
    public void Point(object? v) { if (cell != null && isRead) cell.Pointer = v; }
    public void PointAlways(object? v) { if (cell != null) cell.Pointer = v; }
}

/// <summary>What the nodes of this library have in common.</summary>
internal abstract class BasicNode(AIContext context, AINode data) : AIElement(context, data)
{
    private bool _known;
    /// <summary>For queries OutputOnlyOnEnter, for one-shots ExecuteEveryFrame, for selectors SelectChildOnEnterOnly (the flag 0x200000).</summary>
    protected bool Setting { get; private set; }
    /// <summary>What <see cref="Setting"/> is called in the file. The game reads it once.</summary>
    protected virtual string? SettingName => null;

    protected sealed override void Parse() { Bind(); if (_known) return; _known = true; if (SettingName is { } s) Setting = Property(AIType.Bool, s).Bool; Initialize(); }
    /// <summary>parseParameters_</summary>
    protected abstract void Bind();
    /// <summary>initializeParametersImpl_: only the first time.</summary>
    protected virtual void Initialize() { }

    public AIRef F(string name) => Input(AIType.Float, name);
    public AIRef V(string name) => Input(AIType.Vector3, name);
    public AIRef I(string name) => Input(AIType.Int, name);
    public AIRef B(string name) => Input(AIType.Bool, name);
    public AIRef S(string name) => Input(AIType.String, name);
    public AIRef P(string name) => Input(AIType.Pointer, name);
    public AIRef PF(string name) => Property(AIType.Float, name);
    public AIRef PV(string name) => Property(AIType.Vector3, name);
    public AIRef PI(string name) => Property(AIType.Int, name);
    public AIRef PB(string name) => Property(AIType.Bool, name);
    public AIRef PS(string name) => Property(AIType.String, name);
    public Out OF(string name) => new(Output(AIType.Float, name));
    public Out OV(string name) => new(Output(AIType.Vector3, name));
    public Out OI(string name) => new(Output(AIType.Int, name));
    public Out OB(string name) => new(Output(AIType.Bool, name));
    public Out OS(string name) => new(Output(AIType.String, name));
    public Out OP(string name) => new(Output(AIType.Pointer, name), Data.Outputs.Any(o => o.Type == AIType.Pointer && o.Name == name && o.Flag));

    /// <summary>The time of the step that runs, in frames of 1/30 s.</summary>
    public Real Frames { get; protected set; }
    public Real Seconds { get; protected set; }
    /// <summary>It was entered before this step.</summary>
    public bool IsEntered => Has(AIElementFlags.Entered);
    public SeadRandom Random => Context.Controller.Random;
    public Transform Place => Context.Controller.Actor?.Transform ?? Transform.Identity;
    public Transform Home => Context.Controller.Actor?.HomeNow ?? Transform.Identity;
    public IAIActor? Actor => Context.Controller.Actor;
    protected void Time(in AIStep step) { Frames = step.Frames; Seconds = step.Seconds; }
    public void Succeed() => Result = AIResult.Success;
    public void Fail() => Result = AIResult.Failure;
    /// <summary>1 - (1 - rate) to the power of the time: how much of the way is left out when a part of it goes in each frame.</summary>
    public Real Rate(Real rate) => 1f - Real.Pow(1f - rate, Frames);
    public AIStep Step => Context.Controller.Step;

    // ---- blackboards ----
    /// <summary>That of the actor (ActorBase::getBlackboard).</summary>
    public Blackboard? Own => Actor switch { ActorBase a => a.Get<ActorBlackboard>(ComponentSlots.Blackboard)?.Values, IBlackboardHolder h => h.Blackboard, _ => null };
    /// <summary>That of the AI group the actor belongs to (+0x30 of its PreActor, 0x71010e3f2c).</summary>
    public Blackboard? Group => Actor switch { ActorBase a => a.Get<ActorBlackboard>(ComponentSlots.Blackboard)?.Group, IBlackboardHolder h => h.Group, _ => null };
    /// <summary>The actor's end of the logic of the map (the component ActorLogicNode).</summary>
    /// <summary>What the LODComponent of the actor knows. Null: it has none.</summary>
    protected internal LodState? Lod => Actor switch { ActorBase a => a.Get<ActorLod>(ComponentSlots.LOD)?.State, ILodOwner h => h.LevelOfDetail, _ => null };
    public ActorLogicLink? Link => Actor switch { ActorBase a => a.Get<ActorLogicNode>(ActorLogicNode.Slot)?.Link, ILogicHolder h => h.Link, _ => null };
    /// <summary>What a node finds in one of the four blackboards it may name: 0 that of the AI, 1 that of the actor, 2 that of its group, 3 that of its animations. Null: there is no such entry.</summary>
    public object? Look(int board, BlackboardType type, string name)
    {
        switch (board)
        {
            case 0: return BlackboardEntry.AITypeOf(type) is { } t ? Context.Blackboard.Target(t, name)?.Value : null;
            case 1: return Own?.Find(type, name)?.Value;
            case 2: return Group?.Find(type, name)?.Value;
            case 3: Context.Controller.Report("AI: the blackboard of the animations"); return null;
            default: return null;
        }
    }

    /// <summary>The actor that a pointer leads to (a BaseProcLink in the game). Null: there is none, or it is about to go.</summary>
    public static IAIActor? Linked(AIRef r) => r.Pointer switch { ActorBase a => a.State < ProcessState.Delete ? a : null, IAIActor other => other, _ => null };

    /// <summary>Its value never changes: it is written now, and the node does nothing when it is entered, runs and is left.</summary>
    public void IsConstant() => Skips |= 0xc1;
    /// <summary>The file gives this input its value itself, and says so.</summary>
    public bool IsFixed(AIType type, string name) => Data.Inputs.Any(i => i.Type == type && i.Name == name && i.Connections.Count == 0 && !i.IsMultiple && (i.Flags.Raw & 0xfe7fffff) == 0 && (i.Flags.Raw & 0x800000) != 0);
    public void WorksOnce() => RunsOnce();
    /// <summary>After it was entered it does nothing more (0x71010e5780 and others).</summary>
    protected void RunsOnce(bool children = true)
    {
        bool a = !Has(AIElementFlags.HasAttachments), t = !Has(AIElementFlags.HasTransitions); Skips = (byte)(Skips & 0xc0 | 6 | (children ? 32 : 0) | (a ? 8 : 0) | (t ? 16 : 0) | (children && a && t ? 1 : 0));
    }
}

/// <summary>When the work of a node is done, and what it says about itself.</summary>
[Flags]
internal enum Runs
{
    /// <summary>At the start, and in each step but the first of those that come after it.</summary>
    Plain = 0,
    /// <summary>In that first step too.</summary>
    Always = 1,
    /// <summary>It succeeds when it is entered.</summary>
    Succeeds = 2,
    /// <summary>With the setting OutputOnlyOnEnter it runs at the start only.</summary>
    MayRunOnce = 4,
    /// <summary>It runs once more when it is left.</summary>
    WhenLeft = 8,
    /// <summary>engine::ai::QueryBase.</summary>
    Query = Succeeds | MayRunOnce,
}

/// <summary>A node that works out values: all it does is one function. Those that remember something keep it in the class they are bound with.</summary>
internal sealed class ValueNode(AIContext context, AINode data, Func<ValueNode, Action?> bind, Runs runs) : BasicNode(context, data)
{
    private Action? _work;
    protected override string? SettingName => (runs & Runs.MayRunOnce) != 0 ? "OutputOnlyOnEnter" : null;
    protected override void Bind() => _work = bind(this);
    /// <summary>Is done once, when all inputs are known.</summary>
    public Action? Start;
    protected override void Initialize() => Start?.Invoke();
    protected override void Enter(in AIStep step)
    {
        Time(step); _work?.Invoke(); if ((runs & Runs.MayRunOnce) != 0 && Setting) RunsOnce(); if ((runs & Runs.Succeeds) != 0) Succeed();
    }
    protected override void Update(in AIStep step) { if ((runs & Runs.Always) == 0 && !Has(AIElementFlags.Updated)) return; Time(step); _work?.Invoke(); }
    protected override void Leave(in AIStep step) { if ((runs & Runs.WhenLeft) == 0) return; Time(step); _work?.Invoke(); }
}

/// <summary>engine::ai::OneShotBase: does one thing when it is entered, or in each frame with the setting ExecuteEveryFrame. It says itself how it went.</summary>
internal sealed class OneShotNode(AIContext context, AINode data, Func<OneShotNode, Action> bind) : BasicNode(context, data)
{
    private Action _work = null!;
    protected override string SettingName => "ExecuteEveryFrame";
    protected override void Bind() => _work = bind(this);
    // 0x7102adbbb4
    protected override void Enter(in AIStep step) { Time(step); _work(); if (!Setting) RunsOnce(); else Skips &= 0xc0; }
    protected override void Update(in AIStep step) { if (!Has(AIElementFlags.Updated)) return; Time(step); _work(); }
}

/// <summary>engine::ai::SelectorBase: chooses one of its children, and says what that says.</summary>
internal abstract class SelectorBase(AIContext context, AINode data) : BasicNode(context, data)
{
    private bool _keepsBusyChild;
    protected override string SettingName => "SelectChildOnEnterOnly";
    protected override void Initialize() => _keepsBusyChild = Property(AIType.Bool, "NoChangeWhenChildIsBusy").Bool;
    /// <summary>It looks after a busy child itself.</summary>
    protected virtual bool ChoosesWhileBusy => false;
    protected bool KeepsBusyChild => _keepsBusyChild;
    /// <param name="first">It was entered in this step.</param>
    protected abstract void Select(bool first);
    // 0x71011f5a40
    protected override void Enter(in AIStep step) { Time(step); Select(true); if (Setting) StaysAsItIs(); }
    // 0x7102adbcf8
    protected override void Update(in AIStep step) { if (!Has(AIElementFlags.Updated) || !ChoosesWhileBusy && _keepsBusyChild && IsChildBusy) return; Time(step); Select(false); }
    /// <summary>0x71011f5aa4</summary>
    protected void StaysAsItIs() => RunsOnce(Data.Children.Count == 0);

    /// <summary>0x71010defb0. A child that is cut off is done.</summary>
    public AIResult ChildResult => Child == NoChild ? Has(AIElementFlags.ChildIsCutOff) ? AIResult.Success : AIResult.None : ChildAt(Child) is { } c ? Ask(c) : AIResult.None;
    protected override AIResult GetResult() => ChildResult;
    /// <summary>isChildFinished (0x7100fd1ba8)</summary>
    protected bool IsChildDone => ChildResult.IsDone();
    /// <summary>Unless it runs already. A name that is not there chooses nothing.</summary>
    protected void Choose(byte child) { if (child != NoChild) TrySetChild(child); }
    /// <summary>From the start, even if it runs already.</summary>
    protected void ChooseAgain(byte child) { if (child != NoChild) ChooseChild(child); }
}

/// <summary>A selector without anything of its own to remember.</summary>
internal sealed class ChoiceNode(AIContext context, AINode data, Func<ChoiceNode, Func<bool, byte?>> bind, bool again = false) : SelectorBase(context, data)
{
    private Func<bool, byte?> _work = null!;
    protected override void Bind() => _work = bind(this);
    protected override void Select(bool first) { if (_work(first) is not { } c) return; if (again) ChooseAgain(c); else Choose(c); }
    public byte At(string child) => FindChild(child);
    public byte Current => Child;
}
