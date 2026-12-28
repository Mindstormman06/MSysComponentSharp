using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using MSysEngineSharp.AI;
using MSysROMSharp.AI;
using MSysROMSharp.Banc;

namespace MSysComponentSharp.Blackboards;

/// <summary>The kinds of values, with the numbers of the exe. In brackets: what a value is here.</summary>
public enum BlackboardType
{
    /// <summary>(string)</summary>
    String = 1,
    /// <summary>(int)</summary>
    S32,
    /// <summary>(float)</summary>
    F32,
    /// <summary>(bool)</summary>
    Bool,
    /// <summary>(Vector3)</summary>
    Vec3f,
    /// <summary>(object, or null)</summary>
    Pointer,
    /// <summary>(sbyte)</summary>
    S8,
    /// <summary>(short)</summary>
    S16,
    /// <summary>(long)</summary>
    S64,
    /// <summary>(byte)</summary>
    U8,
    /// <summary>(ushort)</summary>
    U16,
    /// <summary>(uint)</summary>
    U32,
    /// <summary>(ulong)</summary>
    U64,
    /// <summary>(double)</summary>
    F64,
    /// <summary>(<see cref="Vector3i"/>)</summary>
    Vec3i,
    /// <summary>(Vector4: red, green, blue, alpha)</summary>
    Color,
    /// <summary>(<see cref="Matrix33"/>)</summary>
    Mtx33f,
    /// <summary>(<see cref="Matrix34"/>)</summary>
    Mtx34f,
    /// <summary>(Quaternion)</summary>
    Quatf,
    /// <summary>(<see cref="IBlackboardCustomValue"/>)</summary>
    Custom,
}

/// <summary>What the table says about an entry.</summary>
[Flags]
public enum BlackboardEntryFlags : byte
{
    None = 0,
    /// <summary>IsInstanceParam: only the map and whoever asks for the actor give it a value. The setters leave it alone, and so does a reset.</summary>
    Instance = 1,
    /// <summary>IsRecord: for the recorder of the developers.</summary>
    Record = 2,
    /// <summary>IsSafeParamForExternalTools.</summary>
    SafeForTools = 4,
}

public readonly record struct Vector3i(int X, int Y, int Z);

/// <summary>sead::Matrix33f: three rows of three numbers.</summary>
[InlineArray(9)]
public struct Matrix33
{
    private float _0;
    public static Matrix33 Identity { get { Matrix33 m = default; m[0] = m[4] = m[8] = 1; return m; } }
}

/// <summary>bb::CustomTypeBase: a value with a class of its own.</summary>
public interface IBlackboardCustomValue
{
    /// <summary>Its method 0x10: takes over what another value has. The one in the blackboard always stays the same object.</summary>
    void CopyFrom(IBlackboardCustomValue other);
    /// <summary>Its method 0x18: back to how it started.</summary>
    void Reset();
}

/// <summary>Holds the place of a value whose class is not built.</summary>
public sealed class StandInCustomValue(string className) : IBlackboardCustomValue
{
    public string ClassName { get; } = className;
    public void CopyFrom(IBlackboardCustomValue other) { }
    public void Reset() { }
}

/// <summary>A value of a blackboard.</summary>
public sealed class BlackboardEntry
{
    private object? _value;

    internal BlackboardEntry(BlackboardType type, string name, BlackboardEntryFlags flags, object? initial)
    {
        Type = type; Name = name; Flags = flags; Initial = initial;
        if (AITypeOf(type) is { } t) Cell = new(t);
    }

    public BlackboardType Type { get; }
    public string Name { get; }
    public BlackboardEntryFlags Flags { get; }
    /// <summary>What the table gives it at the start.</summary>
    public object? Initial { get; }
    /// <summary>Goes up with each write, also if the value stays the same, and starts again after 255.</summary>
    public byte Changes { get; internal set; }
    /// <summary>For texts: the bytes there are for it, with the 0 at the end. 0: it takes any text (StringParamType "Reference").</summary>
    public int TextSize { get; internal set; }
    /// <summary>A text whose start value did not fit. The exe took its room away, so it would crash if anything were written there.</summary>
    public bool HasNoRoom { get; internal set; }
    /// <summary>
    /// A text of the type "Reference" that is an instance parameter, which no table of the game has. initialize gives it room, and all texts are
    /// copied there, but the value never points to it. So in the exe it reads whatever is in the memory. Here it reads the text that is in the room.
    /// </summary>
    public bool IsUnset { get; internal set; }
    /// <summary>For the kinds that the AI has too: the memory of the value. An AI entry that is linked to it looks right here.</summary>
    public AICell? Cell { get; }
    public object? Value { get => Cell != null ? Cell.Value : _value; internal set { if (Cell != null) Cell.Value = value; else _value = value; } }

    public static AIType? AITypeOf(BlackboardType type) => type switch
    {
        BlackboardType.String => AIType.String, BlackboardType.S32 => AIType.Int, BlackboardType.F32 => AIType.Float, BlackboardType.Bool => AIType.Bool,
        BlackboardType.Vec3f => AIType.Vector3, BlackboardType.Pointer => AIType.Pointer, _ => null,
    };

    /// <summary>What fits into a text. The exe cuts bytes, so a cut can go through a character.</summary>
    internal static string Cut(string s, int size) => s.Length * 3 < size || Encoding.UTF8.GetByteCount(s) < size ? s : Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(s).AsSpan(0, size - 1));

    public override string ToString() => $"{Name} = {Value}";
}
