using System.Globalization;
using System.IO.Compression;
using System.Numerics;
using System.Text;
using System.Text.Json;
using MSysComponentSharp.Blackboards;
using MSysEngineSharp.AI;
using MSysROMSharp;
using MSysROMSharp.Actor;
using MSysROMSharp.Archive;
using MSysROMSharp.AI;
using MSysROMSharp.Banc;
using MSysROMSharp.Byml;
using MSysROMSharp.FileSystem;
using MSysROMSharp.Hashing;
using MSysROMSharp.Param;

static class BlackboardCheck
{
    /// <summary>The romfs, and in front of it the made-up tables.</summary>
    internal sealed class Layer(IFileDevice below) : IFileDevice
    {
        public readonly Dictionary<string, byte[]> Files = [];
        public string Name => "made up";
        public bool Exists(string path) => Files.ContainsKey(path) || below.Exists(path);
        public bool TryRead(string path, out ReadOnlyMemory<byte> data) { if (!Files.TryGetValue(path, out var f)) return below.TryRead(path, out data); data = f; return true; }
        public Stream? Open(string path) => Files.TryGetValue(path, out var f) ? new MemoryStream(f, false) : below.Open(path);
        public IEnumerable<string> Enumerate(string directory, string searchPattern = "*", bool recursive = false) => below.Enumerate(directory, searchPattern, recursive);
    }
    internal sealed class Counted : IBlackboardCustomValue { public int Resets, Mark; public void Reset() => Resets++; public void CopyFrom(IBlackboardCustomValue other) => Mark = ((Counted)other).Mark; }

    public static int Run(string[] args)
    {
        string file = args.Length > 2 ? args[2] : Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Blackboard-1.2.1.txt.gz");
        var sys = ResourceSystem.OpenRomfs(args[1]); var layer = new Layer(sys.Device); var made = new ResourceSystem(layer); var cache = new GeneralFormatCache(); int cases = 0, steps = 0, values = 0, wrong = 0, shown = 0;
        var loader = new ActorLoader(sys);       // real tables are in the packs of the actors
        using var r = new StreamReader(new GZipStream(File.OpenRead(file), CompressionMode.Decompress));
        while (r.ReadLine() is { } line)
        {
            var c = JsonDocument.Parse(line).RootElement; cases++; if (c.TryGetProperty("files", out var files)) foreach (var f in files.EnumerateObject()) layer.Files[f.Name] = f.Value.GetBytesFromBase64();
            var b = Make(sys, c.TryGetProperty("actor", out var actor) ? loader.Load(actor.GetString()!).Pack : null, made, cache, c); var expected = c.GetProperty("out"); string where = c.GetProperty("info").GetString()!.Split('/')[^1];
            var now = Dump(b); var first = expected[0].EnumerateArray().Select(x => x.GetString()!).ToArray(); values += now.Count; Compare("start", [$"{(b.IsShared ? 0x14 : 0)} {(b.IsShared ? 1 : 0)}", .. now], first); int n = 1;
            var accessor = new BlackboardAccessor(b, new(null));
            foreach (var o in c.GetProperty("ops").EnumerateArray())
            {
                var want = expected[n++].EnumerateArray().Select(x => x.GetString()!).ToArray(); steps++; string got;
                try { got = Step(b, accessor, o, want[0].Split(' ').Length); } catch (Exception e) { got = $"{e.GetType().Name} {e.Message}"; }
                var next = Dump(b); Compare($"step {n - 2} {Short(o.GetRawText())}", [got, .. next.Where((l, i) => l != now[i])], want); now = next;
            }
            void Compare(string what, List<string> have, string[] want)
            {
                if (have.SequenceEqual(want)) return; wrong++; if (shown++ >= 12) return; int i = 0; while (i < have.Count && i < want.Length && have[i] == want[i]) i++;
                Console.WriteLine($"{where} {what}\n   here {Short(i < have.Count ? have[i] : "-")}\n   exe  {Short(i < want.Length ? want[i] : "-")}");
            }
        }
        Console.WriteLine($"{cases} blackboards with {values} values, {steps} steps, {wrong} different"); return wrong == 0 && cases > 0 ? 0 : 1;
    }
    private static string Short(string s) => s.Length > 170 ? s[..170] + "..." : s;

