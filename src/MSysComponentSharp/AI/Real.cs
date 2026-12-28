using System.Numerics;
using MSysEngineSharp.AI;
using MSysROMSharp.Banc;

namespace MSysComponentSharp.AI;

/// <summary>A float as the console counts with it: numbers that are smaller than the smallest normal one are zero, going in and coming out.</summary>
internal readonly struct Real(float value) : IEquatable<Real>
{
    private const double Smallest = 1.17549435082228750797e-38;
    private readonly float _v = value;
    public static implicit operator Real(float x) => new(x);
    public static implicit operator float(Real x) => x._v;
    private static float In(float x) => float.IsSubnormal(x) ? float.CopySign(0, x) : x;
    // a double has room for all of a product, so that one that would be rounded up to the smallest normal number is seen as too small, too
    private static Real Out(double x) => Math.Abs(x) < Smallest ? float.CopySign(0, (float)x) : (float)x;

    public static Real operator *(Real a, Real b) => Out((double)In(a._v) * In(b._v));
    public static Real operator /(Real a, Real b) => Out((double)In(a._v) / In(b._v));
    public static Real operator +(Real a, Real b) => In(In(a._v) + In(b._v));
    public static Real operator -(Real a, Real b) => In(In(a._v) - In(b._v));
    public static Real operator -(Real a) => -a._v;
    public static bool operator <(Real a, Real b) => In(a._v) < In(b._v);
    public static bool operator >(Real a, Real b) => In(a._v) > In(b._v);
    public static bool operator <=(Real a, Real b) => In(a._v) <= In(b._v);
    public static bool operator >=(Real a, Real b) => In(a._v) >= In(b._v);
    public static bool operator ==(Real a, Real b) => In(a._v) == In(b._v);
    public static bool operator !=(Real a, Real b) => In(a._v) != In(b._v);

    public static Real Sqrt(Real a) => MathF.Sqrt(In(a._v));
    public static Real Sin(Real a) => SdkMath.Sin(a._v);
    public static Real Cos(Real a) => SdkMath.Cos(a._v);
    public static Real Pow(Real a, Real b) => SdkMath.Pow(a._v, b._v);
    public static Real Acos(Real a) => SdkMath.Acos(a._v);
    public static Real Atan2(Real y, Real x) => SdkMath.Atan2(y._v, x._v);
    /// <summary>fmin and fmax: what is not a number stays that.</summary>
    public static Real Min(Real a, Real b) => MathF.Min(In(a._v), In(b._v));
    public static Real Max(Real a, Real b) => MathF.Max(In(a._v), In(b._v));
    /// <summary>The way in which the exe mostly keeps a number between two others. What is not a number stays that.</summary>
    public static Real Between(Real min, Real v, Real max) => v < min ? min : Min(v, max);
    public static Real Abs(Real a) => a >= 0f ? a : -a;
    public static Real Floor(Real a) { int i = Truncate(a); return (float)(i - (a < 0f && a != (float)i ? 1 : 0)); }
    /// <summary>To a whole number, as fcvtzs does it.</summary>
    public static int Truncate(Real a) => float.IsNaN(a) ? 0 : (float)a >= 2147483648f ? int.MaxValue : (float)a < -2147483648f ? int.MinValue : (int)(float)a;

    /// <summary>a * b + c, rounded once.</summary>
    public static Real MultiplyAdd(Real a, Real b, Real c)
    {
        float x = In(a._v), y = In(b._v), z = In(c._v), r = MathF.FusedMultiplyAdd(x, y, z);
        if (Math.Abs(r) != (float)Smallest) return In(r);
        double p = (double)x * y, s = p + z, back = s - p, rest = (p - (s - back)) + (z - back);
        return Math.Abs(s) < Smallest || Math.Abs(s) == Smallest && rest != 0 && rest < 0 != s < 0 ? float.CopySign(0, r) : r;
    }

    public bool Equals(Real o) => _v.Equals(o._v);
    public override bool Equals(object? o) => o is Real r && Equals(r);
    public override int GetHashCode() => _v.GetHashCode();
    public override string ToString() => _v.ToString();

    public static readonly Real Pi = 3.1415927410125732f, TwoPi = 6.2831854820251465f, HalfPi = 1.5707963705062866f, ToRadians = 0.01745329238474369f, ToDegrees = BitConverter.UInt32BitsToSingle(0x42652ee0),
        PerTurn = BitConverter.UInt32BitsToSingle(0x3e22f983);
    /// <summary>The smallest step from 1 to the next float.</summary>
    public static readonly Real Epsilon = 1.1920929e-07f;

    /// <summary>An angle, turned to be from 0 to two pi.</summary>
    public static Real Round(Real a) { a -= Floor(a * PerTurn) * TwoPi; return a >= TwoPi || a <= 0f ? 0f : a; }
    /// <summary>An angle, turned to be from -pi to pi (0x7100d08fa8).</summary>
    public static Real Wrap(Real a)
    {
        a = Round(a);
        if (!(a >= Pi)) return a; a += -TwoPi; return a <= -Pi ? -Pi : a;
    }
    /// <summary>How far it is from the angle b to a, the shorter way round (0x7101340bec).</summary>
    public static Real AngleBetween(Real a, Real b)
    {
        Real d = a - b; d += Floor(d * PerTurn) * -TwoPi; if (d >= TwoPi || d <= 0f) d = 0f; return d >= Pi ? d + -TwoPi : d;
    }
}

