using System.Globalization;
using System.IO.Compression;
using System.Numerics;
using System.Text;
using System.Text.Json;
using MSysComponentSharp.AI;
using MSysComponentSharp.Blackboards;
using MSysEngineSharp.Actors;
using MSysEngineSharp.AI;
using MSysROMSharp.AI;
using MSysROMSharp.FileSystem;
using MSysROMSharp.Hashing;

/// <summary>
/// The cases of tools/Nodes/logicreference.py: the logic of maps, on the files of the game. The nodes that look at the game are stand-ins on both sides, which take their answers from the same row of numbers.
/// </summary>
sealed class LogicCheck : IAINodeFactory
{
    private sealed class Shared(Blackboard board) : IBlackboardHolder { public Blackboard? Blackboard => null; Blackboard? IBlackboardHolder.Group => board; }
    private static readonly string[] Strings = ["", "a", "b", "k0", "Folder/Sub/Name.one.two", "é漢 text", new('x', 100), new('y', 300)];
    private static readonly float[] Limits = [0, 1, -1, 0.5f, 30, 90, 180, 360, 1e-6f, 1e-20f, 1000, 0.99f];
    private static readonly AIType[] BoardOrder = [AIType.String, AIType.Int, AIType.Float, AIType.Bool, AIType.Vector3, AIType.Pointer];
    private readonly List<string> _out = []; private readonly ActorLogic _logic; private readonly Dictionary<object, string> _last = []; private readonly BasicNodes _real = new(); private readonly HashSet<string> _built; private uint _row; private bool _paused, _event; private float _time; private readonly Blackboard _group; private string[]? _dump; private int _count;
    private readonly List<(string Name, AIContext Context)> _contexts = [];

    private LogicCheck(uint seed, IReadOnlyList<ActorLogicFile> files, Func<string, AIFile?> find, LogicNodeTags tags, HashSet<string> built, Blackboard group, bool look)
    {
        _group = group; if (look) _dump = []; _row = seed; _built = built;
        _logic = new(new() { Files = files, FindModule = m => find(m.Name), Tags = tags, Factory = this, Random = new(seed), IsPaused = () => _paused, HasEvents = () => _event || _count > 0, Owner = new Shared(group), FrameTime = () => _time });
        foreach (var p in _logic.Parts) if (p.Controller is { } c) foreach (var x in c.Contexts) _contexts.Add(($"{p.Index}.{x.Index}", x));
        _out.Add("contexts " + string.Join(' ', _contexts.Select(c => c.Name)));
    }

    // ---- the row of numbers
    private int Next(int n) { _row = _row * 1664525 + 1013904223; return (int)((_row >> 8) % (uint)n); }
    private float NextFloat() => (Next(401) - 200) / 8f;
    private object? NextValue(AIType t) => t switch
    {
        AIType.Int => Next(4) != 0 ? Next(6) - 1 : Next(200) - 100, AIType.Bool => Next(2) != 0, AIType.Float => Next(3) == 0 ? Limits[Next(Limits.Length)] : NextFloat(), AIType.String => Strings[Next(Strings.Length)],
        AIType.Vector3 => new Vector3(NextFloat(), NextFloat(), NextFloat()), _ => Next(3) is var p and not 0 ? p : null,
    };
    private static string Hex(float f) => float.IsNaN(f) ? "7fc00000" : BitConverter.SingleToUInt32Bits(f).ToString("x8");
    private static string Text(AIType t, AIRef r) => t switch
    {
        AIType.Int => r.Int.ToString(CultureInfo.InvariantCulture), AIType.Bool => r.Bool ? "1" : "0", AIType.Float => Hex(r.Float), AIType.String => $"\"{r.String}\"", AIType.Vector3 => $"{Hex(r.Vector.X)} {Hex(r.Vector.Y)} {Hex(r.Vector.Z)}", _ => $"{r.Pointer ?? 0}",
    };

    // ---- the stand-ins
    public AIElement? CreateNode(AIContext context, AINode data) => _built.Contains(data.Name) && _real.CreateNode(context, data) is { } n ? n : new Node(this, context, data);
    public AIAttachmentElement? CreateAttachment(AIContext context, AIAttachment data) => null;

