using System.IO.Compression;
using System.Numerics;
using System.Text.Json;
using MSysROMSharp.Byml;
using MSysROMSharp.FileSystem;
using MSysROMSharp.Hashing;
using MSysComponentSharp.Culling;
using MSysComponentSharp.LevelOfDetail;
using MSysEngineSharp.Game.Actors;
using MSysEngineSharp.Actors;

/// <summary>What is hidden, against what the exe itself said (tools/Culling/cullreference.py).</summary>
static class CullCheck
{
    public static int Run(string[] args)
    {
        string path = args.Length > 1 ? args[1] : Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Cull-1.2.1.txt.gz"); int cases = 0, wrong = 0, shown = 0, answers = 0; Dictionary<string, int> kinds = [];
        using var reader = new StreamReader(new GZipStream(File.OpenRead(path), CompressionMode.Decompress));
        for (string? line; (line = reader.ReadLine()) != null; cases++)
        {
            using var doc = JsonDocument.Parse(line); var root = doc.RootElement; var exe = root.GetProperty("out").EnumerateArray().Select(e => e.GetString()!).ToArray(); List<(string, string)> mine = root.TryGetProperty("system", out var system) ? Places(system) : root.TryGetProperty("actors", out _) ? Actors(root.GetProperty("c")) : Areas(root.GetProperty("c")); answers += exe.Length;
            int at = 0; while (at < exe.Length && at < mine.Count && mine[at].Item2 == exe[at]) at++; if (at == exe.Length && at == mine.Count) continue;
            wrong++; string kind = at < mine.Count ? mine[at].Item1 : "length"; kinds[kind] = kinds.GetValueOrDefault(kind) + 1; if (shown++ < 6) Console.WriteLine($"  case {cases}, answer {at} ({kind}):\n    exe  {Cut(exe.ElementAtOrDefault(at))}\n    mine {Cut(mine.ElementAtOrDefault(at).Item2)}");
        }
        foreach (var (k, n) in kinds) Console.WriteLine($"  first difference in {k}: {n}"); Console.WriteLine($"culling: {cases} cases, {answers} answers, {wrong} different"); return wrong == 0 && cases > 0 ? 0 : 1;
    }
    static string Cut(string? s) => s == null ? "nothing" : s.Length > 460 ? s[..460] + "..." : s;

    static float F(JsonElement e) => BitConverter.UInt32BitsToSingle(e.GetUInt32()); static Vector3 V(JsonElement e, int i = 0) => new(F(e[i]), F(e[i + 1]), F(e[i + 2])); static bool None(JsonElement e) => e.ValueKind == JsonValueKind.Null;
    static Transform T(JsonElement e) => new(F(e[0]), F(e[1]), F(e[2]), F(e[3]), F(e[4]), F(e[5]), F(e[6]), F(e[7]), F(e[8]), V(e, 9)); static CaveId Id(JsonElement e) => new((int)e[0].GetUInt32(), (int)e[1].GetUInt32());
    static string Hex(params IEnumerable<float> v) => string.Join(' ', v.Select(x => float.IsNaN(x) ? "nan" : BitConverter.SingleToUInt32Bits(x).ToString("x")));
    static IEnumerable<float> L(Lanes l) => [l.X, l.Y, l.Z, l.W];

    sealed class Query : ICaveQuery { public int State { get; set; } public int After; public CavePlace Result { get; set; } public void Submit(Vector3 at, Vector3 up) => State = After; }
    sealed class Info(CavePlace? place) : ICavePlaces { public CavePlace? GetCavePlace() => place; }

