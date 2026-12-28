using System.Numerics;
using MSysComponentSharp.AI;
using MSysEngineSharp.Actors;
using MSysEngineSharp.AI;
using MSysEngineSharp.Game.Actors;
using MSysROMSharp.Actor;
using MSysROMSharp.Byml;
using MSysROMSharp.AI;
using MSysROMSharp.Hashing;

namespace MSysComponentSharp;

/// <summary>game::component::ActorLogicNode: connects the actor with the node that stands for it in the logic of the map.</summary>
public sealed class ActorLogicNode(ActorBase actor, ActorComponent? data, LogicInputs? definitions = null) : GameComponent(actor, data)
{
    public const int Slot = 26;
    public ActorLogicLink Link { get; } = new();
    // 0x71010f3474
    protected override void PostInitialize() { if (Data is { } d) Link.Define(definitions?.Of(LogicInputs.NameOf(d.Reference))); }
    // 0x710272236c
    protected override void Reset() { if (Actor.PreActor?.Presence is ActorLogicBinder { Node: { } n }) Link.Connect(n); }
    protected override void Call(string method, string function, in ActorCalcArg arg) { if (function.EndsWith("::onTakeOver")) Link.Release(); }
    protected override bool OnMessage(in ActorMessage message) => Link.OnMessage(message.Type, message.Data as LogicInputChange);
}

/// <summary>What the messages 0x7a200000 to 0x7a20000b bring (0x24 bytes): the input, by the hash of its name, and a value of the kind that the message is for.</summary>
public sealed record LogicInputChange(uint Name, bool Bool = false, int Int = 0, float Float = 0, string String = "", Vector3 Vector = default);

/// <summary>The inputs of the nodes that stand for actors, with their defaults: "Inputs" of each entry in the file with the definitions of nodes (engine::ai::AIModule +0x38).</summary>
public sealed class LogicInputs(Func<ByamlDocument?> load)
{
    public readonly record struct Input(AIType Type, uint Name, object Default);
    private ByamlNode? _root; private bool _loaded; private readonly Dictionary<string, Input[]> _known = new(StringComparer.Ordinal);
    public LogicInputs(MSysROMSharp.FileSystem.ResourceSystem resources) : this(() => resources.Exists(LogicNodeTags.Path) ? new(resources.Load(LogicNodeTags.Path).Data) : null) { }

    /// <summary>The name of the entry: that of the file without its folders and its extension.</summary>
    public static string NameOf(string path) { string p = RuntimePath.Format(path, 127); p = p[(p.LastIndexOfAny(['/', '\\']) + 1)..]; int dot = p.LastIndexOf('.'); return dot < 0 ? p : p[..dot]; }
    /// <summary>Null: the file has no such node.</summary>
    public IReadOnlyList<Input>? Of(string node)
    {
        if (_known.TryGetValue(node, out var known)) return known;
        if (!_loaded) { _loaded = true; if (load() is { } d) _root = ByamlNode.FromIter(d.Root); }
        if (_root?[node]?["Inputs"] is not { } inputs) return null; var all = new List<Input>();
        void Add(string key, AIType type, Func<ByamlNode?, object> read) { if (inputs[key] is { } l) foreach (var (name, e) in l.AsDictionary) all.Add(new(type, Murmur3.Hash(name), read(e["default"]))); }
        Add("Bool", AIType.Bool, n => n?.Value is true); Add("Int", AIType.Int, n => n?.Value is int v ? v : 0);
        // the file has them as text, but the exe only wants a number (tryGetFloatByKey). It does not see that it got none, and goes on with what is left on the stack: the upper half of an address. As a float that is
        // less than 1e-42
        Add("Float", AIType.Float, n => n?.Value is float v ? v : 0f);
        Add("String", AIType.String, n => n?.Value as string ?? "");
        Add("Vector3", AIType.Vector3, n => n is { IsArray: true } && n.AsArray is { Count: >= 3 } v ? new Vector3(v[0].Value as float? ?? 0, v[1].Value as float? ?? 0, v[2].Value as float? ?? 0) : Vector3.Zero);
        return _known[node] = [.. all];
    }
}

/// <summary>
/// The actor's end of the logic: what its AI and its components use to read the inputs of the node that stands for it, and to write its outputs. Before the actor begins to calculate, without a node, and once the map has
/// taken its PreActor back, the inputs have the defaults of the node's definition. Messages can put other values in place of the inputs, but only of those that the definition has.
/// </summary>
public sealed class ActorLogicLink
{
    private sealed class Entry(object value) { public readonly object Default = value; public object Value = value; public bool IsOn; }
    private readonly Dictionary<(AIType, uint), Entry> _entries = []; private Func<AIType, uint, AIRef?>? _in; private Func<AIType, uint, AICell?>? _out; private Action? _clear; private LogicInputChange _last = new(Murmur3.Hash(""));
    /// <summary>+0x30.</summary>
    public bool IsReleased { get; private set; } = true;