    private sealed class Node(LogicCheck by, AIContext context, AINode data) : AIElement(context, data)
    {
        private readonly List<(string Name, AIType Type, AIRef From)> _parameters = []; private string Label => $"{by._contexts.First(c => c.Context == Context).Name}.{Data.Index} {Data.Name}";
        protected override void Parse()
        {
            _parameters.Clear();
            for (var t = AIType.Int; t <= AIType.Vector3; t++) foreach (var p in Data.Properties) if (p.Type == t) _parameters.Add(($"p{(int)t} {p.Name}", t, Property(t, p.Name)));
            for (var t = AIType.Int; t <= AIType.Pointer; t++) foreach (var i in Data.Inputs) if (i.Type == t && !i.IsMultiple) _parameters.Add(($"i{(int)t} {i.Name}", t, Input(t, i.Name)));
        }
        private void Answer(string what)
        {
            by._out.Add($"{what} {Label} {string.Join(' ', _parameters.Select(p => $"{p.Name}={Text(p.Type, p.From)}"))}".TrimEnd());
            for (var t = AIType.Int; t <= AIType.Pointer; t++) foreach (var o in Data.Outputs) if (o.Type == t && by.Next(3) != 0) Output(t, o.Name)!.Value = by.NextValue(t);
        }
        protected override void Enter(in AIStep step) => Answer("enter");
        protected override void Update(in AIStep step) => Answer("update");
        protected override void Leave(in AIStep step) => by._out.Add($"leave {Label}");
    }

    // ---- a case
    private void Changed(object of, string line) { if (_last.GetValueOrDefault(of) != line) { _last[of] = line; _out.Add(line); } }
    private void State()
    {
        foreach (var (name, c) in _contexts)
        {
            foreach (var e in c.Elements)
            {
                if (e == null || e.Data.Outputs.Count == 0) continue;
                string All(Func<AIType, int, AICell> at, int types) => string.Join(' ', Enumerable.Range(0, types).SelectMany(t => Enumerable.Range(0, e.Data.Outputs.Count(o => (int)o.Type == t)).Select(k => Text((AIType)t, new(at((AIType)t, k))))));
                Changed(e, $"out {name}.{e.Data.Index} {All(e.ShownAt, 6)}{(All(e.OutputAt, 5) is { Length: > 0 } h ? " / " + h : "")}");
            }
            var b = BoardOrder.SelectMany(t => Enumerable.Range(0, c.Blackboard.Count(t)).Select(k => Text(t, new(c.Blackboard[t, k])))).ToArray(); if (b.Length > 0) Changed(c.Blackboard, $"board {name} {string.Join(' ', b)}");
        }
        foreach (var a in _logic.Actors) if (a.InputOf(AIType.Bool, Murmur3.Hash("Logic_Create")) != null && a.InputOf(AIType.Bool, Murmur3.Hash("Logic_Delete")) != null)
            Changed(a.Binder, $"wants {_contexts.First(c => c.Context == a.Context).Name}.{a.Data.Index} {(a.Binder.IsCreate ? 1 : 0)} {(a.Binder.IsDelete ? 1 : 0)}");
        _out.Add($"state {_logic.Waits} {_logic.Entered}");
        if (_dump != null) { var now = BlackboardCheck.Dump(_group); foreach (string b in now) if (!_dump.Contains(b)) _out.Add("group " + b); _dump = [.. now]; }
    }
    private void Do(string line)
    {
        var w = line.Split(' '); float f = w[0] == "port" ? 0 : float.Parse(w[1], CultureInfo.InvariantCulture); float s = (float)(f / 30.0);
        if (w[0] is "enter" or "update" or "calc" or "leave") _time = f;
        switch (w[0])
        {
            case "enter": _logic.Enter(f, s); break; case "update": _logic.Update(f, s); break; case "leave": _logic.Leave(); break; case "calc": _logic.Calc(f, s); break;
            case "pause": _paused = f != 0; break; case "event": _event = f != 0; break; case "count": _count = (int)f; break; case "sync": _group.Synchronize(); break; case "stood": _logic.WasPaused = true; break;
            case "port": _logic.Actors.First(a => $"{_contexts.First(c => c.Context == a.Context).Name}.{a.Data.Index}" == w[1]).OutputOf(AIType.Bool, Murmur3.Hash(w[2]))!.Bool = w[3] == "1"; break;
        }
        State();
    }

