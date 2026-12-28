using System.Numerics;
using MSysEngineSharp.AI;
using MSysROMSharp.Banc;
using MSysROMSharp.Byml;
using MSysROMSharp.Hashing;
using MSysROMSharp.Param;

namespace MSysComponentSharp.Blackboards;

/// <summary>The values of an actor by name (bb::Blackboard). AI, events, maps and other components read and write them.</summary>
public sealed class Blackboard
{
    /// <summary>What a text reads whose start value does not fit (0x710088a300).</summary>
    public const string CopyFailed = "STRING COPY FAILED";
    private const int Kinds = 20, MaxPerKind = 0x100;
    private static readonly string[] Lists = ["", "String", "S32", "F32", "Bool", "Vec3f", "Ptr", "S8", "S16", "S64", "U8", "U16", "U32", "U64", "F64", "Vec3i", "Clr4f", "Mtx33f", "Mtx34f", "Quatf", "CustomType"];
    private static readonly string[] TextTypes = ["Reference", "String16", "String32", "String64", "String128", "String256"];

    /// <summary>An actor without a blackboard has this one (sDefaultBlackboard), in which nothing is ever found.</summary>
    public static Blackboard None { get; } = new([], false);

    private readonly BlackboardEntry[][] _entries = new BlackboardEntry[Kinds + 1][];
    private readonly Dictionary<uint, int>[] _byHash = new Dictionary<uint, int>[Kinds + 1];
    private readonly Dictionary<(BlackboardType Type, int Index), object?>? _shared;

    /// <summary>
    /// BlackboardParamInfo (0x7100888944) and initialize (0x710088a300): the entries of all tables one after the other. A name that comes twice has two entries, and the first is the one that is found.
    /// </summary>
    /// <param name="tables">engine::component::BlackboardParamTable.</param>
    /// <param name="shared">IsSharedBlackboard: others can write into it, see <see cref="WriteShared"/>.</param>
    /// <param name="custom">Makes a value of a class by the name of the class. Null: there is no such class here, so a <see cref="StandInCustomValue"/> takes its place.</param>
    public Blackboard(IEnumerable<GeneralFormatDocument> tables, bool shared, Func<string, IBlackboardCustomValue?>? custom = null)
    {
        var docs = tables.Select(t => t.MergedWithDefaults).ToArray(); if (shared) _shared = [];
        for (int k = 1; k <= Kinds; k++)
        {
            var type = (BlackboardType)k; var found = docs.SelectMany(d => d[$"BlackboardParam{Lists[k]}Array"]!.AsArray).ToArray();
            // there are 256 places for "which entry of which table", and what comes after them goes into the first. Entries from there on read the first place too
            if (found.Length > MaxPerKind) { var last = found[^1]; found[0] = last; Array.Fill(found, last, MaxPerKind, found.Length - MaxPerKind); }
            _entries[k] = [.. found.Select(p => Make(type, p, custom))];
            var byHash = _byHash[k] = [];
            for (int i = 0; i < found.Length; i++) if (Murmur3.Hash(_entries[k][i].Name) is var h and not 0) byHash.TryAdd(h, i);
        }
    }