    static void Load(AreaCulling a, JsonElement f, List<(string, string)> r)
    {
        foreach (var x in f.GetProperty("load").EnumerateArray())
        {
            var d = x.GetProperty("dynamic"); Vector3? M(string n) => d.TryGetProperty(n, out var m) ? V(m) : null; bool on = d.TryGetProperty("IsConnectNeighborArea", out var q) && q.GetInt32() != 0; int map = x.GetProperty("map").GetInt32(), bits = x.GetProperty("bits").GetInt32();
            if (!a.Load(T(x.GetProperty("transform")), V(x.GetProperty("scale")), M("MarginPositive"), M("MarginNegative"), on, x.GetProperty("hash").GetUInt64(), map, x.GetProperty("flag").GetUInt32(), (PreActorJudge)bits)) { r.Add(("load", "full")); continue; }
            var (p, o) = a.Last(map); string S(AreaShape s) => Hex([.. L(s.Matrix.A), .. L(s.Matrix.B), .. L(s.Matrix.C), .. L(s.Matrix.D), .. L(s.Center).Take(3), s.Radius, s.RadiusSquared]); r.Add(("load", $"{S(p)} | {S(o)} {(on ? 1 : 0) | bits << 1}"));
        }
    }
    static void Enter(AreaCulling a, JsonElement f)
    {
        var g = f.GetProperty("cave"); a.Player = None(f.GetProperty("player")) ? null : V(f.GetProperty("player")); a.Cave = Id(g); a.CaveRate = F(g[2]); a.CaveDistance = F(g[3]); a.HasCave = g[4].GetInt32() != 0; int b = g[5].GetInt32(); a.IsCaveOff = (b & 1) != 0;
    }
    static List<(string, string)> Areas(JsonElement c)
    {
        var a = new AreaCulling(c.GetProperty("maps").GetInt32()); List<(string, string)> r = []; Dictionary<(uint, bool), bool> flags = [];
        foreach (var e in c.GetProperty("caves").EnumerateArray()) a.AddCave(Id(e), F(e[2]));
        var places = c.GetProperty("places").EnumerateArray().Select(p => new CulledPlace { Flags = (CulledPlaceFlags)p.GetProperty("flags").GetInt32(), Query = p.GetProperty("query").GetBoolean() ? new Query() : null }).ToArray();
        foreach (var f in c.GetProperty("frames").EnumerateArray())
        {
            foreach (var k in f.GetProperty("unload").EnumerateArray()) a.Unload(k.GetInt32());
            Load(a, f, r);
            foreach (var e in f.GetProperty("flags").EnumerateArray()) flags[(e[0].GetUInt32(), e[1].GetInt32() != 0)] = e[2].GetInt32() != 0;
            Enter(a, f);
            a.Update((h, exp) => flags.TryGetValue((h, exp), out bool v) ? v : null); r.Add(("update", a.State()));
            foreach (var p in f.GetProperty("ask").EnumerateArray()) r.Add(("status", a.GetStatus(V(p)).ToString()));
            foreach (var e in f.GetProperty("places").EnumerateArray())
            {
                var p = places[e[0].GetInt32()]; var d = e[1]; var cave = d.GetProperty("cave"); var id = Id(cave); Info? info = None(d.GetProperty("info")) ? null : new(d.GetProperty("info")[0].GetInt32() != 0 ? new CavePlace(id, F(cave[2]), F(cave[3])) : null);
                if (p.Query is Query q) { var y = d.GetProperty("bytes"); q.State = d.GetProperty("state").GetInt32(); q.After = d.GetProperty("after").GetInt32(); q.Result = None(y[0]) ? new(id, 0, y[1].GetInt32()) : new(id, y[0].GetInt32(), 0); }
                a.UpdatePlace(p, V(d.GetProperty("at")), Vector3.UnitY, info, d.GetProperty("kind").GetInt32() == 5); bool hidden = a.IsHidden(p);
                r.Add(("place", $"{p.Area:x} {(float.IsNaN(p.Position.X) ? "nan" : Hex(p.Position.X, p.Position.Y, p.Position.Z))} {p.Changes} {(int)p.Flags} {(hidden ? 10 : 1):00}"));
            }
        }
        return r;
    }

