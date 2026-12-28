using System.Numerics;

namespace MSysComponentSharp.Culling;

/// <summary>Four floats that the exe calculates with at once. They round and compare as its own, and what is too small to be a normal number is 0.</summary>
internal readonly record struct Lanes(float X, float Y, float Z, float W)
{
    private static float F(float v) => MathF.Abs(v) < 1.17549435e-38f ? MathF.CopySign(0, v) : v;
    private static float Mul(float a, float b) => F(F(a) * F(b));
    private static float Fma(float a, float b, float c) => F(MathF.FusedMultiplyAdd(F(a), F(b), F(c)));
    public float this[int i] => i switch { 0 => X, 1 => Y, 2 => Z, _ => W };
    public static Lanes All(float v) => new(v, v, v, v);
    public static Lanes From(Vector3 v) => new(v.X, v.Y, v.Z, 0);
    public Vector3 Xyz => new(X, Y, Z);

    public static Lanes operator *(Lanes a, Lanes b) => new(Mul(a.X, b.X), Mul(a.Y, b.Y), Mul(a.Z, b.Z), Mul(a.W, b.W));
    public static Lanes operator *(Lanes a, float b) => a * All(b);
    public static Lanes operator +(Lanes a, Lanes b) => new(F(F(a.X) + F(b.X)), F(F(a.Y) + F(b.Y)), F(F(a.Z) + F(b.Z)), F(F(a.W) + F(b.W)));
    public static Lanes operator -(Lanes a, Lanes b) => new(F(F(a.X) - F(b.X)), F(F(a.Y) - F(b.Y)), F(F(a.Z) - F(b.Z)), F(F(a.W) - F(b.W)));
    public static Lanes operator -(Lanes a) => new(-a.X, -a.Y, -a.Z, -a.W);
    /// <summary>fmla: this + a * b, rounded once.</summary>
    public Lanes Plus(Lanes a, Lanes b) => new(Fma(a.X, b.X, X), Fma(a.Y, b.Y, Y), Fma(a.Z, b.Z, Z), Fma(a.W, b.W, W));
    /// <summary>fmls: this - a * b, rounded once.</summary>
    public Lanes Minus(Lanes a, Lanes b) => Plus(-a, b);
    public Lanes Pick(int x, int y, int z, int w) => new(this[x], this[y], this[z], this[w]);

    /// <summary>The square of the distance, added up in the order (z + x) + (w + y).</summary>
    public static float DistanceSquared(Lanes a, Lanes b) { var d = a - b; d *= d; return F(F(d.Z + d.X) + F(d.W + d.Y)); }

    /// <summary>frecpe: the reciprocal, right to about 8 bits. The table is the one that ARM prescribes for every chip.</summary>
    public static float ReciprocalEstimate(float x)
    {
        x = F(x); if (float.IsNaN(x)) return float.NaN; if (x == 0) return MathF.CopySign(float.PositiveInfinity, x);
        uint bits = BitConverter.SingleToUInt32Bits(x), sign = bits & 0x80000000, exponent = bits >> 23 & 0xff; if (exponent >= 253) return BitConverter.UInt32BitsToSingle(sign);
        uint a = (256 + (bits >> 15 & 0xff)) * 2 + 1, r = ((1u << 19) / a + 1) / 2; return BitConverter.UInt32BitsToSingle(sign | 253 - exponent << 23 | (r & 0xff) << 15);
    }
    /// <summary>frecps: how much an estimate has to be multiplied by to come closer.</summary>
    private static float ReciprocalStep(float a, float b) => float.IsInfinity(F(a)) && F(b) == 0 || F(a) == 0 && float.IsInfinity(F(b)) ? 2 : Fma(-a, b, 2);
    /// <summary>The reciprocal as the exe has it here: the estimate and two steps, which is not always what a division gives.</summary>
    public static float Reciprocal(float x) { float e = ReciprocalEstimate(x); e = Mul(e, ReciprocalStep(e, x)); return Mul(e, ReciprocalStep(e, x)); }
}

/// <summary>A matrix as four columns of which each fills the four lanes.</summary>
internal readonly record struct LaneMatrix(Lanes A, Lanes B, Lanes C, Lanes D)
{
    /// <summary>One lane after the other times the columns, the later ones fused, and then the last column.</summary>
    public Lanes Transform(Lanes p) => (A * p.X).Plus(B, Lanes.All(p.Y)).Plus(C, Lanes.All(p.Z)) + D;

    /// <summary>Inline in 0x7100c303e4 and 0x7100c309f4. All 0 if there is none.</summary>
    public LaneMatrix Inverse()
    {
        static Lanes P(Lanes v) => v.Pick(1, 2, 0, 3);
        static Lanes Q(Lanes v) => v.Pick(2, 0, 1, 3);
        static float F(float v) => MathF.Abs(v) < 1.17549435e-38f ? MathF.CopySign(0, v) : v;
        var d = A * P(B) * Q(C) - Q(B) * A * P(C); float det = F(F(d.X + d.Y) + F(d.Z + d.W));
        if (det == 0) return default; var r = Lanes.All(Lanes.Reciprocal(det));
        Lanes x = new(A.X, B.X, C.X, 0), y = new(A.Y, B.Y, C.Y, 0), z = new(A.Z, B.Z, C.Z, 0);
        Lanes a = r * (P(y) * Q(z)).Minus(Q(y), P(z)), b = r * (P(z) * Q(x)).Minus(Q(z), P(x)), c = r * (Q(y) * P(x)).Minus(Q(x), P(y));
        return new(a, b, c, (-a * D.X).Minus(b, Lanes.All(D.Y)).Minus(c, Lanes.All(D.Z)));
    }
}