    private static BlackboardEntry Make(BlackboardType type, ByamlNode p, Func<string, IBlackboardCustomValue?>? custom)
    {
        var flags = (Is("IsInstanceParam") ? BlackboardEntryFlags.Instance : 0) | (Is("IsRecord") ? BlackboardEntryFlags.Record : 0) | (Is("IsSafeParamForExternalTools") ? BlackboardEntryFlags.SafeForTools : 0);
        string name = Text("BBKey"); object? initial = type switch
        {
            BlackboardType.String => Text("InitValConverted"),
            BlackboardType.S32 => Int(), BlackboardType.S8 => (sbyte)Int(), BlackboardType.S16 => (short)Int(), BlackboardType.S64 => (long)Int(),
            BlackboardType.U32 => UInt(), BlackboardType.U8 => (byte)UInt(), BlackboardType.U16 => (ushort)UInt(), BlackboardType.U64 => (ulong)UInt(),
            BlackboardType.F32 => Float(p["InitVal"]), BlackboardType.F64 => (double)Float(p["InitVal"]), BlackboardType.Bool => Is("InitVal"),
            BlackboardType.Vec3f => new Vector3(Float(p["InitVal"]!["X"]), Float(p["InitVal"]!["Y"]), Float(p["InitVal"]!["Z"])),
            BlackboardType.Vec3i => new Vector3i((int)p["InitVal"]!["X"]!.Value!, (int)p["InitVal"]!["Y"]!.Value!, (int)p["InitVal"]!["Z"]!.Value!),
            // these have no start value in the files, but the exe has one for each kind (0x7102ae3b28 and what follows). A color is yellow
            BlackboardType.Color => new Vector4(1, 1, 0, 1), BlackboardType.Mtx33f => Matrix33.Identity, BlackboardType.Mtx34f => Matrix34.Identity, BlackboardType.Quatf => Quaternion.Identity,
            BlackboardType.Custom => custom?.Invoke(Text("ClassName")) ?? new StandInCustomValue(Text("ClassName")),
            _ => null,
        };
        var e = new BlackboardEntry(type, name, flags, initial) { Value = initial }; if (type != BlackboardType.String) return e;

        // "Reference" points to a text of someone else. An instance parameter cannot, so it gets the largest room there is, and only the largest room takes a text that is too long
        int room = Math.Max(Array.IndexOf(TextTypes, Text("StringParamType")), 0); string text = (string)initial!;
        if (room == 0 && (flags & BlackboardEntryFlags.Instance) != 0) { e.TextSize = 0x100; e.IsUnset = true; e.Value = BlackboardEntry.Cut(text, e.TextSize); }
        else if (room != 0)
        {
            e.TextSize = 8 << room;
            if (System.Text.Encoding.UTF8.GetByteCount(text) >= e.TextSize) { e.HasNoRoom = true; e.Value = CopyFailed; }
        }
        return e;

        bool Is(string n) => (bool)p[n]!.Value!;
        string Text(string n) => (string)p[n]!.Value!;
        int Int() => (int)p["InitVal"]!.Value!;
        uint UInt() => p["InitVal"]!.Value is int i ? (uint)i : (uint)p["InitVal"]!.Value!;
        static float Float(ByamlNode? n) => (float)n!.Value!;
    }

    /// <summary>The entries of a kind, in the order of the tables.</summary>
    public IReadOnlyList<BlackboardEntry> this[BlackboardType type] => _entries[(int)type];
    public bool IsShared => _shared != null;

    // ---- finding ----

    /// <summary>get...IndexByKey (0x7101206f38 for bools): the first of this name. -1: none.</summary>
    public int IndexOf(BlackboardType type, string name) => Array.FindIndex(_entries[(int)type], e => e.Name == name);
    /// <summary>By the MurmurHash3 of the name, as compiled code asks. -1: none.</summary>
    public int IndexOf(BlackboardType type, uint hash) => _byHash[(int)type].GetValueOrDefault(hash, -1);
    public BlackboardEntry? Find(BlackboardType type, string name) => IndexOf(type, name) is var i and >= 0 ? _entries[(int)type][i] : null;
    public BlackboardEntry? Find(BlackboardType type, uint hash) => IndexOf(type, hash) is var i and >= 0 ? _entries[(int)type][i] : null;

    /// <summary>The value of a name, or a value to use if there is none (tryGet...).</summary>
    public T Get<T>(BlackboardType type, string name, T without) => Find(type, name) is { } e ? (T)e.Value! : without;
    public bool GetBool(string name) => Get(BlackboardType.Bool, name, false);

    // ---- writing ----