    sealed class Made(JsonElement a) : ICulledActor
    {
        public JsonElement Now; public readonly List<string> Said = []; private readonly bool _lod = a.GetProperty("lod").GetBoolean(), _brain = a.GetProperty("brain").GetBoolean(), _holder = a.GetProperty("holder").GetBoolean(); private LodGameFlags _flags;
        int I(string n) => Now.GetProperty(n).GetInt32(); Vector3? P(string n) => None(Now.GetProperty(n)) ? null : V(Now.GetProperty(n));
        public void Begin(JsonElement now)
        {
            Now = now; Said.Clear(); _flags = (LodGameFlags)now.GetProperty("lod").GetUInt32();
            if (Place.Query is Query q) { var y = now.GetProperty("bytes"); q.State = I("state"); q.After = I("after"); q.Result = new(Id(now.GetProperty("cave")), y[0].GetInt32(), 0); }
        }
        uint ICulledActor.Id => a.GetProperty("id").GetUInt32(); public Vector3 Position => V(Now.GetProperty("at")); public Vector3 Up => Vector3.UnitY; public bool IsFromCave => a.GetProperty("kind").GetInt32() == 5; public uint PauseMask => Now.GetProperty("mask").GetUInt32();
        public CulledPlace Place { get; } = new() { Flags = (CulledPlaceFlags)a.GetProperty("flags").GetInt32(), Query = a.GetProperty("query").GetBoolean() ? new Query() : null };
        public ICavePlaces? Cave { get { if (None(Now.GetProperty("info"))) return null; var c = Now.GetProperty("cave"); return new Info(I("info") != 0 ? new CavePlace(CullCheck.Id(c), F(c[2]), F(c[3])) : null); } }
        public Vector3? PausedAt => P("was"); public Vector3? UnboundPosition => P("body"); public bool IgnoresAreas => _brain && I("mark") >= 0x80; public bool IsBattlePresentation => I("fight") != 0; public bool IsHeldByNone => _holder && I("holds") != 0 && I("parent") == 0;
        public LodGameFlags? Lod { get => _lod ? _flags : null; set { if (_lod && value is { } v) _flags = v; } } public bool PausesForArea => _lod && (I("skips") & (int)LodSkips.Area) != 0;
        public void Pause() => Said.Add("pauses 1"); public void EndPause() => Said.Add("goes on 2");
    }
    static List<(string, string)> Actors(JsonElement c)
    {
        var a = new AreaCulling(c.GetProperty("maps").GetInt32()); List<(string, string)> r = []; foreach (var e in c.GetProperty("caves").EnumerateArray()) a.AddCave(Id(e), F(e[2])); var made = c.GetProperty("actors").EnumerateArray().Select(e => new Made(e)).ToArray();
        foreach (var f in c.GetProperty("frames").EnumerateArray())
        {
            Load(a, f, r); Enter(a, f); a.RunsInEvents = (f.GetProperty("cave")[5].GetInt32() & 2) != 0; a.StopsInEvents = (f.GetProperty("cave")[5].GetInt32() & 4) != 0; a.Update((_, _) => null); r.Add(("update", a.State()));
            foreach (var e in f.GetProperty("actors").EnumerateArray())
            {
                var m = made[e[0].GetInt32()]; var d = e[1]; m.Begin(d);
                // GameActor asks no further for these: a tag, a flag, one of the pouch
                if (d.GetProperty("off").GetInt32() == 0) a.Calc(m, (AreaCullingMoment)d.GetProperty("how").GetInt32(), d.GetProperty("frame").GetUInt32(), d.GetProperty("event").GetInt32() != 0 && d.GetProperty("runs").GetInt32() != 0);
                var p = m.Place; r.Add(("actor", $"{p.Area:x} {(float.IsNaN(p.Position.X) ? "nan" : Hex(p.Position.X, p.Position.Y, p.Position.Z))} {p.Changes} {(int)p.Flags} {(m.Lod is { } l ? ((uint)l).ToString("x") : "-")} {string.Join(", ", m.Said)}"));
            }
        }
        return r;
    }

    sealed class Story(JsonElement f) : IStoryValues
    {
        private readonly Dictionary<uint, uint> _exps = D(f, "exps"), _bools = D(f, "bools"), _enums = D(f, "enums"); static Dictionary<uint, uint> D(JsonElement f, string n) => f.GetProperty(n).EnumerateArray().ToDictionary(e => e[0].GetUInt32(), e => e[1].GetUInt32());
        public bool? GetBool(uint h) => _bools.TryGetValue(h, out uint v) ? v != 0 : null; public bool? GetBoolExp(uint h) => _exps.TryGetValue(h, out uint v) ? v != 0 : null; public uint? GetEnum(uint h) => _enums.TryGetValue(h, out uint v) ? v : null;
    }
    sealed class Swarms : IMiasmaSwarms { public int Mode { get; set; } = 1; public float Value { get; set; } public bool IsInBossBattle { get; set; } public bool IsHidden { get; set; } }
    static readonly ulong[] Hashes = [0x8d432758df151371, 0xa68cdb700008a1b5, 0xd994b3861658a6ba, 0xdddf737d2a5f7b0f, 0x2523101c04ea2c9e, 0x30350cbaeaaff8d9, 0x3c860e18b23caf0f, 0x3d6c327ae80d028b, 0x7070f9cc211774c9, 0x80966b8073ea88e3, 0x8aba912775cfeef1, 0x985f8e9cdbdd7ff6, 0xd848156ba98522b9, 0x764febda00a99935, 0, 1];

