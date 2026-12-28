using MSysComponentSharp.LevelOfDetail;
using System.Globalization;
using System.IO.Compression;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using MSysComponentSharp;
using MSysComponentSharp.AI;
using MSysComponentSharp.Blackboards;
using MSysEngineSharp.Actors;
using MSysEngineSharp.AI;
using MSysROMSharp;
using MSysROMSharp.AI;
using MSysROMSharp.FileSystem;
using MSysROMSharp.Param;

/// <summary>
/// The cases of tools/Nodes/nodereference.py: small AI files, each around one node of this library. The nodes that feed it and its children are stand-ins on both sides, which take their answers from the
/// same row of numbers.
/// </summary>
sealed class NodeCheck : IAINodeFactory
{
    private static readonly AIType[] BoardOrder = [AIType.String, AIType.Int, AIType.Float, AIType.Bool, AIType.Vector3, AIType.Pointer];
    private static readonly string[] Strings = ["", "a", "b", "k0", "Folder/Sub/Name.one.two", "é漢 text", new('x', 100), new('y', 300)];
    private static readonly float Nan = BitConverter.UInt32BitsToSingle(0x7fc00000);      // float.NaN has the sign
    private static readonly float[] Limits = [0, 1, -1, 0.5f, 30, 90, 180, 360, 1e-6f, 1e-20f, 1000, 0.99f], Odd = [Nan, -0f, Nan, 1e-40f, -1e-30f], AllLimits = [.. Limits, .. Odd];
    private readonly List<string> _out = []; private readonly AIController _c; private readonly bool _nulls, _look, _game; private readonly AIFile[] _files; private readonly object?[] _links = new object?[4]; private readonly BasicNodes _real = new(); private readonly Someone _me;
    private readonly List<string>[] _last = [[], []]; private uint _row; private bool _odd;

    private NodeCheck(uint seed, string kind, AIFile[] files, Func<Blackboard[]> boards, byte[]? definitions = null)
    {
        if (kind.Contains("LOD") || kind.Contains("QueryVFRCounter")) _lod = (seed >> 3) % 5 != 0 ? new() : null;
        _files = files; _game = kind.EndsWith(".ainb"); _look = kind.Contains("Blackboard"); _nulls = seed % 4 == 0; _row = seed ^ 0x33333333; Vector3 home = Raw(), at = Raw(); var r = Enumerable.Range(0, 9).Select(_ => NextFloat()).ToArray();
        _row = seed ^ 0x22222222; var scale = Raw(); Next(8); var turn = Rotation();
        for (int k = 1; k < 3; k++) { var h = NextVector(); var p = NextVector(); _links[k] = new Someone($"actor{k}", Turned(Rotation(), p), Transform.Identity.At(h)); }
        _links[3] = new Nowhere(); _plugs = kind.Contains("Logic") && !kind.Contains("Logical") && !_game; if (_plugs) OpenPlugs(seed ^ 0x44444444, definitions!); _row = seed; _odd = seed % 5 == 3; var b = boards(); _me = new("actor", Turned(r, at), Turned(turn, home)) { Blackboard = b[0], Group = b[1], Scale = scale, Link = _link, HasBinder = _bound, LevelOfDetail = _lod };
        _c = new(new() { Actor = _me, Files = files, Factory = this, SlotCount = 1 + (int)((seed >> 1) % 4), Random = new(seed), Report = t => { if (!t.EndsWith("compiled into the exe") && !t.EndsWith("the blackboard of the animations")) _out.Add("not built: " + t); } });
    }