    /// <summary>set...: writes a value of the kind (see <see cref="BlackboardType"/>). An instance parameter keeps what it has.</summary>
    /// <returns>Whether there is an entry of this name, written or not.</returns>
    public bool Set(BlackboardType type, string name, object? value) => Set(type, IndexOf(type, name), value);
    public bool Set(BlackboardType type, uint hash, object? value) => Set(type, IndexOf(type, hash), value);
    private bool Set(BlackboardType type, int index, object? value)
    {
        if (index < 0) return false; var e = _entries[(int)type][index]; if ((e.Flags & BlackboardEntryFlags.Instance) == 0) Write(e, value); return true;
    }
    private static void Write(BlackboardEntry e, object? value)
    {
        if (e.Type == BlackboardType.String) { value ??= ""; if (e.TextSize != 0) value = Fit(e, (string)value); }
        if (e.Type == BlackboardType.Custom) ((IBlackboardCustomValue)e.Value!).CopyFrom((IBlackboardCustomValue)value!); else e.Value = value;
        e.Changes++;
    }
    private static string Fit(BlackboardEntry e, string text) =>
        e.HasNoRoom ? throw new InvalidOperationException($"'{e.Name}' has no room, as its start value does not fit into {e.TextSize} bytes. The exe crashes here.") : BlackboardEntry.Cut(text, e.TextSize);

    /// <summary>applyOverwriteParam (0x710089144c).</summary>
    /// <param name="values">Those that have no entry are left out.</param>
    /// <param name="direct">Also into instance parameters. Without it they keep what they have, as in <see cref="Set(BlackboardType, string, object?)"/>.</param>
    public void Apply(OverwriteParams values, bool direct) => Apply(values, direct, references: true);
    // references: false leaves the texts alone that refer to those of someone else. So does the component when it makes the blackboard
    internal void Apply(OverwriteParams values, bool direct, bool references)
    {
        for (int i = 0; i < values.Count; i++)
        {
            var (type, name, value) = values[i]; if (Find(type, name) is not { } e) continue;
            if (!references && type == BlackboardType.String && e.TextSize == 0) continue;
            if (direct || (e.Flags & BlackboardEntryFlags.Instance) == 0) Write(e, value);
        }
    }

    /// <summary>parseDynamicParams (0x71008903c8): the values that an actor has in a map ("Dynamic").</summary>
    public void ApplyDynamic(ByamlIter values, bool direct) { if (values.IsContainerNode) Apply(OverwriteParams.Read(this, values), direct); }

    /// <summary>resetDefaults (0x71011ebf2c): back to the values of the tables, but for instance parameters. This does not count as a change.</summary>
    public void ResetDefaults()
    {
        for (int k = 1; k < Kinds; k++)
            foreach (var e in _entries[k]) if ((e.Flags & BlackboardEntryFlags.Instance) == 0) e.Value = e.TextSize != 0 ? Fit(e, (string)e.Initial!) : e.Initial;
        foreach (var e in _entries[Kinds]) ((IBlackboardCustomValue)e.Value!).Reset();
    }

    // ---- from others ----

    /// <summary>
    /// write...ToSharedBlackboard (0x71015799d4 for bools): actors calculate at the same time, so what one writes for another waits until <see cref="Synchronize"/>. Of several
    /// values for one entry the last one stays. Nothing happens if the blackboard is not shared or has no such entry.
    /// </summary>
    public void WriteShared(BlackboardType type, string name, object? value)
    {
        if (_shared == null || IndexOf(type, name) is var i && i < 0) return;
        lock (_shared) _shared[(type, i)] = value;
    }

    /// <summary>syncSharedBlackboard (0x7100c11eb4): writes what waits, by the rules of the setters.</summary>
    public void Synchronize()
    {
        if (_shared == null) return;
        lock (_shared) { foreach (var ((type, index), value) in _shared) Set(type, index, value); _shared.Clear(); }
    }
}