    static List<(string, string)> Places(JsonElement c)
    {
        var s = new SystemCulling(); Swarms swarms = new(); List<(string, string)> r = []; static int I(bool b) => b ? 1 : 0;
        foreach (var f in c.GetProperty("frames").EnumerateArray())
        {
            var story = new Story(f); int stop = f.GetProperty("stop").GetInt32(); s.State = s.State & ~(SystemCullingState)0x140 | (SystemCullingState)f.GetProperty("state").GetInt32(); s.IsStopped = (stop & 2) != 0; s.HidesSwarms = (stop & 4) != 0;
            var w = f.GetProperty("swarm"); swarms.Value = F(w[0]); swarms.IsInBossBattle = w[1].GetInt32() != 0; swarms.IsHidden = w[2].GetInt32() != 0; if (f.GetProperty("reset").GetBoolean()) s.Reset(swarms); if (f.GetProperty("config").GetBoolean()) s.UpdateSettings(V(f.GetProperty("at")), story, swarms);
            r.Add(("settings", $"{s.Now} {(uint)s.Bits:x} {Hex(Enumerable.Range(0, 12).Select(i => s.Matrix.M(i / 4, i % 4)))} {Hex(s.At.X, s.At.Y, s.At.Z)}"));
            foreach (var a in f.GetProperty("ask").EnumerateArray()) { var at = V(a[0]); r.Add(("asked", $"{I(s.IsCulled(at, Hashes[a[1].GetInt32()]))}{I(s.IsApart(at))}{I(SystemCulling.IsAtOneOfThree(at))}")); }
            var g = f.GetProperty("cave"); var areas = new AreaCulling(1) { Player = None(f.GetProperty("player")) ? null : V(f.GetProperty("player")), Cave = new(5, 6), CaveRate = F(g[0]), CaveDistance = F(g[1]), HasCave = g[2].GetInt32() != 0, IsCaveOff = g[3].GetInt32() != 0 }; if (!None(g[4])) areas.AddCave(new(5, 6), F(g[4]));
            var told = s.Update(story, areas, swarms, f.GetProperty("event").GetString()!); var o = s.Orders;
            r.Add(("update", $"{(int)s.State:x} {swarms.Mode} | {I(o.ShowsTerrain)}{I(o.ShowsTerrain)}{I(o.Caves138B)}{I(o.Caves138B)} {I(o.ShowsForest)}{I(o.ForestDC)} {I(o.StopsGrass)} {I(o.Physics1028)} | {I(o.StopsAutoPlacement)} {o.AutoPlacement4A} {string.Join(' ', new[] { told is { } t ? $"actor {I(!t)}" : null, o.ClearsAutoPlacement ? "clear" : null }.Where(x => x != null))}" +
                $" | {I(o.HidesSky)}{I(!o.HidesSky)} | {o.Detail.ClothCount} {o.Detail.ClothTurns} {Hex(o.Detail.NearScale)} | {I(o.Graphics25)} {I(o.Graphics27)} | {s.Seen}"));
        }
        return r;
    }

    /// <summary>The areas of all maps as the exe would have them.</summary>
    public static int WriteAreas(string[] args)
    {
        var rom = ResourceSystem.OpenRomfs(args[1]); int n = 0, maps = 0; using var to = new StreamWriter(args[2]) { NewLine = "\n" }; uint U(float v) => BitConverter.SingleToUInt32Bits(v);
        foreach (string file in Directory.EnumerateFiles(Path.Combine(args[1], "Banc"), "*.bcett.byml.zs", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var banc = rom.LoadBanc(Path.GetRelativePath(args[1], file).Replace('\\', '/')[..^3]); bool any = false;
            foreach (var a in banc.Actors) if (a.Gyaml == "AreaCulling")
            {
                any = true; n++; Dictionary<string, object> d = []; var it = a.Dynamic;
                foreach (string m in new[] { "MarginPositive", "MarginNegative" }) if (it.IsValid && it.TryGetIterByKey(m, out var v)) d[m] = Enumerable.Range(0, 3).Select(k => v.TryGetFloatByIndex(k, out float x) ? U(x) : 0).ToArray();
                if (it.IsValid && it.TryGetBoolByKey("IsConnectNeighborArea", out bool on)) d["IsConnectNeighborArea"] = on ? 1 : 0; var w = a.Transform;
                to.WriteLine(JsonSerializer.Serialize(new { transform = new[] { w.M(0, 0), w.M(0, 1), w.M(0, 2), w.M(1, 0), w.M(1, 1), w.M(1, 2), w.M(2, 0), w.M(2, 1), w.M(2, 2), w.M(0, 3), w.M(1, 3), w.M(2, 3) }.Select(U), scale = new[] { U(a.Scale.X), U(a.Scale.Y), U(a.Scale.Z) }, hash = a.Hash,
                    flag = a.Presence is { FlagName.Length: > 0 } s ? s.Hash : 0u, bits = a.Presence is { IsNegation: true } ? 2 : 0, map = 0, dynamic = d }));
            }
            if (any) maps++;
        }
        Console.WriteLine($"{n} areas in {maps} maps"); return 0;
    }
}