    // ---- how much of the actor is calculated. Nothing here looks at the actor for it
    private readonly LodStub? _lod;
    private sealed class LodStub() : LodState(null)
    {
        public void Change(float time, uint demand, ulong flags, uint game) { Time = time; Demand = demand; Flags = (LodFlags)flags; GameFlags = (LodGameFlags)game; }
        private static Exception No => new NotSupportedException();
        public override int Id => throw No; public override bool IsCalculating => throw No; public override bool IsPaused => throw No; public override Transform Transform => throw No; public override Vector3 Scale => throw No; public override BoundingBox Bounds => throw No;
        public override bool IsDrawable => throw No; public override bool HasCalculated => throw No; public override uint PauseMask => throw No; public override bool PauseMaskChanged => throw No; public override void WaitForPauseMask() => throw No;
        public override void SetSkipsEffects(bool on) => throw No; public override void RequestPause() => throw No; public override byte? GetInterval(int job) => throw No; public override void SetInterval(int job, byte interval) => throw No; public override byte GetOffset(int job) => throw No;
        public override float FrameTime => throw No; public override IEnumerable<LodState?> Dependents => throw No; public override LodLink? Own => throw No; public override LodLink? Bound => throw No; public override ILodPhysics? Physics => throw No; public override ILodModel? Model => throw No;
        public override ILodXLink? XLink => throw No; public override ILodEventMember? Event => throw No; public override int? SimpleMode => throw No; protected override ILodOcclusion MakeOcclusion() => throw No;
    }

    // ---- the actor's node in the logic of the map, made up
    private static readonly string[] Plugs = ["", "a", "b", "k0", "Folder/Name.one.two", "Folder/Sub/Name.one.two"];
    private readonly bool _plugs; private Action? _connect; private ActorLogicLink? _link; private bool _bound; private uint _plugRow; private readonly List<(AIType Type, AICell Cell)> _plugIn = [], _plugOut = [];
    private void OpenPlugs(uint seed, byte[] definitions)
    {
        _row = seed; int how = Next(8); Dictionary<(uint, AIType), AICell> ins = [], outs = [];
        foreach (string name in Plugs) foreach (var t in (AIType[])[AIType.Bool, AIType.Int, AIType.Float, AIType.String, AIType.Pointer]) for (int o = 0; o < 2; o++)
        {
            if (Next(3) == 0 || o == 1 && t == AIType.String) continue; var c = new AICell(t); (o == 1 ? _plugOut : _plugIn).Add((t, c)); (o == 1 ? outs : ins)[(MSysROMSharp.Hashing.Murmur3.Hash(name), t)] = c;
        }
        _link = new(); _link.Define(new LogicInputs(() => new(definitions)).Of(LogicInputs.NameOf("Work/Logic/NodeDefinition/Node/ActorLogicA.aidefn"))); _bound = how != 0; if (how < 2) _connect = () => { }; else _connect = () => _link.Connect((t, n) => ins.TryGetValue((n, t), out var c) ? new AIRef(c) : null, (t, n) => outs.GetValueOrDefault((n, t)), () => { foreach (var (t, c) in _plugOut) if (t == AIType.Pointer) c.Pointer = null; }); if (how > 2) _connect(); _plugRow = _row;
    }
    private void ChangePlugs()
    {
        uint row = _row; _row = _plugRow;
        foreach (var (t, c) in _plugIn) c.Value = t switch { AIType.Int => Next(4) != 0 ? Next(6) - 1 : Next(200) - 100, AIType.Bool => Next(2) != 0, AIType.Float => NextFloat(), AIType.String => Plugs[Next(Plugs.Length)], _ => Next(3) is var p and not 0 ? p : null };
        _plugRow = _row; _row = row;
    }
    private static Transform Turned(float[] r, Vector3 at) => new(r[0], r[1], r[2], r[3], r[4], r[5], r[6], r[7], r[8], at);

    private sealed record Someone(string Name, Transform Transform, Transform HomeNow) : IAIActor, IBlackboardHolder, ILogicHolder, ILodOwner { public LodState? LevelOfDetail { get; init; } public ActorLogicLink? Link { get; init; } public bool HasBinder { get; init; } public Blackboard? Blackboard { get; init; } public Blackboard? Group { get; init; } public Vector3 Scale { get; init; } = Vector3.One; public override string ToString() => Name; }
    private sealed class Nowhere { public override string ToString() => "actor3"; }

