using System.Numerics;
using MSysROMSharp.Byml;

namespace MSysComponentSharp.Blackboards;

/// <summary>Values by name that are to be written into a blackboard (bb::OverwriteParam): from a map, from whoever asks for an actor, or from whoever wakes it.</summary>
/// <remarks>It has a fixed number of places. What comes after the last one goes into the first, and still counts: the first is then written once more for each of them.</remarks>
public sealed class OverwriteParams(int capacity)
{
    /// <summary>The places that parseDynamicParams has.</summary>
    public const int DynamicCapacity = 32;
    /// <summary>The bytes of a name, with the 0 at the end.</summary>
    private const int NameSize = 0x80;

    private readonly (BlackboardType Type, string Name, object? Value)[] _places = new (BlackboardType, string, object?)[capacity];
    public int Count { get; private set; }
    public int Capacity => capacity;

    public void Add(BlackboardType type, string name, object? value)
    {
        if (capacity > 0) _places[Count < capacity ? Count : 0] = (type, BlackboardEntry.Cut(name, NameSize), value);
        Count++;
    }
    public void Clear() => Count = 0;
    internal (BlackboardType Type, string Name, object? Value) this[int i] => _places[i < capacity ? i : 0];

    /// <summary>
    /// parseDynamicParams (0x71008903c8), its first half: the values of an actor in a map ("Dynamic"). The kind of a value comes from the blackboard: the first kind that has an entry of
    /// this name, in the order of <see cref="BlackboardType"/>. What the blackboard does not have is left out, and so are the kinds after <see cref="BlackboardType.Color"/>.
    /// </summary>
    internal static OverwriteParams Read(Blackboard blackboard, ByamlIter values)
    {
        var all = new OverwriteParams(DynamicCapacity);
        for (int i = 0, n = values.Size; i < n; i++)
        {
            if (!values.TryGetKeyAndDataByIndexConsistent(i, out var d, out string key) || key.Length == 0) continue;
            for (var t = BlackboardType.String; t <= BlackboardType.Color; t++)
                if (blackboard.IndexOf(t, key) >= 0) 
                {
                    if (t != BlackboardType.Pointer) all.Add(t, key, Convert(values, i, d, t));
                    // after S64 the exe goes on into U8 (0x71008903c8 lacks a break there), so an entry of that kind with the same name is written as well, and a place is used up in any case
                    if (t == BlackboardType.S64) all.Add(BlackboardType.U8, key, Convert(values, i, d, BlackboardType.U8));
                    break;
                }
        }
        return all;
    }

    /// <summary>
    /// A value of the wrong kind counts as 0 or as an empty text. Whole numbers are cut to their size. What a Vec3f or Vec3i lacks is 0 here; the exe does not set it, and takes whatever is on
    /// its stack.
    /// </summary>
    private static object Convert(ByamlIter values, int index, ByamlData d, BlackboardType type)
    {
        int s32 = d.NodeType == ByamlNodeType.Int ? (int)d.Value : 0; uint u32 = d.NodeType == ByamlNodeType.UInt ? d.Value : (uint)Math.Max(s32, 0);
        switch (type)
        {
            case BlackboardType.String: return values.TryGetString(d, out var s) ? s : "";
            case BlackboardType.S32: return s32;
            case BlackboardType.F32: ByamlIter.TryGetFloat(d, out float f); return f;
            case BlackboardType.Bool: ByamlIter.TryGetBool(d, out bool b); return b;
            case BlackboardType.S8: return (sbyte)s32;
            case BlackboardType.S16: return (short)s32;
            case BlackboardType.S64: values.TryGetS64(d, out long l); return l;
            case BlackboardType.U8: return (byte)u32;
            case BlackboardType.U16: return (ushort)u32;
            case BlackboardType.U32: return u32;
            case BlackboardType.U64: values.TryGetU64(d, out ulong u); return u;
            case BlackboardType.F64: values.TryGetDouble(d, out double g); return g;
            case BlackboardType.Vec3f: { var v = Floats(values, index, 3, 0); return new Vector3(v[0], v[1], v[2]); }
            case BlackboardType.Color: { var v = Floats(values, index, 4, 1); return new Vector4(v[0], v[1], v[2], v[3]); }
            default:
                {
                    var v = new int[3]; var it = values.GetIterByIndex(index);
                    for (int k = 0; k < 3; k++) if (it.TryGetDataByIndex(k, out var e) && e.NodeType == ByamlNodeType.Int) v[k] = (int)e.Value; else break;
                    return new Vector3i(v[0], v[1], v[2]);
                }
        }
    }

    /// <summary>The numbers of a list, up to the first that is none.</summary>
    private static float[] Floats(ByamlIter values, int index, int count, float last)
    {
        var v = new float[count]; if (count == 4) v[3] = last; var it = values.GetIterByIndex(index);
        for (int k = 0; k < count; k++) if (it.TryGetFloatByIndex(k, out float f)) v[k] = f; else break;
        return v;
    }
}