    public static int WriteKinds(string[] args)
    {
        var all = LogicNodeTags.Read(ResourceSystem.OpenRomfs(args[1]).LoadByml(LogicNodeTags.Path)).ToDictionary(t => t.Node, t => t.Tags.ToArray());
        File.WriteAllLines(args[2], BasicNodes.Names.Where(n => all.TryGetValue(n, out var t) && t.Any(x => x is "Hold" or "Operate" or "Trigger")).Order(StringComparer.Ordinal)); File.WriteAllText(args[3], JsonSerializer.Serialize(all)); return 0;
    }

    /// <summary>--logic romfs [recording] [case, output]</summary>
    public static int Run(string[] args)
    {
        // Logic: files of the game with stand-ins for all nodes. GameLogic: with those that the library has. MadeLogic: made-up files for each of them
        if (args.Length == 1) return new[] { "Logic", "GameLogic", "MadeLogic" }.Select(n => Run([args[0], Path.Combine(NodeCheck.Folder(), n + "-1.2.1.txt.gz")])).Max();
        string file = args[1]; int only = args.Length > 3 ? int.Parse(args[2]) : -1; var tags = Tags(args[0]);
        using var g = new StreamReader(new GZipStream(File.OpenRead(file), CompressionMode.Decompress), Encoding.UTF8); var header = JsonDocument.Parse(g.ReadLine()!).RootElement; var boards = NodeCheck.Boards(header[1]); var files = header[0].EnumerateObject().ToDictionary(f => f.Name, f => new AIFile(f.Value.GetBytesFromBase64()));
        AIFile? Find(string name) => files.GetValueOrDefault($"Logic/{name}") ?? files.GetValueOrDefault($"CommonLogic/{name}"); var built = header[2].EnumerateArray().Select(k => k.GetString()!).ToHashSet();
        int cases = 0; long lines = 0; var bad = new List<string>(); var body = new List<string>(); string? head = g.ReadLine();
        while (head != null)
        {
            body.Clear(); string? l; while ((l = g.ReadLine()) != null && !l.StartsWith("case\t")) body.Add(l);
            if (only < 0 || cases == only)
            {
                var w = head.Split('\t'); lines += body.Count; List<string> mine = []; string? wrong = null;
                try
                {
                    if (w[^1].StartsWith('=')) { files[w[3].Split('|')[0] + ".ainb"] = new AIFile(Convert.FromBase64String(w[^1][1..])); w = w[..^1]; }
                    var parts = w[3..].Select(p => p.Split('|')).Select(p => new ActorLogicFile(p[0] + ".ain", p[1], p[2], p[2].LastIndexOf('/') is var at and >= 0 ? p[2][..at] : "", files[p[0] + ".ainb"])).ToList();
                    var c = new LogicCheck(uint.Parse(w[1]), parts, Find, tags, built, boards()[1], w[2].StartsWith("Made.") && w[2].Contains("lack")); mine = c._out; foreach (string b in body) if (b.StartsWith("> ")) { mine.Add(b); c.Do(b[2..]); }
                }
                catch (Exception e) { wrong = $"case {cases} {w[2]}: {e.GetType().Name}: {e.Message} {e.StackTrace?.Split('\n').FirstOrDefault()?.Trim()}"; }
                int k = 0; while (k < body.Count && k < mine.Count && body[k] == mine[k]) k++;
                if (k < body.Count || k < mine.Count) wrong = $"case {cases} {w[2]} line {k}\n   exe  {Cut(k < body.Count ? body[k] : "-")}\n   here {Cut(k < mine.Count ? mine[k] : "-")}" + (wrong == null ? "" : "\n   " + wrong);
                if (wrong != null) bad.Add(wrong); if (only >= 0) { File.WriteAllLines(args[3], mine); File.WriteAllLines(args[3] + ".exe", body); }
            }
            cases++; head = l;
        }
        Console.WriteLine($"logic of maps: {cases} cases, {lines} lines, {bad.Count} different"); foreach (string b in bad.Take(8)) Console.WriteLine(b); return bad.Count == 0 ? 0 : 1;
    }
    public static LogicNodeTags Tags(string romfs) => new([.. LogicNodeTags.Read(ResourceSystem.OpenRomfs(romfs).LoadByml(LogicNodeTags.Path)), ("Feeder", ["Hold"]), ("FeederInRounds", ["Operate"])]);
    private static string Cut(string s) => s.Length > 200 ? s[..200] : s;
}