    // ---- the row of numbers
    private int Next(int n) { _row = _row * 1664525 + 1013904223; return (int)((_row >> 8) % (uint)n); }
    private float NextFloat() => (Next(401) - 200) / 8f;
    private Vector3 Raw() => new(NextFloat(), NextFloat(), NextFloat());
    private Vector3 NextVector() { int k = Next(8); var v = Raw(); if (k == 3 && _odd) { int at = Next(3); v[at] = Odd[Next(5)]; } return k == 4 && _me != null ? _me.Transform.Position : k == 0 ? Vector3.Zero : k == 1 ? Vector3.UnitY : k == 2 ? v with { Y = 0 } : v; }
    private float[] Rotation()
    {
        if (Next(8) == 0) return Enumerable.Range(0, 9).Select(_ => NextFloat()).ToArray();
        double x = Next(7) - 3, y = Next(7) - 3, z = Next(7) - 3, w = Next(7) - 3, n = x * x + y * y + z * z + w * w; if (n == 0) return [1, 0, 0, 0, 1, 0, 0, 0, 1];
        double s = 2.0 / n; return new[] { 1.0 - (y * y + z * z) * s, (x * y - z * w) * s, (x * z + y * w) * s, (x * y + z * w) * s, 1.0 - (x * x + z * z) * s, (y * z - x * w) * s, (x * z - y * w) * s, (y * z + x * w) * s, 1.0 - (x * x + y * y) * s }.Select(v => (float)v).ToArray();
    }
    private object? NextValue(AIType t) => t switch
    {
        AIType.Int => Next(4) != 0 ? Next(6) - 1 : Next(200) - 100, AIType.Bool => Next(2) != 0, AIType.Float => Next(3) == 0 ? (_odd ? AllLimits : Limits) is var l ? l[Next(l.Length)] : 0 : NextFloat(), AIType.String => Strings[Next(Strings.Length)],
        AIType.Vector3 => NextVector(), _ => Next(3) is var p and not 0 ? p : null,
    };
    private static bool IsMatrix(string? c) => c is "const sead::Matrix33f" or "const sead::Matrix34f" or "const sead::Vector2f" or "const sead::Quatf";
    private static bool HasMemory(string? c) => IsMatrix(c) || c is "const u32" or "const u8";

    /// <summary>What a stand-in lets a pointer lead to: always the same memory with new contents.</summary>
    private object Content(string c, object? old)
    {
        switch (c)
        {
            case "const sead::Matrix33f": { var m = old as AIMatrix33 ?? new(); var r = Rotation(); for (int k = 0; k < 9; k++) m[k] = r[k]; return m; }
            case "const sead::Matrix34f": { var m = old as AIMatrix34 ?? new(); var r = Rotation(); var v = NextVector(); for (int k = 0; k < 9; k++) m[k + k / 3] = r[k]; (m[3], m[7], m[11]) = (v.X, v.Y, v.Z); return m; }
            case "const u32": { var m = old as AIValue<uint> ?? new(0); m.Value = (uint)(Next(2) != 0 ? Next(6) : Next(1 << 20) * 4096L); return m; }
            case "const u8": { var m = old as AIValue<byte> ?? new(0); m.Value = (byte)Next(256); return m; }
            case "const sead::Vector2f": { var m = old as AIValue<Vector2> ?? new(default); var v = NextVector(); m.Value = new(v.X, v.Y); return m; }
            default: { var m = old as AIValue<Quaternion> ?? new(default); double x = Next(7) - 3, y = Next(7) - 3, z = Next(7) - 3, w = Next(7) - 3, n = Math.Sqrt(x * x + y * y + z * z + w * w); m.Value = n != 0 ? new((float)(x / n), (float)(y / n), (float)(z / n), (float)(w / n)) : new(0, 0, 0, 1); return m; }
        }
    }

