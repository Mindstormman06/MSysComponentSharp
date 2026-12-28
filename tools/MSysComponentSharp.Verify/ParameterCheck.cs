using System.IO.Compression;
using System.Text;
using System.Text.Json;
using MSysROMSharp;
using MSysROMSharp.Actor;
using MSysROMSharp.AI;
using MSysROMSharp.Archive;
using MSysROMSharp.FileSystem;
using MSysROMSharp.Param;
using MSysEngineSharp.AI;
using MSysComponentSharp.Blackboards;
using MSysComponentSharp.GameParameters;

/// <summary>Compares what an AI gets for a game parameter with recordings of the exe (tools/GameParameters/parameterreference.py).</summary>
static class ParameterCheck
{
    public static int Run(string[] args)
    {
        string file = args.Length > 2 ? args[2] : Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Parameters-1.2.1.txt.gz"); var sys = ResourceSystem.OpenRomfs(args[1]); var loader = new ActorLoader(sys);
        int cases = 0, answers = 0, wrong = 0, found = 0, cells = 0, crashes = 0; var kinds = new SortedDictionary<string, int>(); using var r = new StreamReader(new GZipStream(File.OpenRead(file), CompressionMode.Decompress));
        while (r.ReadLine() is { } line)
        {
            var c = JsonDocument.Parse(line).RootElement; cases++; string kind = c.GetProperty("kind").GetString()!; kinds[kind] = kinds.GetValueOrDefault(kind) + 1; var expected = c.GetProperty("out"); string who; int n = 0;
            var files = c.TryGetProperty("files", out var x) ? x.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetBytesFromBase64()) : [];
            if (kind == "prop")
            {
                who = c.GetProperty("doc").GetString()!; var layer = new BlackboardCheck.Layer(sys.Device); foreach (var (p, b) in files) layer.Files[p] = b;
                var o = new ResourceSystem(layer).LoadGeneralFormat(who, null, new GeneralFormatCache()).Param; foreach (var q in c.GetProperty("names").EnumerateArray()) Compare(q.GetString()!, () => o.GetProperty(q.GetString()!), null);
                continue;
            }
            who = c.GetProperty("actor").GetString()!; Actor a;
            if (kind == "actor") a = loader.Load(who);
            else a = loader.Load(who, With(loader.Load(who).Pack, files));
            var f = new GameParameterFinder(a); f.LoadFor(GameParameterFinder.AIFiles(a)); answers++; string own = string.Join(' ', f.Loaded.Keys.Order().Select(h => $"{h:x}")), want = expected[n++].GetString()!; if (own != want) Wrong("loaded", own, want);
            answers++; own = string.Join(' ', (a.Slots[21]?.GameParameters ?? []).Select(g => $"{g.Hash:x}={g.Document?.ResourcePath}")); want = expected[n++].GetString()!; if (own != want) Wrong("table", own, want);
            var accessor = new BlackboardAccessor(null, f);
            foreach (var q in c.GetProperty("queries").EnumerateArray())
            {
                string name = q[0].GetString()!, from = q[1].GetString()!; var type = (AIType)q[2].GetInt32();
                Compare($"{name} of {from}", () => f.Find(name, from), (int)type >= 0 ? AsAI : null, type); AICell? AsAI() => accessor.Find(new() { Name = name, Type = type, Default = null, Description = null!, FileName = from, IsShared = false });
            }

            void Compare(string what, Func<ParamProperty?> ask, Func<AICell?>? askAI, AIType type = default)
            {
                var e = expected[n++]; answers++; if (e.ValueKind == JsonValueKind.String) { crashes++; try { if (ask() != null || kind != "prop") Wrong(what, "no crash", "crash"); } catch (InvalidOperationException) when (kind != "prop") { } return; } string have, exe = e.ValueKind == JsonValueKind.Null ? "nothing" : e[0].GetString()!; string? text = e.ValueKind == JsonValueKind.Null ? null : e[1].GetString();
                try
                {
                    var p = ask(); have = p is { } v ? Memory(v) : "nothing"; if (p != null) { found++; if (p.Value.Type.Kind == ParamValueKind.String) exe = "text " + text; else if (exe != "nothing") exe = exe[..Math.Min(exe.Length, have.Length)]; }
                    if (have != exe) { Wrong(what, have, exe); return; }
                    if (askAI == null) return;
                    AICell? cell; try { cell = askAI(); } catch (NotSupportedException) when (kind == "made") { return; }
                    cells++; have = cell == null ? "nothing" : type switch { AIType.String => "text " + Hex(cell.String), AIType.Bool => cell.Bool ? "01" : "00", AIType.Vector3 => Word(cell.GetFloat(0)) + Word(cell.GetFloat(1)) + Word(cell.GetFloat(2)), _ => Word(cell.Int) }; if (have != exe) Wrong(what + " as " + type, have, exe);
                }
                catch (Exception ex) { Wrong(what, $"{ex.GetType().Name} {ex.Message}", exe); }
            }
            void Wrong(string what, string have, string exe) { if (wrong++ < 15) Console.WriteLine($"{kind} {who}: {what}\n   here {Short(have)}\n   exe  {Short(exe)}"); }
        }
        Console.WriteLine($"{cases} cases ({string.Join(", ", kinds.Select(k => $"{k.Value} {k.Key}"))}), {answers} answers, {found} of them values, {cells} read as an AI does, {crashes} crash the exe, {wrong} different"); return wrong == 0 && cases > 0 ? 0 : 1;
    }
    private static string Short(string s) => s.Length > 1200 ? s[..1200] + "..." : s;
    private static string Hex(string s) => Convert.ToHexStringLower(Encoding.UTF8.GetBytes(s));
    private static string Word(object v) => Convert.ToHexStringLower(v is float f ? BitConverter.GetBytes(f) : v is uint u ? BitConverter.GetBytes(u) : BitConverter.GetBytes((int)v));

    /// <summary>What the memory of a value begins with.</summary>
    private static string Memory(ParamProperty p)
    {
        var v = p.Value; string Parts(params string[] keys) => string.Concat(keys.Select(k => Word(v[k]!.Value!)));
        return p.Type.Kind switch
        {
            ParamValueKind.String => "text " + Hex((string)v.Value!), ParamValueKind.Bool => (bool)v.Value! ? "01" : "00", ParamValueKind.Enum => Word(p.EnumValue), ParamValueKind.U64 => Convert.ToHexStringLower(BitConverter.GetBytes(Convert.ToUInt64(v.Value))),
            ParamValueKind.Vector2f or ParamValueKind.Vector2i => Parts("X", "Y"), ParamValueKind.Vector3f or ParamValueKind.Vector3i => Parts("X", "Y", "Z"), ParamValueKind.Color => Parts("R", "G", "B", "A"), ParamValueKind.Curve => "", _ => Word(v.Value!),
        };
    }

    /// <summary>The pack with these files in it, in place of those of the same name.</summary>
    private static SarcArchive With(SarcArchive pack, Dictionary<string, byte[]> files)
    {
        var all = pack.Entries.Where(e => e.Name != null).ToDictionary(e => e.Name!, e => pack.TryGetFile(e.Index, out var b) ? b.ToArray() : [], StringComparer.Ordinal); foreach (var (n, b) in files) all[n] = b;
        static uint Hash(string s) { uint h = 0; foreach (byte b in Encoding.UTF8.GetBytes(s)) h = h * 0x65 + (uint)(sbyte)b; return h; }
        var list = all.OrderBy(f => Hash(f.Key)).ToList(); var names = new MemoryStream(); var data = new MemoryStream(); var nodes = new MemoryStream(); var w = new BinaryWriter(nodes);
        foreach (var (n, b) in list)
        {
            while (data.Length % 16 != 0) data.WriteByte(0); w.Write(Hash(n)); w.Write(0x01000000u | (uint)(names.Length / 4)); w.Write((uint)data.Length); w.Write((uint)(data.Length + b.Length)); data.Write(b); names.Write(Encoding.UTF8.GetBytes(n)); do names.WriteByte(0); while (names.Length % 4 != 0);
        }
        int start = (int)(0x14 + 0xC + nodes.Length + 8 + names.Length + 15) & ~15; var o = new MemoryStream(); w = new BinaryWriter(o);
        w.Write("SARC"u8); w.Write((ushort)0x14); w.Write((ushort)0xFEFF); w.Write(start + (int)data.Length); w.Write(start); w.Write(0x100); w.Write("SFAT"u8); w.Write((ushort)0xC); w.Write((ushort)list.Count); w.Write(0x65); w.Write(nodes.ToArray()); w.Write("SFNT"u8); w.Write(8); w.Write(names.ToArray());
        while (o.Length < start) o.WriteByte(0); o.Write(data.ToArray()); return new SarcArchive(o.ToArray());
    }

    /// <summary>For each different set of parameters in the actors of the game: where they are, what the actor loads, and what its AIs ask for.</summary>
    public static int WriteSets(string[] args)
    {
        var sys = ResourceSystem.OpenRomfs(args[1]); var loader = new ActorLoader(sys); var gate = new object(); var sets = new SortedDictionary<string, string>(StringComparer.Ordinal);
        int actors = 0, asked = 0, inTable = 0, inComponents = 0, loaded = 0, several = 0, defaults = 0, most = 0, mostBytes = 0, crash = 0; var odd = new SortedSet<string>(StringComparer.Ordinal);
        Parallel.ForEach(loader.TableNames, new ParallelOptions { MaxDegreeOfParallelism = 3 }, name =>
        {
            Actor a; try { a = loader.Load(name); } catch (ResourceLoadException) { return; }
            if (a.Refusals.Count > 0) return;
            var own = GameParameterFinder.AIFiles(a).ToList(); var all = own.Concat(a.Components.SelectMany(c => c.Files).Select(f => f.AI).OfType<AIFile>()).Distinct().ToList();
            var queries = all.SelectMany(f => f.Blackboard).Where(GameParameterFinder.IsGameParameter).Select(e => (e.Name, e.FileName, Type: (int)e.Type)).Distinct().OrderBy(q => q.FileName, StringComparer.Ordinal).ThenBy(q => q.Name, StringComparer.Ordinal).ToList();
            var docs = GameParameterFinder.Documents(a).Select(d => d.ResourcePath).ToList(); int bytes = GameParameterFinder.Documents(a).Sum(d => d.ResourcePath.Length - d.Type.Name.Length - 6); 
            string? Doc(int slot) => a.Slots[slot]?.Document?.ResourcePath; string? table = Doc(21), movement = a.Slots[43]?.Files.FirstOrDefault(f => f.Member.EndsWith("> MovementControlSeqParam", StringComparison.Ordinal))?.Document?.ResourcePath;
            string[]? AI(int slot) => a.Slots[slot]?.Files.Where(f => f.AI != null).Select(f => f.FilePath).ToArray(); var rest = new HashSet<string>(StringComparer.Ordinal);
            foreach (var c in a.Components) foreach (var d in c.Files.Select(f => f.Document).Append(c.Document).OfType<GeneralFormatDocument>()) Family(d);
            void Family(GeneralFormatDocument d) { rest.Add(d.ResourcePath); foreach (var p in d.NestedParents.Values.Append(d.ParentDocument).OfType<GeneralFormatDocument>()) Family(p); }
            var f = new GameParameterFinder(a); f.LoadFor(own);
            lock (gate)
            {
                actors++; most = Math.Max(most, docs.Count); mostBytes = Math.Max(mostBytes, bytes);
                foreach (string file in queries.Select(q => q.FileName!).Distinct())
                {
                    asked++; uint h = MSysROMSharp.Hashing.Murmur3.Hash(GameParameterFinder.ClassOf(file)!); bool c; try { c = f.OfComponents(h) != null; } catch (InvalidOperationException) { crash++; odd.Add($"crash: {name}"); continue; }
                    if (c) inComponents++; else if (a.Slots[21]?.GameParameters.Any(g => g.Hash == h) == true) inTable++;
                    else if (f.Loaded.TryGetValue(h, out var d))
                    {
                        loaded++; foreach (var x in a.Components) foreach (var y in x.Files) if (y.Document?.Type == d.Type) odd.Add($"loaded: {d.Type.Name} by {x.Name} in step {y.Step}"); foreach (var x in a.Components) if (x.Document?.Type == d.Type) odd.Add($"loaded: {d.Type.Name} is {x.Name}"); var from = a.Components.Where(x => x.Document?.Type == d.Type || x.Files.Any(y => y.Document?.Type == d.Type)).Select(x => x.Name).ToList(); if (from.Count != 1 || a.Components.SelectMany(x => x.Files).Count(y => y.Document?.Type == d.Type) > 1) { several++; odd.Add($"several: {d.Type.Name} {string.Join(',', from)}"); }
                    }
                    else defaults++;
                }
                if (queries.Count == 0) return;
                string set = JsonSerializer.Serialize(new { table, movement, senses = Doc(112), miasma = Doc(103), ai = new[] { AI(9), AI(18), AI(43) }, docs, only = docs.Select((d, i) => (d, i)).Where(x => !rest.Contains(x.d)).Select(x => x.i), queries = queries.Select(q => new object[] { q.Name, q.FileName!, q.Type }) });
                if (!sets.TryGetValue(set, out string? first) || string.CompareOrdinal(name, first) < 0) sets[set] = name;
            }
        });
        File.WriteAllLines(args[2], sets.Select(s => $"{{\"actor\":{JsonSerializer.Serialize(s.Value)},{s.Key[1..]}").Order(StringComparer.Ordinal));
        Console.WriteLine($"{actors} actors, {sets.Count} sets; {asked} classes asked for: {inComponents} in components, {inTable} in the table, {loaded} loaded otherwise ({several} of them more than one), {defaults} defaults, {crash} crash; at most {most} documents and {mostBytes} bytes of paths");
        Console.WriteLine(string.Join("\n", odd.Take(40))); return 0;
    }
}