internal readonly record struct Vec(Real X, Real Y, Real Z)
{
    private static readonly Real Tiny = BitConverter.UInt32BitsToSingle(0x1f13cd3b), Huge = BitConverter.UInt32BitsToSingle(0x5fddb3d6);
    /// <summary>A vector that is no longer than this has no direction.</summary>
    public static readonly Real Shortest = BitConverter.UInt32BitsToSingle(0x29cccccd);
    public static readonly Vec AxisX = new(1f, 0f, 0f), AxisY = new(0f, 1f, 0f), AxisZ = new(0f, 0f, 1f), Zero = default;

    public static implicit operator Vec(Vector3 v) => new(v.X, v.Y, v.Z);
    public static implicit operator Vector3(Vec v) => new(v.X, v.Y, v.Z);
    public static Vec operator +(Vec a, Vec b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vec operator -(Vec a, Vec b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vec operator -(Vec a) => new(-a.X, -a.Y, -a.Z);
    public static Vec operator *(Vec a, Real b) => new(a.X * b, a.Y * b, a.Z * b);
    public static Real Dot(Vec a, Vec b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    public Real SquaredLength => X * X + Y * Y + Z * Z;
    public Real Length => Real.Sqrt(SquaredLength);
    /// <summary>The same with the squares added in the order z, x, y. The compiler chose that in some places, and the last bit depends on it.</summary>
    public (Vec Direction, Real Length) NormalizedZ()
    {
        static Real Of(Vec v) => Real.Sqrt(v.Z * v.Z + (v.X * v.X + v.Y * v.Y));
        Real l = Of(this); if (l <= Shortest) return (Zero, 0f); if (l != float.PositiveInfinity) return (this * (1f / l), l);
        var v = this * Tiny; l = Of(v); return (v * (1f / l), l * Huge);
    }
    public Vec Flat => this with { Y = 0f };
    public bool HasNaN => float.IsNaN(X) || float.IsNaN(Y) || float.IsNaN(Z);

    /// <summary>Vector3::normalize (0x7100ded784).</summary>
    public (Vec Direction, Real Length) Normalized()
    {
        Real l = Length; if (l <= Shortest) return (Zero, 0f); if (l != float.PositiveInfinity) return (this * (1f / l), l);
        var v = this * Tiny; l = v.Length; return (v * (1f / l), l * Huge);
    }
    /// <summary>Vector3::isWithin (0x710101c2a8).</summary>
    public static bool IsWithin(Real by, Vec a, Vec b) => IsWithin(by, a.X, b.X) && IsWithin(by, a.Y, b.Y) && IsWithin(by, a.Z, b.Z);
    internal static bool IsWithin(Real by, Real a, Real b) => a - b is var d && -by <= d && d <= by;

    /// <summary>Vector3f::calcAngle (0x710085a8a8): from 0 to pi.</summary>
    public static Real Angle(Vec a, Vec b)
    {
        Real x = a.Y * b.Z - b.Y * a.Z, y = b.X * a.Z - a.X * b.Z, z = a.X * b.Y - b.X * a.Y; return Real.Atan2(Real.Sqrt(z * z + (x * x + y * y)), Dot(a, b));
    }

    /// <summary>Vector3::chase (0x7100d3bb78): a step of this length to the goal. True: it is there.</summary>
    public static bool Chase(Real step, ref Vec v, Vec goal)
    {
        Vec d = goal - v; Real l = d.Length; if (l <= step) { v = goal; return true; }
        Real n = 1f / l; v = new(d.X * n * step + v.X, d.Y * n * step + v.Y, d.Z * n * step + v.Z); return false;
    }

    // 0x71011bac30 and others
    public static Vec operator *(AIMatrix33 m, Vec v) => new(v.X * m.At(0) + v.Y * m.At(1) + v.Z * m.At(2), v.X * m.At(3) + v.Y * m.At(4) + v.Z * m.At(5), v.X * m.At(6) + v.Y * m.At(7) + v.Z * m.At(8));
    /// <summary>With the place of the matrix (0x7100d31420, 0x71006ec2e0).</summary>
    public static Vec operator *(AIMatrix34 m, Vec v) => new(v.X * m.At(0) + v.Y * m.At(1) + v.Z * m.At(2) + m.At(3), v.X * m.At(4) + v.Y * m.At(5) + v.Z * m.At(6) + m.At(7), v.X * m.At(8) + v.Y * m.At(9) + v.Z * m.At(10) + m.At(11));
    /// <summary>Without it (0x7100f284fc).</summary>
    public static Vec Turn(AIMatrix34 m, Vec v) => new(v.X * m.At(0) + v.Y * m.At(1) + v.Z * m.At(2), v.X * m.At(4) + v.Y * m.At(5) + v.Z * m.At(6), v.X * m.At(8) + v.Y * m.At(9) + v.Z * m.At(10));
}

internal readonly record struct Quat(Real X, Real Y, Real Z, Real W)
{
    private static readonly Real Near = 1.1920929e-06f, Close = BitConverter.UInt32BitsToSingle(0x3d435000);
    public static Quat About(Vec axis, Real angle) { Real h = angle * 0.5f, c = Real.Cos(h), s = Real.Sin(h); return new(s * axis.X, s * axis.Y, s * axis.Z, c); }

    /// <summary>makeVectorRotation (0x71008f1d1c): what turns a into b.</summary>
    /// <param name="ok">False: they point against each other, and it is a half turn about some axis.</param>
    public static Quat Between(Vec a, Vec b, out bool ok)
    {
        Real d = b.Z * a.Z + (a.Y * b.Y + b.X * a.X) + 1f; ok = Near < d;
        if (d <= Near)
        {
            if (a.Y >= -Near && a.Y <= Near) return new(0f, 1f, 0f, 0f);
            Real t = a.X * a.X / (a.Y * a.Y), n = 1f / (t + 1f); return new(-Real.Sqrt(n), Real.Sqrt(t * n), 0f, 0f);
        }
        Real r = Real.Sqrt(d + d), i = 1f / r, w = r * 0.5f; Quat q = new((a.Y * b.Z - a.Z * b.Y) * i, (a.Z * b.X - b.Z * a.X) * i, (b.Y * a.X - a.Y * b.X) * i, w);
        if (!(d <= Close)) return q;
        Real l = Real.Sqrt(q.Z * q.Z + (q.Y * q.Y + (q.W * q.W + q.X * q.X))); if (!(Vec.Shortest < l)) return q;
        if (l == float.PositiveInfinity)
        {
            Real s = 2.7105054e-20f; q = new(q.X * s, q.Y * s, q.Z * s, q.W * s); l = Real.Sqrt(q.W * q.W + q.X * q.X + q.Y * q.Y + q.Z * q.Z);
        }
        Real m = 1f / l; return new(m * q.X, m * q.Y, m * q.Z, m * q.W);
    }

    /// <summary>makeVectorRotationByAngle (0x7100892a6c): from a to b, but no further than the angle.</summary>
    public static Quat Between(Real angle, Vec a, Vec b)
    {
        Real d = b.Z * a.Z + (a.Y * b.Y + b.X * a.X), e = d + 1f;
        if (e <= Near)
        {
            Real c = Real.Cos(angle * 0.5f), s = Real.Sin(angle * 0.5f); if (!(a.Y < -Near) && !(Near < a.Y)) return new(0f, s, 0f, c);
            Real t = a.X * a.X / (a.Y * a.Y), n = 1f / (t + 1f); return new(s * -Real.Sqrt(n), s * Real.Sqrt(t * n), 0f, c);
        }
        Real w, f, k = Real.Cos(angle);
        if (d < k) { w = Real.Sqrt(k + 1f + (k + 1f)); f = 1f / w * (Real.Sin(angle) / Real.Sqrt(1f - d * d)); }
        else { w = Real.Sqrt(e + e); f = 1f / w; }
        return new((a.Y * b.Z - a.Z * b.Y) * f, (a.Z * b.X - b.Z * a.X) * f, (b.Y * a.X - a.Y * b.X) * f, w * 0.5f);
    }

    /// <summary>setMul (0x71006eb008).</summary>
    public static Quat operator *(Quat a, Quat b) => new(b.W * a.X + a.W * b.X + a.Y * b.Z - b.Y * a.Z, b.X * a.Z + b.W * a.Y + (a.W * b.Y - a.X * b.Z), b.W * a.Z + (a.X * b.Y + a.W * b.Z - b.X * a.Y), a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);

    /// <summary>Vector3::rotate (0x7100f2863c).</summary>
    public Vec Rotate(Vec v)
    {
        Real b = v.Y * W + (Z * v.X - v.Z * X), a = Y * v.Z - Z * v.Y + W * v.X, c = v.Z * W + (v.Y * X - Y * v.X), d = v.X * -X - Y * v.Y - v.Z * Z;
        return new(Y * c + (W * a - Z * b) - X * d, a * Z + b * W - c * X - d * Y, b * X - a * Y + c * W - d * Z);
    }
    /// <summary>The other way round (0x7100dc4b5c).</summary>
    public Vec RotateBack(Vec v)
    {
        Real a = Z * v.Y - Y * v.Z + W * v.X, b = v.Y * W + (v.Z * X - Z * v.X), c = v.Z * W + (Y * v.X - v.Y * X), d = v.Z * Z + Y * v.Y + v.X * X;
        return new(X * d + (W * a + Z * b - Y * c), b * W - a * Z + c * X + d * Y, a * Y - b * X + c * W + d * Z);
    }

    /// <summary>The axis it turns about (0x710158ae6c).</summary>
    public Vec Axis => new Vec(X, Y, Z).Normalized().Direction;

    /// <summary>fromMatrix (0x7101370114, 0x71013d428c), with the numbers of the matrix by row and column.</summary>
    public static Quat Of(Func<int, int, Real> m)
    {
        Real two = m(0, 0) + m(1, 1), w = (two + m(2, 2) + 1f) * 0.25f, x = w - (m(1, 1) + m(2, 2)) * 0.5f, y = w - (m(0, 0) + m(2, 2)) * 0.5f, z = w - two * 0.5f, r, i;
        if (x < w) { if (y < w) { if (z < w) { r = Real.Sqrt(w); i = 0.25f / r; return new(i * (m(2, 1) - m(1, 2)), i * (m(0, 2) - m(2, 0)), i * (m(1, 0) - m(0, 1)), r); } goto last; } }
        else if (y < x) { if (z < x) { r = Real.Sqrt(x); i = 0.25f / r; return new(r, i * (m(0, 1) + m(1, 0)), i * (m(0, 2) + m(2, 0)), i * (m(2, 1) - m(1, 2))); } goto last; }
        if (z < y) { r = Real.Sqrt(y); i = 0.25f / r; return new(i * (m(1, 0) + m(0, 1)), r, i * (m(1, 2) + m(2, 1)), i * (m(0, 2) - m(2, 0))); }
        last: r = Real.Sqrt(z); i = 0.25f / r; return new(i * (m(2, 0) + m(0, 2)), i * (m(2, 1) + m(1, 2)), r, i * (m(1, 0) - m(0, 1)));
    }

    /// <summary>slerpTo (0x71006d5e80).</summary>
    public static Quat Slerp(Real t, Quat a, Quat b)
    {
        Real d = a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W, c = !(d <= 1f) ? 1f : d < -1f ? -1f : d, l = Real.Abs(c), angle = !(l >= -1f) ? Real.Pi : l > 1f ? 0f : Real.Acos(l), s = Real.Sin(angle), k;
        if (Real.Abs(s) < Real.Epsilon) k = 1f - t; else { k = 1f / s * Real.Sin(angle - angle * t); t = 1f / s * Real.Sin(angle * t); }
        Real f = c >= 0f ? t : -t; return new(k * a.X + f * b.X, k * a.Y + f * b.Y, k * a.Z + f * b.Z, k * a.W + f * b.W);
    }
}

/// <summary>A rotation: three rows of three numbers. Pointers of AIs lead to it.</summary>
public sealed class AIMatrix33
{
    private readonly float[] _v = new float[9]; private readonly Func<int, float>? _live;
    public AIMatrix33() { }
    /// <summary>One that lies in the memory of something else, like the rotation of an actor.</summary>
    public AIMatrix33(Func<int, float> live) => _live = live;
    /// <summary>The game does not look whether there is such a number. Here it is 0.</summary>
    public float this[int index] { get => (uint)index > 8 ? 0 : _live != null ? _live(index) : _v[index]; set => _v[index] = value; }
    internal Real At(int k) => this[k];
    public static AIMatrix33 Identity { get; } = new() { _v = { [0] = 1, [4] = 1, [8] = 1 } };
    internal static AIMatrix33 Of(params ReadOnlySpan<Real> v) { var m = new AIMatrix33(); for (int k = 0; k < 9; k++) m._v[k] = v[k]; return m; }
    /// <summary>The memory of a node: those who look at it see the new numbers.</summary>
    public void Set(AIMatrix33 m) { for (int k = 0; k < 9; k++) _v[k] = m[k]; }
    internal Vec Column(int k) => new(this[k], this[k + 3], this[k + 6]);

    /// <summary>makeR (0x71006c9f4c): from three angles.</summary>
    internal static AIMatrix33 FromAngles(Vec r)
    {
        Real sx = Real.Sin(r.X), sy = Real.Sin(r.Y), sz = Real.Sin(r.Z), cx = Real.Cos(r.X), cy = Real.Cos(r.Y), cz = Real.Cos(r.Z);
        return Of(cy * cz, sx * sy * cz - sz * cx, sx * sz + sy * (cx * cz), sz * cy, sx * sy * sz + cx * cz, sy * (sz * cx) - sx * cz, -sy, sx * cy, cx * cy);
    }
    /// <summary>makeQ (0x7101370348).</summary>
    internal static AIMatrix33 From(Quat q)
    {
        Real w = q.W + q.W, x = q.X + q.X, yy = q.Y * (q.Y + q.Y), yz = (q.Y + q.Y) * q.Z, zz = q.Z * (q.Z + q.Z), a = 1f - q.X * x;
        return Of(1f - yy - zz, q.Y * x - q.Z * w, q.Z * x + q.Y * w, q.Y * x + q.Z * w, a - zz, yz - q.X * w, q.Z * x - q.Y * w, yz + q.X * w, a - yy);
    }
    /// <summary>setAxisAngle (0x71006bc4d8).</summary>
    internal static AIMatrix33 About(Vec axis, Real angle) => From(Quat.About(axis, angle));
    /// <summary>multiply (0x71008a3af0).</summary>
    public static AIMatrix33 operator *(AIMatrix33 a, AIMatrix33 b) { var m = new AIMatrix33(); for (int r = 0; r < 9; r += 3) for (int c = 0; c < 3; c++) m._v[r + c] = a.At(r) * b.At(c) + a.At(r + 1) * b.At(c + 3) + a.At(r + 2) * b.At(c + 6); return m; }
    /// <summary>setRotateZ (0x71006690e0): turned so that its z axis has this direction.</summary>
    internal AIMatrix33 TurnedTo(Vec z) => From(Quat.Between(Column(2), z, out _)) * this;
    /// <summary>slerpTo (0x7101370010).</summary>
    internal static AIMatrix33 Slerp(Real t, AIMatrix33 a, AIMatrix33 b) => From(Quat.Slerp(t, a.ToQuat(), b.ToQuat()));
    internal Quat ToQuat() => Quat.Of((r, c) => this[3 * r + c]);
    internal static bool IsWithin(Real by, AIMatrix33 a, AIMatrix33 b) { for (int k = 0; k < 9; k++) if (!Vec.IsWithin(by, a.At(k), b.At(k))) return false; return true; }

    /// <summary>inverse (0x7100ad12ec). null: it has none, and nothing is written.</summary>
    internal AIMatrix33? Inverse()
    {
        Real a = At(0), b = At(1), c = At(2), d = At(3), e = At(4), f = At(5), g = At(6), h = At(7), i = At(8), x = e * i - h * f, z = h * d - e * g, t = c * z + (a * x + b * (f * g - i * d)); if (!(t != 0f)) return null; t = 1f / t;
        return Of(x * t, t * -(i * b - h * c), (f * b - e * c) * t, t * -(i * d - f * g), (a * i - g * c) * t, t * -(a * f - d * c), z * t, t * -(a * h - b * g), (a * e - b * d) * t);
    }
}

/// <summary>A rotation and a place: three rows of four numbers.</summary>
public sealed class AIMatrix34
{
    private readonly float[] _v = new float[12];
    public float this[int index] { get => (uint)index > 11 ? 0 : _v[index]; set => _v[index] = value; }
    internal Real At(int k) => this[k];
    public static AIMatrix34 Identity { get; } = new() { _v = { [0] = 1, [5] = 1, [10] = 1 } };
    /// <summary>The memory of a node: those who look at it see the new numbers.</summary>
    public void Set(AIMatrix34 m) => m._v.CopyTo(_v, 0);
    internal static AIMatrix34 Of(AIMatrix33 r, Vec at) { var m = new AIMatrix34(); for (int k = 0; k < 9; k++) m._v[k + k / 3] = r[k]; (m._v[3], m._v[7], m._v[11]) = (at.X, at.Y, at.Z); return m; }
    internal AIMatrix33 Rotation { get { var m = new AIMatrix33(); for (int k = 0; k < 9; k++) m[k] = _v[k + k / 3]; return m; } }
    internal Vec Place => new(_v[3], _v[7], _v[11]);

    /// <summary>multiply (0x7100837ce0), which rounds only once where it multiplies and adds.</summary>
    public static AIMatrix34 operator *(AIMatrix34 a, AIMatrix34 b)
    {
        var m = new AIMatrix34(); for (int r = 0; r < 12; r += 4) for (int c = 0; c < 4; c++)
            m._v[r + c] = (c == 3 ? a.At(r + 3) : (Real)0f) + Real.MultiplyAdd(b.At(c + 8), a.At(r + 2), Real.MultiplyAdd(b.At(c + 4), a.At(r + 1), b.At(c) * a.At(r)));
        return m;
    }
    /// <summary>multiply (0x71006cb108).</summary>
    public static AIMatrix34 operator *(AIMatrix34 a, AIMatrix33 b)
    {
        var m = new AIMatrix34(); for (int r = 0; r < 12; r += 4) { for (int c = 0; c < 3; c++) m._v[r + c] = a.At(r) * b.At(c) + a.At(r + 1) * b.At(c + 3) + a.At(r + 2) * b.At(c + 6); m._v[r + 3] = a._v[r + 3]; }
        return m;
    }
    /// <summary>slerpTo (0x71013d4224). Its place is zero.</summary>
    internal static AIMatrix34 Slerp(Real t, AIMatrix34 a, AIMatrix34 b) => Of(AIMatrix33.From(Quat.Slerp(t, a.ToQuat(), b.ToQuat())), Vec.Zero);
    internal Quat ToQuat() => Quat.Of((r, c) => _v[4 * r + c]);
    internal static bool IsWithin(Real by, AIMatrix34 a, AIMatrix34 b) { for (int k = 0; k < 12; k++) if (!Vec.IsWithin(by, a.At(k), b.At(k))) return false; return true; }

    /// <summary>inverse (0x71009aeccc). null: it has none.</summary>
    internal AIMatrix34? Inverse()
    {
        Real a = At(0), b = At(1), c = At(2), d = At(4), e = At(5), f = At(6), g = At(8), h = At(9), i = At(10), x = e * i - h * f, y = h * d - e * g, t = c * y + (a * x + b * (f * g - i * d)); if (!(t != 0f)) return null;
        Real u = -(i * d - f * g), px = At(3), py = At(7), pz = At(11); t = 1f / t; Real m1 = t * -(i * b - h * c), m9 = t * -(a * h - b * g), m5 = (a * i - g * c) * t, m2 = (f * b - e * c) * t, m6 = t * -(a * f - d * c), m10 = (a * e - b * d) * t;
        var m = new AIMatrix34(); Real[] v = [x * t, m1, m2, px * -(x * t) - m1 * py - m2 * pz, t * u, m5, m6, px * -(t * u) - m5 * py - m6 * pz, y * t, m9, m10, px * -(y * t) - m9 * py - m10 * pz]; for (int k = 0; k < 12; k++) m._v[k] = v[k]; return m;
    }
}

internal static class Values
{
    extension(AIRef r)
    {
        public Real F => r.Float;
        public Vec V => r.Vector;
        public AIMatrix33? M33 => r.Pointer as AIMatrix33;
        public AIMatrix34? M34 => r.Pointer as AIMatrix34;
    }
    /// <summary>A value between two others.</summary>
    public static Real Between(MSysEngineSharp.Systems.SeadRandom random, Real min, Real max) => min + (max - min) * (Real)random.GetF32();
}