    // ---- the text
    private static string Hex(float f) => float.IsNaN(f) ? "7fc00000" : BitConverter.SingleToUInt32Bits(f).ToString("x8");
    private static string All(int n, Func<int, float> at) => string.Join(' ', Enumerable.Range(0, n).Select(k => Hex(at(k))));
    private static string Text(AIType t, AIRef r, string? c) => t switch
    {
        AIType.Int => r.Int.ToString(CultureInfo.InvariantCulture), AIType.Bool => r.Bool ? "1" : "0", AIType.Float => Hex(r.Float), AIType.String => $"\"{r.String}\"", AIType.Vector3 => $"{Hex(r.Vector.X)} {Hex(r.Vector.Y)} {Hex(r.Vector.Z)}",
        _ => r.Pointer switch
        {
            null => "0", AIMatrix33 m => All(9, k => m[k]), AIMatrix34 m => All(12, k => m[k]), AIValue<uint> u => u.Value.ToString(), AIValue<byte> u => u.Value.ToString(), AIValue<Vector2> v => $"{Hex(v.Value.X)} {Hex(v.Value.Y)}",
            AIValue<Quaternion> { Value: var q } => $"{Hex(q.X)} {Hex(q.Y)} {Hex(q.Z)} {Hex(q.W)}", OverwriteParams p => "(" + string.Join(' ', Enumerable.Range(0, Math.Min(p.Count, p.Capacity)).Select(i => p[i]).Select(e => $"{(int)e.Type}:{e.Name}:{(e.Value is string s ? s : BlackboardCheck.Write(e.Value))}")) + ")", var o => o.ToString()!,
        },
    };

    // ---- the stand-ins
    public AIElement? CreateNode(AIContext context, AINode data) => data.Flags.HasFlag(AINodeFlags.ModuleCaller) ? CompiledAIModules.Contains(data.Name) ? new Node(this, context, data) : null : _game ? (Without.Contains(data.Name) ? null : _real.CreateNode(context, data)) is { } e and not StandInNode ? e : new Node(this, context, data) : data.Name is "Feeder" or "Child" or "After" ? new Node(this, context, data) : _real.CreateNode(context, data);
    /// <summary>They cannot run in the exe by themselves: they want the clock, the process of the actor or the logic of the map, which cases of their own have.</summary>
    private static readonly HashSet<string> Without = ["QueryLogicGetBool", "QueryLogicGetS32", "QueryLogicGetF32", "QueryLogicGetString", "QueryLogicGetVoidPtr", "ExecuteLogicSetBool", "ExecuteLogicSetContraryBool", "ExecuteLogicSetS32", "ExecuteLogicSetF32", "ExecuteLogicSetVoidPtr", "QueryActorHasActorLogicBinder", "QueryAvoidDuplicationRandomChoice", "QueryGenericIsSleepOrReady", "OneShotGenericDeleteThisActor", "OneShotGenericFarDeleteThisActor", "OneShotGenericResetThisActor", "OneShotGenericActorErasePauseMask", "OneShotGenericActorPushPauseMask", "QueryGenericGetCurrentSpStepRate"];
    public AIAttachmentElement CreateAttachment(AIContext context, AIAttachment data) => new Attached(this, context, data);

    private sealed class Node(NodeCheck by, AIContext context, AINode data) : AIElement(context, data)
    {
        private AIResult _answer; private readonly Dictionary<string, object> _memory = []; private string Label => $"{Context.Index}.{Data.Index} {Data.Name}";
        // it does not use them, but their expressions run, and may take random numbers
        protected override void Parse()
        {
            for (var t = AIType.Int; t <= AIType.Vector3; t++) foreach (var p in Data.Properties) if (p.Type == t) Property(t, p.Name);
            for (var t = AIType.Int; t <= AIType.Pointer; t++) foreach (var i in Data.Inputs) if (i.Type == t && !i.IsMultiple) Input(t, i.Name);
        }
        private void Answer(string what, bool first)
        {
            by._out.Add($"{what} {Label}");
            for (var t = AIType.Int; t <= AIType.Pointer; t++) foreach (var o in Data.Outputs) if (o.Type == t)
            {
                if (IsMatrix(o.Class) && (first || !by._nulls)) { } else if (by.Next(3) == 0) continue;
                var to = Output(t, o.Name)!;
                if (t != AIType.Pointer) to.Value = by.NextValue(t);
                else if (HasMemory(o.Class)) to.Pointer = by._nulls && by.Next(12) == 0 ? null : _memory[o.Name] = by.Content(o.Class!, _memory.GetValueOrDefault(o.Name));
                else if (o.Class == "game::actor::ActorLinkBase") to.Pointer = by._links[by.Next(4)];
                else to.Pointer = by.NextValue(t);
            }
            int r = by.Next(16); _answer = (AIResult)(r < 6 ? 1 : r < 10 ? 2 : r < 12 ? 0 : 3); if (Data.Children.Count > 0 && (first || by.Next(8) == 0)) SetChild(by.Next(Data.Children.Count));
        }
        protected override void Enter(in AIStep step) => Answer("enter", true);
        protected override void Update(in AIStep step) => Answer("update", false);
        protected override void Leave(in AIStep step) => by._out.Add($"leave {Label}");
        protected override AIResult GetResult() => _answer;
    }