    private static Blackboard Make(ResourceSystem sys, SarcArchive? pack, ResourceSystem made, GeneralFormatCache cache, JsonElement c)
    {
        GeneralFormatDocument Load(string p) => pack != null ? sys.LoadGeneralFormat(p, pack, cache) : made.LoadGeneralFormat(p, null, cache);
        string info = c.GetProperty("info").GetString()!; bool shared = !info.StartsWith('.') && (bool)Load(info).MergedWithDefaults["IsSharedBlackboard"]!.Value!;
        return ActorBlackboard.Make(c.GetProperty("tables").EnumerateArray().Select(t => Load(t.GetString()!)), shared, _ => new Counted(), c.TryGetProperty("dyn", out var d) ? Iter(d) : default, c.TryGetProperty("over", out var o) ? Overwrites(o, c.GetProperty("cap").GetInt32()) : null);
    }
    private static ByamlIter Iter(JsonElement base64) => new(new ByamlDocument(base64.GetBytesFromBase64()));
    private static OverwriteParams Overwrites(JsonElement list, int capacity)
    {
        var p = new OverwriteParams(capacity); foreach (var e in list.EnumerateArray()) { var t = (BlackboardType)e[0].GetInt32(); p.Add(t, e[1].GetString()!, Value(t, e[2])); } return p;
    }

    private static string Step(Blackboard b, BlackboardAccessor accessor, JsonElement o, int answers)
    {
        switch (o[0].GetString())
        {
            case "set": { var t = (BlackboardType)o[1].GetInt32(); return b.Set(t, Murmur3.Hash(o[2].GetString()!), Value(t, o[3])) ? "1" : "0"; }
            case "setkey": return b.Set(BlackboardType.Bool, o[1].GetString()!, o[2].GetInt32() != 0) ? "1" : "0";
            case "get":
                {
                    var t = (BlackboardType)o[1].GetInt32(); string name = o[2].GetString()!; int i = b.IndexOf(t, name), h = b.IndexOf(t, Murmur3.Hash(name)); 
                    var cell = accessor.Find(new() { Name = name, Type = BlackboardEntry.AITypeOf(t)!.Value, Default = null, Description = null!, FileName = "Work/Component/X.engine__component__BlackboardParamTable.gyml", IsShared = false }); int a = cell == null ? -1 : b[t].ToList().FindIndex(e => e.Cell == cell); if (a != i) return $"{i}, by the accessor {a}";
                    return string.Join(' ', Enumerable.Range(0, answers).Select(n => n == 0 && t <= BlackboardType.F32 ? h : i));       // these three are asked by the hash first
                }
            case "apply": b.Apply(Overwrites(o[1], o[2].GetInt32()), o[3].GetInt32() != 0); return "";
            case "dyn": b.ApplyDynamic(Iter(o[1]), o[2].GetInt32() != 0); return "";
            case "reset": b.ResetDefaults(); return "";
            case "shared": b.WriteShared(BlackboardType.Bool, o[1].GetString()!, o[2].GetInt32() != 0); return "";
            case "sync": b.Synchronize(); return "";
            default: throw new InvalidDataException(o.GetRawText());
        }
    }