    public void Define(IEnumerable<LogicInputs.Input>? inputs) { foreach (var i in inputs ?? []) _entries[(i.Type, i.Name)] = new(i.Default); }
    /// <summary>onReset (0x710272236c): once the actor begins to calculate.</summary>
    public void Connect(LogicActorNode n) => Connect(n.InputOf, n.OutputOf, () => { foreach (var o in n.Data.Outputs) if (o.Type == AIType.Pointer) n.OutputOf(AIType.Pointer, Murmur3.Hash(o.Name))!.Pointer = null; });
    /// <summary>The same with inputs and outputs from elsewhere.</summary>
    public void Connect(Func<AIType, uint, AIRef?> inputs, Func<AIType, uint, AICell?> outputs, Action clear) { _in = inputs; _out = outputs; _clear = clear; IsReleased = false; }
    /// <summary>onTakeOver (0x7101407294): the map takes its PreActor back, and the actor goes on without. Its pointers must not stay in the logic.</summary>
    public void Release() { _clear?.Invoke(); IsReleased = true; }

    /// <summary>onTransceiverMessage (0x71027223a0). 0 to 4 put a bool, whole number, float, text or vector in place of an input, 5 to 9 take it away again. 10 and 11 set a mark (+0x78) that nothing was found to read.</summary>
    public bool OnMessage(uint type, LogicInputChange? data)
    {
        if (type is < 0x7a200000 or > 0x7a20000b) return false;
        if (data != null) _last = data; uint k = type - 0x7a200000; if (k > 9) return true;
        AIType t = (k % 5) switch { 0 => AIType.Bool, 1 => AIType.Int, 2 => AIType.Float, 3 => AIType.String, _ => AIType.Vector3 };
        if (!_entries.TryGetValue((t, _last.Name), out var e)) return true;
        if (e.IsOn = k < 5) e.Value = t switch { AIType.Bool => _last.Bool, AIType.Int => _last.Int, AIType.Float => _last.Float, AIType.String => _last.String, _ => _last.Vector };
        return true;
    }

    private T Get<T>(AIType type, uint name, T none, Func<AIRef, T> read)
    {
        var e = _entries.GetValueOrDefault((type, name)); if (e is { IsOn: true }) return (T)e.Value;
        return !IsReleased ? _in!(type, name) is { } r ? read(r) : none : e != null ? (T)e.Default : none;
    }
    private AICell? To(AIType type, uint name) => IsReleased ? null : _out!(type, name);
    /// <summary>getBool (0x71008ce360).</summary>
    public bool GetBool(uint name) => Get(AIType.Bool, name, false, r => r.Bool);
    /// <summary>getS32 (0x7101575010).</summary>
    public int GetInt(uint name) => Get(AIType.Int, name, 0, r => r.Int);
    /// <summary>getFloat (0x710157518c).</summary>
    public float GetFloat(uint name) => Get(AIType.Float, name, 0f, r => r.Float);
    /// <summary>getString (0x7101575318).</summary>
    public string GetString(uint name) => Get(AIType.String, name, "", r => r.String);
    /// <summary>getVoidPtr (0x71015754cc). These have no defaults.</summary>
    public object? GetPointer(uint name) => IsReleased ? null : _in!(AIType.Pointer, name)?.Pointer;
    /// <summary>setBool (0x7100e798e8). False: there is no such output.</summary>
    public bool Set(uint name, bool value) { if (To(AIType.Bool, name) is not { } o) return false; o.Bool = value; return true; }
    /// <summary>setS32 (0x7101575554).</summary>
    public bool Set(uint name, int value) { if (To(AIType.Int, name) is not { } o) return false; o.Int = value; return true; }
    /// <summary>setF32 (0x7101575664).</summary>
    public bool Set(uint name, float value) { if (To(AIType.Float, name) is not { } o) return false; o.Float = value; return true; }
    /// <summary>setVoidPtr (0x71015756ec).</summary>
    public bool SetPointer(uint name, object? value) { if (To(AIType.Pointer, name) is not { } o) return false; o.Pointer = value; return true; }
}

/// <summary>What a node may ask about the logic of the map, for actors that are not of the engine.</summary>
public interface ILogicHolder { ActorLogicLink? Link { get; } bool HasBinder { get; } }

/// <summary>ExecuteLogicSet...: writes an output of the actor's node when it is entered, and in each frame.</summary>
internal sealed class LogicSetNode(AIContext context, AINode data, Action<LogicSetNode, ActorLogicLink> work, Action<LogicSetNode, ActorLogicLink>? left = null) : BasicNode(context, data)
{
    private AIRef _name, _contrary; private bool _two;
    public uint Name, Contrary;
    protected override void Bind() { _name = S("PlugName"); _two = Data.Name == "ExecuteLogicSetContraryBool"; if (_two) _contrary = S("ContraryPlugName"); }
    // 0x7101cd940c, 0x7101cd8af8
    protected override void Initialize() { Name = Murmur3.Hash(_name.String); if (_two) Contrary = Murmur3.Hash(_contrary.String); }
    // 0x7101cd9464. It does not look at the second name again
    protected override void Enter(in AIStep step) { Name = Murmur3.Hash(_name.String); Work(work); Succeed(); }
    protected override void Update(in AIStep step) { if (Has(AIElementFlags.Updated)) Work(work); }
    protected override void Leave(in AIStep step) { if (left != null) Work(left); }
    private void Work(Action<LogicSetNode, ActorLogicLink> what) { if (Link is { } l) what(this, l); }
}