    private sealed class Attached(NodeCheck by, AIContext context, AIAttachment data) : AIAttachmentElement(context, data)
    {
        private string Label => $"{Context.Index}.{Context.AttachmentElements.ToList().IndexOf(this)} {Data.Name}";
        protected override void Parse() { for (var t = AIType.Int; t <= AIType.Vector3; t++) foreach (var p in Data.Properties) if (p.Type == t) Property(t, p.Name); }
        protected override void Enter(in AIStep step) => by._out.Add($"attachment enter {Label}");
        protected override void Update(in AIStep step) => by._out.Add($"attachment update {Label}");
        protected override void Leave(in AIStep step) => by._out.Add($"attachment leave {Label}");
    }

    // ---- a case
    private void State()
    {
        if (_game) { AllState(); return; }
        var c = _c.Contexts[0]; _out.Add($"result {(int)c.GetResult()}");
        for (int j = 0; j < c.Slots.Count; j++) if (c.Slots[j] is { State: not AISlotState.Empty } s) _out.Add($"active 0.{j} {(s.Node is { } n ? $"0.{n.Data.Index}" : "-")} {(int)s.State}{(s.State is AISlotState.NextNow or AISlotState.NextFrame ? $" next {s.Next}" : "")}");
        var l = c.Elements.Where(e => e != null && (e.Flags & AIElementFlags.Entered) != 0).Select(e => $"{e!.Data.Index}:{(int)e.Result}{(e.Child != AIElement.NoChild ? $">{e.Child}" : "")}{(e.Skips != 0 ? $"!{e.Skips:x}" : "")}").ToArray(); if (l.Length > 0) _out.Add($"in 0 {string.Join(' ', l)}");
        if (c.Elements[0] is { Data.Outputs.Count: > 0 } x) _out.Add($"out 0 {string.Join(' ', Enumerable.Range(0, 6).SelectMany(t => x.Data.Outputs.Where(o => (int)o.Type == t).Select((o, k) => Text((AIType)t, new(x.OutputAt((AIType)t, k)), o.Class))))}");
        if (_plugs) _out.Add("plugs " + string.Join(' ', _plugOut.Select(p => Text(p.Type, new(p.Cell), null))));
        if (_lod != null) _out.Add($"lod {_lod.Demand:x} {(ulong)_lod.Flags:x} {(uint)_lod.GameFlags:x}");
        if (!_look) return;
        _out.Add("board " + string.Join(' ', BoardOrder.SelectMany(t => Enumerable.Range(0, c.Blackboard.Count(t)).Select(k => t != AIType.Pointer ? Text(t, new(c.Blackboard[t, k]), null) : c.Blackboard[t, k].Pointer switch { null => "0", int v => v.ToString(), Someone or Nowhere => "p" + c.Blackboard[t, k].Pointer!.ToString()![^1], _ => "p" }))));
        for (int k = 0; k < 2; k++) { var now = BlackboardCheck.Dump(k == 0 ? _me.Blackboard! : _me.Group!); foreach (string b in now) if (!_last[k].Contains(b)) _out.Add((k == 0 ? "own " : "group ") + b); _last[k] = now; }
    }
    private void AllState()
    {
        _out.Add($"result {(int)_c.Contexts[0].GetResult()}");
        foreach (var c in _c.Contexts)
        {
            for (int j = 0; j < c.Slots.Count; j++) if (c.Slots[j] is { State: not AISlotState.Empty } s) _out.Add($"active {c.Index}.{j} {(s.Node is { } n ? $"{n.Context.Index}.{n.Data.Index}" : "-")} {(int)s.State}{(s.State is AISlotState.NextNow or AISlotState.NextFrame ? $" next {s.Next}" : "")}");
            var l = c.Elements.Where(e => e != null && (e.Flags & AIElementFlags.Entered) != 0).Select(e => $"{e!.Data.Index}:{(int)e.Result}{(e.Child != AIElement.NoChild ? $">{e.Child}" : "")}{(e.Skips != 0 ? $"!{e.Skips:x}" : "")}").ToArray(); if (l.Length > 0) _out.Add($"in {c.Index} {string.Join(' ', l)}");
        }
        foreach (var c in _c.Contexts) foreach (var x in c.Elements) if (x is BasicNode { Data.Outputs.Count: > 0 }) _out.Add($"out {(c.Index > 0 ? $"{c.Index}." : "")}{x.Data.Index} {string.Join(' ', Enumerable.Range(0, 6).SelectMany(t => x.Data.Outputs.Where(o => (int)o.Type == t).Select((o, k) => Text((AIType)t, new(x.OutputAt((AIType)t, k)), o.Class))))}");
        for (int k = 0; k < 2; k++) { var now = BlackboardCheck.Dump(k == 0 ? _me.Blackboard! : _me.Group!); foreach (string b in now) if (!_last[k].Contains(b)) _out.Add((k == 0 ? "own " : "group ") + b); _last[k] = now; }
    }
    private void Do(string line)
    {
        var w = line.Split(' ', 3);
        switch (w[0])
        {
            case "command": _out.Add($"command {w[2]} {(_c.SetCommand(w[2], w[1] == "1") ? 1 : 0)}"); break;
            case "calc": float f = BitConverter.UInt32BitsToSingle(Convert.ToUInt32(w[1], 16)); _c.Calc(f, (float)(f / 30.0)); State(); break;
            case "leave": _c.LeaveAll(); _out.Add("left"); State(); break;
            case "plugs": ChangePlugs(); break;
            case "reset": _connect!(); break;
            case "release": _link!.Release(); break;
            case "message":
                var m = line[8..].Split('|'); _out.Add("taken " + (_link!.OnMessage(Convert.ToUInt32(m[0], 16), m[1] == "none" ? null : new(MSysROMSharp.Hashing.Murmur3.Hash(m[1]), m[2] == "1", int.Parse(m[3]), BitConverter.UInt32BitsToSingle(Convert.ToUInt32(m[4], 16)), m[5], new(1, 2, int.Parse(m[6])))) ? 1 : 0)); break;
            case "lod": if (_lod != null) { var q = line.Split(' '); _lod.Change(BitConverter.UInt32BitsToSingle(Convert.ToUInt32(q[1], 16)), Convert.ToUInt32(q[2], 16), Convert.ToUInt64(q[3], 16), Convert.ToUInt32(q[4], 16)); } break;
            case "sync": _me.Group!.Synchronize(); break;
        }
    }