    private static float F(JsonElement e) => BitConverter.UInt32BitsToSingle(e.GetUInt32());
    private static object Value(BlackboardType t, JsonElement e) => t switch
    {
        BlackboardType.String => e.GetString()!, BlackboardType.S32 => e.GetInt32(), BlackboardType.F32 => F(e), BlackboardType.Bool => e.GetInt32() != 0, BlackboardType.Vec3f => new Vector3(F(e[0]), F(e[1]), F(e[2])),
        BlackboardType.Pointer => e.GetUInt64(), BlackboardType.S8 => e.GetSByte(), BlackboardType.S16 => e.GetInt16(), BlackboardType.S64 => e.GetInt64(), BlackboardType.U8 => e.GetByte(), BlackboardType.U16 => e.GetUInt16(),
        BlackboardType.U32 => e.GetUInt32(), BlackboardType.U64 => e.GetUInt64(), BlackboardType.F64 => BitConverter.UInt64BitsToDouble(e.GetUInt64()), BlackboardType.Vec3i => new Vector3i(e[0].GetInt32(), e[1].GetInt32(), e[2].GetInt32()),
        BlackboardType.Color => new Vector4(F(e[0]), F(e[1]), F(e[2]), F(e[3])), BlackboardType.Quatf => new Quaternion(F(e[0]), F(e[1]), F(e[2]), F(e[3])), BlackboardType.Custom => new Counted { Mark = e.GetInt32() },
        BlackboardType.Mtx33f => M33(e), _ => M34(e),
    };
    private static Matrix33 M33(JsonElement e) { Matrix33 m = default; for (int i = 0; i < 9; i++) m[i] = F(e[i]); return m; }
    private static Matrix34 M34(JsonElement e) => System.Runtime.InteropServices.MemoryMarshal.Read<Matrix34>(System.Runtime.InteropServices.MemoryMarshal.AsBytes<float>(Enumerable.Range(0, 12).Select(i => F(e[i])).ToArray()));

    internal static List<string> Dump(Blackboard b)
    {
        var all = new List<string>();
        for (var t = BlackboardType.String; t <= BlackboardType.Custom; t++)
            for (int i = 0; i < b[t].Count; i++) { var e = b[t][i]; all.Add($"{(int)t}.{i} {Hex(e.Name)} {(int)e.Flags} {e.Changes} {(e.HasNoRoom ? -1 : e.TextSize)} {(e.IsUnset ? "unset" : Write(e.Value))}"); }
        return all;
    }
    private static string Hex(string s) => Convert.ToHexStringLower(Encoding.UTF8.GetBytes(s));
    internal static string Write(object? v) => v switch
    {
        null => "0", string s => Hex(s), bool x => x ? "1" : "0", float f => Bits(f), Vector3 a => Bits(a.X, a.Y, a.Z), Vector4 a => Bits(a.X, a.Y, a.Z, a.W), Quaternion q => Bits(q.X, q.Y, q.Z, q.W),
        double d => $"{(uint)BitConverter.DoubleToUInt64Bits(d):x},{(uint)(BitConverter.DoubleToUInt64Bits(d) >> 32):x}", Vector3i a => $"{a.X},{a.Y},{a.Z}", Matrix33 m => Bits(((ReadOnlySpan<float>)m).ToArray()),
        Matrix34 m => Bits(System.Runtime.InteropServices.MemoryMarshal.Cast<Matrix34, float>(new[] { m }).ToArray()), Counted c => $"{c.Resets}:{c.Mark}", IFormattable f => f.ToString(null, CultureInfo.InvariantCulture), _ => v.ToString()!,
    };
    private static string Bits(params float[] v) => string.Join(',', v.Select(f => $"{BitConverter.SingleToUInt32Bits(f):x}"));

    // ---- the tables of the game

    /// <summary>For each actor its info and its tables.</summary>
    private static IEnumerable<(string Actor, string[] Set)> Sets(ResourceSystem sys)
    {
        var loader = new ActorLoader(sys);
        foreach (string name in loader.TableNames.Order(StringComparer.Ordinal))
        {
            Actor a; try { a = loader.Load(name); } catch (ResourceLoadException) { continue; }
            if (a.Refusals.Count > 0 || a.BlackboardTables.Count == 0) continue;
            yield return (name, [a.Components.FirstOrDefault(c => c.Name == "Blackboard")?.FilePath is { Length: > 0 } p ? p : ".engine__component__BlackboardInfo.bgyml", .. a.BlackboardTables.Select(t => RuntimePath.Format(t))]);
        }
    }
    public static int WriteSets(string[] args)
    {
        var all = Sets(ResourceSystem.OpenRomfs(args[1])).ToArray(); var sets = all.DistinctBy(s => string.Join('\t', s.Set)).Select(s => string.Join('\t', [s.Actor, .. s.Set])).ToArray(); File.WriteAllLines(args[2], sets); Console.WriteLine($"{all.Length} actors with {sets.Length} different sets of tables"); return 0;
    }
}