    /// <summary>Reads the made-up blackboards at the head of a reference file, and makes them anew each time.</summary>
    internal static Func<Blackboard[]> Boards(JsonElement head)
    {
        var layer = new BlackboardCheck.Layer(new Nothing()); var made = new ResourceSystem(layer); var cache = new GeneralFormatCache(); var sets = new List<(string[] Tables, string Info)>();
        foreach (var s in head.EnumerateArray()) { foreach (var f in s[0].EnumerateObject()) layer.Files[f.Name] = f.Value.GetBytesFromBase64(); sets.Add(([.. s[1].EnumerateArray().Select(x => x.GetString()!)], s[2].GetString()!)); }
        GeneralFormatDocument Load(string p) => made.LoadGeneralFormat(p, null, cache);
        return () => sets.Select(s => ActorBlackboard.Make(s.Tables.Select(Load), (bool)Load(s.Info).MergedWithDefaults["IsSharedBlackboard"]!.Value!, _ => new BlackboardCheck.Counted(), default, null)).ToArray();
    }
    public static int Run(string[] args)
    {
        if (args.Length == 1) return Run([args[0], Path.Combine(Folder(), "Nodes-1.2.1.txt.gz")]) | Run([args[0], Path.Combine(Folder(), "GameNodes-1.2.1.txt.gz")]);
        string file = args[1]; int only = args.Length > 3 ? int.Parse(args[2]) : -1;
        using var g = new StreamReader(new GZipStream(File.OpenRead(file), CompressionMode.Decompress), Encoding.UTF8); var Boards = NodeCheck.Boards(JsonDocument.Parse(g.ReadLine()!).RootElement);
        int cases = 0; long lines = 0; var bad = new SortedDictionary<string, List<string>>(StringComparer.Ordinal); var kinds = new HashSet<string>(); var body = new List<string>(); string? head = g.ReadLine();
        while (head != null)
        {
            body.Clear(); string? l; while ((l = g.ReadLine()) != null && !l.StartsWith("case\t")) body.Add(l);
            var w = head.Split('\t'); lines += body.Count; kinds.Add(w[2]); string? wrong = null; List<string> mine = [];
            if (only < 0 || cases == only)
            {
                try { var c = new NodeCheck(uint.Parse(w[1]), w[2], [.. w[3].Split('|').Select(f => new AIFile(Convert.FromBase64String(f)))], Boards, w.Length > 4 ? Convert.FromBase64String(w[4]) : null); mine = c._out; foreach (string b in body) if (b.StartsWith("> ")) { mine.Add(b); c.Do(b[2..]); } }
                catch (Exception e) { wrong = $"{e.GetType().Name}: {e.Message} {e.StackTrace?.Split('\n').FirstOrDefault()?.Trim()}"; }
                int k = 0; while (k < body.Count && k < mine.Count && body[k] == mine[k]) k++;
                if (k < body.Count || k < mine.Count) { string x = k < body.Count ? body[k] : "-", y = k < mine.Count ? mine[k] : "-"; wrong = $"case {cases} line {k}\n   exe  {Cut(x, y)}\n   here {Cut(y, x)}" + (wrong == null ? "" : "\n   " + wrong); }
                if (wrong != null) { if (!bad.TryGetValue(w[2], out var list)) bad[w[2]] = list = []; list.Add(wrong); }
                if (only >= 0) { File.WriteAllLines(args[3], mine); File.WriteAllLines(args[3] + ".exe", body); }
            }
            cases++; head = l;
        }
        foreach (var (kind, list) in bad.Take(60)) Console.WriteLine($"{kind} {list.Count}: {list[0]}");
        int n = bad.Sum(b => b.Value.Count); Console.WriteLine($"{kinds.Count} kinds of nodes, {cases} cases ({lines} lines), {n} different, in {bad.Count} kinds"); return n == 0 && cases > 0 ? 0 : 1;
    }
    private sealed class Nothing : MSysROMSharp.FileSystem.IFileDevice
    {
        public string Name => "nothing"; public bool Exists(string path) => false; public bool TryRead(string path, out ReadOnlyMemory<byte> data) { data = default; return false; }
        public Stream? Open(string path) => null; public IEnumerable<string> Enumerate(string directory, string searchPattern = "*", bool recursive = false) => [];
    }
    private static string Cut(string a, string b) { int k = 0; while (k < a.Length && k < b.Length && a[k] == b[k]) k++; k = Math.Max(0, k - 60); return (k > 0 ? a[..Math.Min(30, k)] + " ... " : "") + a[k..Math.Min(a.Length, k + 160)]; }
    internal static string Folder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}
