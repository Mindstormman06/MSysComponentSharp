using System.Numerics;
using MSysEngineSharp.Actors;

namespace MSysComponentSharp.AI;

// Numbers, vectors and matrices. All rounds as in the exe: each step by itself, in its order, and never two at once unless it is said.
public sealed partial class BasicNodes
{
    private static readonly Real Eps = Real.Epsilon, One = 1f, Zero = 0f, FramesPerSecond = 30f, SecondsPerFrame = BitConverter.UInt32BitsToSingle(0x3d088889);

    // the rows of an actor's rotation lie one after the other; its columns are the axes
    internal static Vec Front(Transform t) => new(t.R02, t.R12, t.R22);
    internal static Vec Up(Transform t) => new(t.R01, t.R11, t.R21);
    internal static Vec Side(Transform t) => new(t.R00, t.R10, t.R20);
    internal static float Number(Transform t, int k) => k switch { 0 => t.R00, 1 => t.R01, 2 => t.R02, 3 => t.R10, 4 => t.R11, 5 => t.R12, 6 => t.R20, 7 => t.R21, _ => t.R22 };
    internal static AIMatrix34 Matrix(Transform t) => AIMatrix34.Of(new(k => Number(t, k)), t.Position);
    private static Real Clamp(Real v, Real min, Real max) { Real x = v > max ? max : v; return v < min ? min : x; }
    private static Real Flip(uint random) => (int)((random & 2) - 1);
    private static bool IsNear(Vec a, Vec b, Real by) => Vec.IsWithin(by, a.X, b.X) && Vec.IsWithin(by, a.Y, b.Y) && Vec.IsWithin(by, a.Z, b.Z);
    /// <summary>The angle of a rotation.</summary>
    private static Real AngleOf(Quat q) { Real w = Real.Between(-1f, q.W, 1f); if (w < -1f) return Real.TwoPi; w = Real.Acos(w); return w + w; }

    /// <summary>0x710085c410: part of the way to the goal, but at least one length and at most another.</summary>
    private static void Approach(Real rate, Real min, Real max, ref Vec v, Vec goal)
    {
        Vec d = goal - v; Real l = d.Length; if (!(l != 0f)) return;
        if (l * rate < min) { if (l < min) { v = goal; return; } rate = min / l; } else if (!(l * rate < max)) rate = max / l;
        v = new(v.X + d.X * rate, d.Y * rate + v.Y, d.Z * rate + v.Z);
    }
    /// <summary>0x7101df7690: the same for a number.</summary>
    private static Real Approach(Real v, Real goal, Real rate, Real min, Real max)
    {
        Real d = goal - v, s = d * rate; if (s < -max) return v - max;
        if (!(s < -min)) { if (s < 0f) return d > -min ? goal : v - min; if (s == 0f) return v; if (s < min) return d < min ? goal : v + min; if (!(s < max)) return v + max; }
        return v + s;
    }
    /// <summary>0x7100b42da8: with the time.</summary>
    private static Real Approach(Real v, Real goal, Real rate, Real min, Real max, Real frames)
    {
        Real d = goal - v, s = (1f - Real.Pow(1f - rate, frames)) * d; max *= frames; if (s < -max) return v - max; min *= frames;
        if (!(s < -min)) { if (s < 0f) return d > -min ? goal : v - min; if (s == 0f) return v; if (s < min) return d < min ? goal : min + v; if (!(s < max)) return max + v; }
        return v + s;
    }

    // which axis of a rotation is nearest to a direction: 0 x, 1 y, 2 z, and the direction in that rotation
    private static (int Axis, Vec Local) NearestAxis(Vec v, AIMatrix33? m, bool isLocal)
    {
        if (!isLocal && m?.Inverse() is { } i) v = i * v;
        var a = new Vec(Real.Abs(v.X), Real.Abs(v.Y), Real.Abs(v.Z)); Real x = Vec.Angle(Vec.AxisX, a), y = Vec.Angle(Vec.AxisY, a), z = Vec.Angle(Vec.AxisZ, a), least = x < y ? x < z ? x : z : y < z ? y : z;
        return (x - least is var dx && -Eps <= dx && dx <= Eps ? 0 : y - least is var dy && -Eps <= dy && dy <= Eps ? 1 : 2, v);
    }

    private static void AddMath()
    {
        // ---- numbers
        Plain("QueryMathAddF32", n => { var a = n.F("InputA"); var b = n.F("InputB"); var o = n.OF("Result"); return () => o.Set(a.F + b.F); });
        Plain("QueryMathSubF32", n => { var a = n.F("InputA"); var b = n.F("InputB"); var o = n.OF("Result"); return () => o.Set(a.F - b.F); });
        Plain("QueryMathMulF32", n => { var a = n.F("InputA"); var b = n.F("InputB"); var o = n.OF("Result"); return () => o.Set(a.F * b.F); });
        Plain("QueryMathDivF32", n => { var a = n.F("InputA"); var b = n.F("InputB"); var o = n.OF("Result"); return () => o.Set(b.F != 0f ? a.F / b.F : Zero); });
        Plain("QueryMathAbsF32", n => { var a = n.F("Input"); var o = n.OF("Result"); return () => o.Set(Real.Abs(a.F)); });
        Plain("QueryMathCosF32", n => { var a = n.F("Input"); var o = n.OF("Result"); return () => o.Set(Real.Cos(a.F)); });
        Plain("QueryMathSinF32", n => { var a = n.F("Input"); var o = n.OF("Result"); return () => o.Set(Real.Sin(a.F)); });
        Plain("QueryMathAcosF32", n => { var a = n.F("Input"); var o = n.OF("Result"); return () => { Real x = a.F; o.Set(x < -1f ? Real.Pi : 1f < x ? Zero : Real.Acos(x)); }; });
        Plain("QueryMathAsinF32", n => { var a = n.F("Input"); var o = n.OF("Result"); return () => { Real x = a.F; o.Set(x < -1f ? -Real.HalfPi : 1f < x ? Real.HalfPi : (Real)MSysROMSharp.Banc.SdkMath.Asin(x)); }; });
        Plain("QueryMathAtan2F32", n => { var a = n.F("InputA"); var b = n.F("InputB"); var o = n.OF("Result"); return () => o.Set(Real.Atan2(b.F, a.F)); });
        Plain("QueryMathF32Min", n =>
        {
            var a = n.Inputs(MSysROMSharp.AI.AIType.Float, "Inputs"); bool several = n.Data.Inputs.Any(i => i.Name == "Inputs" && i.IsMultiple); var o = n.OF("Min");
            return () => { if (a.Count > 0 && !several) { o.Set(a[0].F); return; } Real m = 3.4028235e+38f; foreach (var x in a) m = x.F < m ? x.F : m; o.Set(m); };
        });
        Query("QueryMathF32Min2", n => { var a = n.F("a"); var b = n.F("b"); var o = n.OF("F32"); return () => o.Set(a.F < b.F ? a.F : b.F); });
        Query("QueryMathF32Max2", n => { var a = n.F("a"); var b = n.F("b"); var o = n.OF("F32"); return () => o.Set(a.F > b.F ? a.F : b.F); });
        Query("QueryMathPowF32", n => { var a = n.F("Base"); var b = n.F("Exponent"); var o = n.OF("Power"); return () => o.Set(Real.Pow(a.F, b.F)); });
        Query("QueryMathSurplusF32", n => { var a = n.F("InputA"); var b = n.F("InputB"); var o = n.OF("Result"); return () => { o.Set((float)a.F % (float)b.F); n.Succeed(); }; });
        Query("QueryMathSignF32", n => { var a = n.F("F32"); var o = n.OF("sign"); return () => o.Set(a.F >= 0f ? One : -1f); });
        Query("QueryMathLerpF32", n => { var a = n.F("FromF32"); var b = n.F("ToF32"); var t = n.F("Rate"); var o = n.OF("F32"); return () => o.Set(a.F + (b.F - a.F) * t.F); });
        Query("QueryMathRatioF32", n => { var clamp = n.PB("IsEnableClampRatio"); var a = n.F("Min"); var b = n.F("Max"); var v = n.F("Value"); var o = n.OF("Ratio"); return () => { Real r = (v.F - a.F) / (b.F - a.F); o.Set(clamp.Bool ? Real.Between(0f, r, 1f) : r); }; });
        Query("QueryMathClampF32", n => { var a = n.F("Min"); var v = n.F("Value"); var b = n.F("Max"); var o = n.OF("F32"); return () => o.Set(Clamp(v.F, a.F, b.F)); });
        Values("QueryMathfClamp2", Runs.Always | Runs.Succeeds, n => { var a = n.PF("Min"); var b = n.PF("Max"); var v = n.F("F32"); var o = n.OF("F32"); return () => o.Set(Clamp(v.F, a.F, b.F)); });
        Query("QueryMathClampUnderMax", n => { var v = n.F("F32"); var b = n.F("Max"); var o = n.OF("F32"); return () => o.Set(v.F > b.F ? b.F : v.F); });
        Query("QueryMathClampOverMin", n => { var v = n.F("F32"); var a = n.F("Min"); var o = n.OF("F32"); return () => o.Set(v.F < a.F ? a.F : v.F); });
        Values("QueryMathLessF32", Runs.Always, n => { var a = n.F("F32"); var b = n.F("F32Base"); var o = n.OB("Bool"); return () => o.Set(a.F < b.F); });
        Query("QueryMathLessOrEqualF32", n => { var a = n.F("F32"); var b = n.F("F32Base"); var o = n.OB("Bool"); return () => o.Set(a.F <= b.F); });
        Query("QueryMathEqualF32", n => { var a = n.F("F32"); var b = n.F("S32Base"); var o = n.OB("Bool"); return () => o.Set(Vec.IsWithin(Eps, a.F, b.F)); });
        Query("QueryMathSpeedMpf2SpeedMps", n => { var a = n.F("mpf"); var o = n.OF("mps"); return () => o.Set(a.F * FramesPerSecond); });
        Query("QueryMathSpeedMps2SpeedMpf", n => { var a = n.F("mps"); var o = n.OF("mpf"); return () => o.Set(a.F / FramesPerSecond); });
        Query("QueryMathAddCalc", n =>
        {
            var v = n.F("CurrentValue"); var goal = n.F("TargetValue"); var rate = n.F("Rate"); var max = n.F("Max"); var min = n.F("Min"); var o = n.OF("Result"); return () => o.Set(Approach(v.F, goal.F, rate.F, min.F, max.F, n.Frames));
        });
        Query("QueryMathApproachWithDeltaClampedToF32", n =>
        {
            var timed = n.PB("IsUseVFR"); var v = n.F("Current"); var goal = n.F("Target"); var rate = n.F("Ratio"); var min = n.F("MinDelta"); var max = n.F("MaxDelta"); var o = n.OF("F32");
            return () => o.Set(timed.Bool ? Approach(v.F, goal.F, rate.F, min.F, max.F, n.Frames) : Approach(v.F, goal.F, rate.F, min.F, max.F));
        });
        Query("QueryMathApproachF32", n =>
        {
            var timed = n.PB("IsUseVFR"); var v = n.F("Current"); var goal = n.F("Target"); var rate = n.F("LerpRatio"); var o = n.OF("F32"); return () => { o.Set(v.F + (goal.F - v.F) * (timed.Bool ? n.Rate(rate.F) : rate.F)); n.Succeed(); };
        });
        Query("QueryMathApproachDifferentLerpRatioWhenTowardZeroF32", n =>
        {
            var timed = n.PB("IsUseVFR"); var v = n.F("Current"); var goal = n.F("Target"); var toward = n.F("LerpRatioTowardZero"); var leave = n.F("LerpRatioLeaveZero"); var o = n.OF("F32");
            return () => { Real g = goal.F, c = v.F; bool to = -Eps <= g ? g < Eps || g < c : c < g; Real r = (to ? toward : leave).F; o.Set(c + (g - c) * (timed.Bool ? n.Rate(r) : r)); n.Succeed(); };
        });
        Query("QueryMathChaseF32ToF32", n =>
        {
            var v = n.F("FromVal"); var goal = n.F("ToVal"); var speed = n.F("Speed"); var o = n.OF("Result"); var there = n.OB("IsArrived");
            return () => { Real d = goal.F - v.F, s = speed.F; bool ok = !(s < Real.Abs(d)); Real r = v.F + (d > 0f ? s : -s); o.Set(ok ? goal.F : r); there.Set(ok); };
        });
        Query("QueryMathRandomF32", n => { var a = n.F("Min"); var b = n.F("Max"); var o = n.OF("Output"); return () => o.Set(a.F <= b.F ? AI.Values.Between(n.Random, a.F, b.F) : a.F); });
        Query("QueryMathRandomF32Once", n => { var a = n.PF("Min"); var b = n.PF("Max"); var o = n.OF("Output"); return () => { if (!n.IsEntered) o.Set(a.F <= b.F ? AI.Values.Between(n.Random, a.F, b.F) : a.F); }; });
        Query("QueryMathRandomInRangeF32", n =>
        {
            var a = n.F("ValueA"); var b = n.F("ValueB"); var o = n.OF("Output"); return () => { Real x = a.F, y = b.F; o.Set(x == y ? x : x < y ? x + (y - x) * (Real)n.Random.GetF32() : x >= y ? y + (x - y) * (Real)n.Random.GetF32() : y); };
        });
        Query("QueryMathRandomSignOnce", n => { var o = n.OF("Output"); return () => { if (!n.IsEntered) o.Set(Flip(n.Random.GetU32())); }; });
        Values("QueryMathGetPi", Runs.Query, n => { n.OF("F32").Set(Real.Pi); n.IsConstant(); return null; });
        Values("QueryMathGetPiHalf", Runs.Query, n => { n.OF("F32").Set(Real.HalfPi); n.IsConstant(); return null; });

        // ---- whole numbers
        Plain("QueryMathAddS32", n => { var a = n.I("InputA"); var b = n.I("InputB"); var o = n.OI("Result"); return () => o.Set(a.Int + b.Int); });
        Plain("QueryMathSubS32", n => { var a = n.I("InputA"); var b = n.I("InputB"); var o = n.OI("Result"); return () => o.Set(a.Int - b.Int); });
        Plain("QueryMathMulS32", n => { var a = n.I("InputA"); var b = n.I("InputB"); var o = n.OI("Result"); return () => o.Set(a.Int * b.Int); });
        Plain("QueryMathDivS32", n => { var a = n.I("InputA"); var b = n.I("InputB"); var o = n.OI("Result"); return () => o.Set(Divide(a.Int, b.Int)); });
        Plain("QueryMathAbsS32", n => { var a = n.I("Input"); var o = n.OI("Result"); return () => o.Set(a.Int < 0 ? -a.Int : a.Int); });
        Query("QueryMathSurplusS32", n => { var a = n.I("InputA"); var b = n.I("InputB"); var o = n.OI("Result"); return () => o.Set(a.Int - Divide(a.Int, b.Int) * b.Int); });
        Query("QueryMathClampS32", n => { var a = n.I("Min"); var v = n.I("Value"); var b = n.I("Max"); var o = n.OI("S32"); return () => o.Set(a.Int <= v.Int ? v.Int <= b.Int ? v.Int : b.Int : a.Int); });
        Query("QueryMathEqualS32", n => { var a = n.I("S32"); var b = n.I("S32Base"); var o = n.OB("Bool"); return () => o.Set(a.Int == b.Int); });
        Query("QueryMathNotEqualS32", n => { var a = n.I("S32"); var b = n.I("S32Base"); var o = n.OB("Bool"); return () => o.Set(a.Int != b.Int); });
        Query("QueryMathLessS32", n => { var a = n.I("S32"); var b = n.I("S32Base"); var o = n.OB("Bool"); return () => o.Set(a.Int < b.Int); });
        Query("QueryMathLessOrEqualS32", n => { var a = n.I("S32"); var b = n.I("S32Base"); var o = n.OB("Result"); return () => o.Set(a.Int <= b.Int); });
        Query("QueryMathEqualU32", n => { var a = n.P("U32"); var b = n.P("U32Base"); var o = n.OB("IsEqual"); return () => o.Set(a.Pointer is AIValue<uint> x && b.Pointer is AIValue<uint> y && x.Value == y.Value); });
        Query("QueryMathRandomS32", n => { var a = n.I("Min"); var b = n.I("Max"); var o = n.OI("Output"); return () => o.Set(a.Int <= b.Int ? a.Int + (int)n.Random.GetU32((uint)(b.Int - a.Int)) : a.Int); });
        Query("QueryMathRandomS32Once", n => { var a = n.PI("Min"); var b = n.PI("Max"); var o = n.OI("Output"); return () => { if (!n.IsEntered) o.Set(a.Int <= b.Int ? a.Int + (int)n.Random.GetU32((uint)(b.Int - a.Int)) : a.Int); }; });

        // ---- angles
        Query("QueryMathDeg2Rad", n => { var a = n.F("deg"); var o = n.OF("rad"); return () => o.Set(a.F * Real.ToRadians); });
        Query("QueryMathrad2deg", n => { var a = n.F("F32"); var o = n.OF("F32"); return () => o.Set(a.F * Real.ToDegrees); });
        Query("QueryMathAngleRadToSignedDeg", n => { var a = n.F("AngleRad"); var o = n.OF("AngleDeg"); return () => { Real d = a.F * Real.ToDegrees; o.Set(d > 180f || d < -180f ? d + (Real)(float)Real.Truncate(d / 180f) * -360f : d); }; });
        Query("QueryMathRoundAngle", n => { var a = n.F("F32"); var o = n.OF("F32"); return () => o.Set(Real.Round(a.F)); });
        Query("QueryMathRoundAngleMinusPiToPi", n => { var a = n.F("F32"); var o = n.OF("F32"); return () => o.Set(Real.Wrap(a.F)); });
        Query("QueryMathClmapPlusMinus180Degree", n =>
        {
            var a = n.F("Input"); var o = n.OF("Output"); return () => { Real v = a.F; while (v > 180f || v < -180f) v = v <= 180f ? -180f <= v ? v : v + 360f : v + -360f; o.Set(v); };
        });

        // ---- vectors
        Plain("QueryMathAddVector3f", n => { var a = n.V("InputA"); var b = n.V("InputB"); var o = n.OV("Result"); return () => o.Set(a.V + b.V); });
        Plain("QueryMathSubVector3f", n => { var a = n.V("InputA"); var b = n.V("InputB"); var o = n.OV("Result"); return () => o.Set(a.V - b.V); });
        Query("QueryMathVector3fGetElements", n => { var v = n.V("Vector"); var x = n.OF("f32_X"); var y = n.OF("f32_Y"); var z = n.OF("f32_Z"); return () => { x.Set(v.V.X); y.Set(v.V.Y); z.Set(v.V.Z); }; });
        Values("QueryMathVector2fGetElements", Runs.Always | Runs.Succeeds, n => { var v = n.P("Vector2f"); var x = n.OF("f32_X"); var y = n.OF("f32_Y"); return () => { if (v.Pointer is AIValue<Vector2> p) { x.Set(p.Value.X); y.Set(p.Value.Y); } }; });
        Query("QueryMathMakeVector3fFromXYZ", n => { var x = n.F("X"); var y = n.F("Y"); var z = n.F("Z"); var o = n.OV("Vector3f"); return () => o.Set(new Vec(x.F, y.F, z.F)); });
        Query("QueryMathMakeXZVector3f", n => { var v = n.V("Vector"); var o = n.OV("Vector"); return () => o.Set(v.V.Flat); });
        Query("QueryMathInvertVecotr3f", n => { var v = n.V("Vector"); var o = n.OV("Vector"); return () => o.Set(-v.V); });
        Query("QueryMathMulF32AndVector3f", n => { var a = n.F("F32"); var v = n.V("Vector"); var o = n.OV("Vector"); return () => o.Set(v.V * a.F); });
        Query("QueryMathGetVectorLength", n => { var v = n.V("Vector"); var o = n.OF("F32"); return () => o.Set(v.V.Length); });
        Query("QueryMathGetVectorSquaredLength", n => { var v = n.V("Vector"); var o = n.OF("F32"); return () => o.Set(v.V.SquaredLength); });
        Query("QueryMathGetVectorLengthXZ", n => { var v = n.V("Vector"); var o = n.OF("F32"); return () => o.Set(Real.Sqrt(v.V.X * v.V.X + v.V.Z * v.V.Z)); });
        Query("QueryMathNormalizeVector", n => { var v = n.V("Vector3f"); var o = n.OV("Vector3f"); var l = n.OF("Magnitude"); return () => { var (d, length) = v.V.Normalized(); o.Set(d); l.Set(length); }; });
        Query("QueryMathVector3fIsZero", n =>
        {
            var near = n.PB("UseEqualsEpsilon"); var v = n.V("Vector"); var o = n.OB("Bool"); return () => { Vec x = v.V; o.Set(near.Bool ? Vec.IsWithin(Eps, x, Vec.Zero) : x.X == 0f && x.Y == 0f && x.Z == 0f); n.Succeed(); };
        });
        Values("QueryMathDotVector", Runs.Plain, n => { var a = n.V("FromVector"); var b = n.V("ToVector"); var o = n.OF("F32"); return () => o.Set(Vec.Dot(a.V, b.V)); });
        Query("QueryMathCrossVector", n =>
        {
            var p = n.V("FromVector"); var q = n.V("ToVector"); var o = n.OV("Vector"); return () => { Vec a = p.V, b = q.V; o.Set(new Vec(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X)); };
        });
        Query("QueryMathGetVerticalVector", n =>
        {
            var p = n.V("input"); var q = n.V("axis"); var o = n.OV("Vector"); return () => { Vec v = p.V, a = q.V; Real d = Vec.Dot(v, a); o.Set(new Vec(-(a.X * d - v.X), -(d * a.Y - v.Y), -(d * a.Z - v.Z))); };
        });
        Values("QueryMathCalcVectorDistance", Runs.Always | Runs.Succeeds, n =>
        {
            var square = n.PB("IsCalcSquareDistance"); var flat = n.PB("IsCalcXZDistance"); var a = n.V("FromVector"); var b = n.V("ToVector"); var o = n.OF("F32");
            return () => { Vec d = a.V - b.V; Real s = (flat.Bool ? d.X * d.X : d.X * d.X + d.Y * d.Y) + d.Z * d.Z; o.Set(square.Bool ? s : Real.Sqrt(s)); };
        });
        Query("QueryMathCalcDirAndDistToTarget", n =>
        {
            var flat = n.PB("CalcOnXZPlane"); var from = n.V("StartPosition"); var to = n.V("TargetPosition"); var dir = n.OV("TargetDirection"); var dist = n.OF("TargetDistance"); var height = n.OF("TargetWorldYDistance");
            return () =>
            {
                Vec d = to.V - from.V; Real y = d.Y; if (flat.Bool) d = d.Flat; var (u, l) = d.NormalizedZ();
                if (l < BitConverter.UInt32BitsToSingle(0x3a83126f)) u = Front(n.Place); dist.Set(l); dir.Set(u); height.Set(y);
            };
        });
        Query("QueryMathCalcVectorAngle", n =>
        {
            var flat = n.PB("IsCalcXZDistance"); var a = n.V("FromVector"); var b = n.V("ToVector"); var o = n.OF("F32"); return () => o.Set(flat.Bool ? Vec.Angle(a.V.Flat, b.V.Flat) : Vec.Angle(a.V, b.V));
        });
        Query("QueryMathVectorToAngle", n =>
        {
            var a = n.V("From"); var b = n.V("To"); var o = n.OF("Angle");
            return () =>
            {
                if (a.V.HasNaN || b.V.HasNaN) { o.Set(Zero); n.Fail(); return; }
                Real w = Quat.Between(a.V, b.V, out _).W; w = Real.Between(-1f, w, 1f); if (w < -1f) o.Set(360f); else { w = Real.Acos(w); o.Set((w + w) * Real.ToDegrees); } n.Succeed();
            };
        });
        Query("QueryMathAdjustLengthOfVector3f", n =>
        {
            var v = n.V("Vector"); var length = n.F("Length"); var o = n.OV("Vector");
            return () => { Vec x = v.V; Real want = length.F, l = x.Length; if (!(l > 0f)) { o.Set(x); if (want != 0f) { n.Fail(); return; } } else o.Set(x * (want / l)); n.Succeed(); };
        });
        Values("QueryMathLerpVector", Runs.Succeeds, n =>
        {
            var rate = n.PF("LerpRate"); var timed = n.PB("UseStepRate"); var a = n.V("FromVector"); var b = n.V("ToVector"); var o = n.OV("Vector"); var there = n.OB("IsReachToVector");
            return () =>
            {
                Vec x = a.V, y = b.V; Real t = rate.F * (timed.Bool ? n.Frames : One); Vec r = new(x.X + t * (y.X - x.X), x.Y + t * (y.Y - x.Y), x.Z + t * (y.Z - x.Z)); o.Set(r);
                // at the start it has to be ten times nearer than later
                there.Set(IsNear(r, b.V, n.IsEntered ? 0.1f : 0.01f));
            };
        });
        Query("QueryMathLerpVectorByPlug", n =>
        {
            var a = n.V("FromVec3f"); var b = n.V("ToVec3f"); var t = n.F("Rate"); var o = n.OV("Vector"); return () => { Vec x = a.V, y = b.V; o.Set(new Vec(x.X + (y.X - x.X) * t.F, x.Y + (y.Y - x.Y) * t.F, x.Z + (y.Z - x.Z) * t.F)); };
        });
        Query("QueryMathApproachVector3", n =>
        {
            var rate = n.PF("Ratio"); var unit = n.PB("IsNormalized"); var a = n.V("Current"); var b = n.V("Target"); var o = n.OV("Result");
            return () => { Vec v = Toward(a.V, b.V, n.Rate(rate.F)); o.Set(unit.Bool ? v.Normalized().Direction : v); };
        });
        Query("QueryMathChaseVec3fToVec3f", n =>
        {
            var a = n.V("FromVec"); var b = n.V("ToVec"); var speed = n.F("Speed"); var o = n.OV("Result"); var there = n.OB("IsArrived");
            return () => { Vec d = b.V - a.V; if (!(speed.F < d.Length)) { o.Set(b.V); there.Set(true); return; } o.Set(d.Normalized().Direction * speed.F + a.V); there.Set(false); };
        });
        Query("QueryMathVec3fChaseVFR", n =>
        {
            var perSecond = n.PB("UseMpsForInputSpeed"); var a = n.V("FromVec"); var b = n.V("ToVec"); var speed = n.F("Speed"); var o = n.OV("ResultPos"); var there = n.OB("IsReached");
            return () => { Vec v = a.V; bool ok = Vec.Chase((perSecond.Bool ? speed.F / FramesPerSecond : speed.F) * n.Frames, ref v, b.V); o.Set(v); there.Set(ok); };
        });
        Query("QUeryMathInterpolationCubicBezierCurve", n =>
        {
            var rate = n.F("Rate"); var a = n.V("StartPos"); var d = n.V("EndPos"); var b = n.V("ControlPoint1"); var c = n.V("ControlPoint2"); var o = n.OV("Interpolation");
            return () =>
            {
                Real t = Real.Between(0f, rate.F, 1f), u = 1f - t, w0 = Real.Pow(u, 3f), w1 = t * (u * u * 3f), w2 = t * t * (u * 3f), w3 = Real.Pow(t, 3f); Real At(Real p, Real q, Real r, Real s) => w0 * p + w1 * q + w2 * r + w3 * s;
                Vec x = a.V, y = b.V, z = c.V, w = d.V; o.Set(new Vec(At(x.X, y.X, z.X, w.X), At(x.Y, y.Y, z.Y, w.Y), At(x.Z, y.Z, z.Z, w.Z)));
            };
        });
        Query("QueryMathIsPosInsideBoundBox3", n =>
        {
            var p = n.V("Pos"); var min = n.V("BoundBoxMin"); var max = n.V("BoundBoxMax"); var o = n.OB("IsInside");
            return () => { Vec v = p.V, a = min.V, b = max.V; o.Set(a.X <= v.X && v.X <= b.X && a.Y <= v.Y && v.Y <= b.Y && a.Z <= v.Z && v.Z <= b.Z); n.Succeed(); };
        });
        Query("QueryMathCalcVelocityToReachTargetPosInTime", n =>
        {
            var perFrame = n.PB("IsResultVelocityKeepMpf"); var flat = n.PB("IsCalcOnXZ"); var from = n.V("CurrentPosition"); var to = n.V("TargetPosition"); var frames = n.F("Frame"); var max = n.F("MaxSpeedMpf"); var o = n.OV("CalcedVelocity");
            return () =>
            {
                Vec d = to.V - from.V; if (flat.Bool) d = d.Flat; var (u, l) = d.Normalized(); if (l < Eps) { o.Set(Vec.Zero); return; }
                Real s = l / frames.F; s = s > max.F ? max.F : s; if (!perFrame.Bool) s *= FramesPerSecond; o.Set(u * s);
            };
        });
        Query("QueryMathMakeXZNormalizedVectorFromTargetAndSelf", n =>
        {
            var to = n.V("TargetPos"); var from = n.V("SelfPos"); var other = n.V("OutVecIfCantNormalize"); var o = n.OV("NormalizedXZVec"); var dist = n.OF("Distance");
            return () => { var (u, l) = (to.V - from.V).Flat.Normalized(); o.Set(Real.Abs(u.Length + -1f) <= 1.1920929e-06f ? u : other.V); dist.Set(l); };
        });
        Query("QueryMathEaseInApproachPosition", n =>
        {
            var stops = n.PB("EnableMakeZeroOnApproachFinish"); var at = n.V("CurPos"); var velocity = n.V("CurLinearVelocityMps"); var to = n.V("TargetPosition"); var acceleration = n.F("AccelerationRate"); var rate = n.F("VelocityRate");
            var max = n.F("MaxLinearVelocityMpf"); var min = n.F("MinLinearVelocityMpf"); var end = n.F("ApproachFinishDistance"); var next = n.OV("NextPos"); var speed = n.OV("NextLinearVelocityMps"); var there = n.OB("IsApproachFinish");
            return () =>
            {
                Vec p = at.V; var (u, l) = (to.V - p).Normalized(); if (l <= Eps || l <= end.F) { speed.Set(stops.Bool ? Vec.Zero : velocity.V); next.Set(p); there.Set(true); return; }
                Real now = Clamp(Vec.Dot(u, velocity.V) / FramesPerSecond, min.F, max.F), a = 1f - Real.Pow(1f - acceleration.F, n.Frames), r = n.Rate(rate.F); Vec v = p;
                Approach(r, min.F * n.Frames, (now + (max.F - now) * a) * n.Frames, ref v, to.V); next.Set(v); speed.Set((v - p) * FramesPerSecond); there.Set(false);
            };
        });
        Query("QueryMathCalcMovePredictPos", n =>
        {
            var at = n.V("TargetCurPos"); var velocity = n.V("TargetLinearVelocityMps"); var frames = n.F("PredictFrame"); var along = n.V("ClampBaseVecNormalized"); var x = n.F("PosClampLengthX"); var z = n.F("PosClampLengthZ"); var o = n.OV("PredictPos");
            return () =>
            {
                Vec v = velocity.V; Vec d = v * SecondsPerFrame * frames.F; Real turn = Real.AngleBetween(Real.Atan2(-v.X, v.Z), Real.Atan2(-along.V.X, along.V.Z)), c = Real.Cos(turn) * z.F, s = Real.Sin(turn) * x.F, max = Real.Sqrt(c * c + s * s);
                // without reaching the limit it goes one metre: only the direction is left
                var (u, l) = d.Normalized(); u = l <= Eps ? Vec.Zero : max < l ? u * max : u; o.Set(u + at.V);
            };
        });
        Query("QueryMathCalcRandomPosInBox", n => { var area = n.V("RandArea"); var hole = n.V("ProhibitedArea"); var o = n.OV("OutPos"); return () => { o.Set(Vec.Zero); if (RandomInBox(n, area.V, hole.V) is { } p) o.Set(p); }; });

        // ---- turning vectors
        Query("QueryMathAxisRotation", n => { var v = n.V("Vector"); var axis = n.V("Axis"); var a = n.F("RadAngle"); var o = n.OV("Vector"); return () => o.Set(Quat.About(axis.V, a.F).Rotate(v.V)); });
        Query("QueryMathVec3fAxisRotateByAngularSpeedVFR", n =>
        {
            var v = n.V("Vector3f"); var axis = n.V("RotateAxisVec"); var a = n.F("RotateAngularSpeedDpf"); var o = n.OV("NextVector3f"); return () => o.Set(Quat.About(axis.V, a.F * Real.ToRadians * n.Frames).Rotate(v.V));
        });
        Query("QueryMathRotateVector3fAxisY", n =>
        {
            var v = n.V("Vector3f"); var a = n.F("Rad"); var o = n.OV("Vector3f"); return () => { Vec x = v.V; Real r = a.F * n.Frames, c = Real.Cos(r), s = Real.Sin(r); o.Set(new Vec(c * x.X + s * x.Z, x.Y, c * x.Z - s * x.X)); };
        });
        Query("QueryMathRotateVectorAboutAxis", n =>
        {
            // the game mixes up its numbers here: the three angles are not those of the axis
            var v = n.V("Input"); var axis = n.V("Axis"); var angle = n.F("SignedAngleRad"); var o = n.OV("Output");
            return () =>
            {
                Vec x = v.V, a = axis.V; Vec side = new Vec(a.Y * x.Z - a.Z * x.Y, a.Z * x.X - a.X * x.Z, a.X * x.Y - a.Y * x.X).Normalized().Direction; Real r = angle.F; o.Set(AIMatrix33.FromAngles(new(side.Y * r, a.Y * r, x.Y * r)) * x);
            };
        });
        Query("QueryMathVectorRotationByQuatVectorRotation", n =>
        {
            var a = n.V("FromVec"); var b = n.V("ToVec"); var part = n.F("Ratio"); var o = n.OV("OutVec"); return () => { var q = Quat.Between(a.V, b.V, out _); Real r = Real.Wrap(AngleOf(q)); o.Set(Quat.About(q.Axis, r * part.F).Rotate(a.V)); };
        });
        Query("QueryMathAddCalcRotate", n =>
        {
            var from = n.V("FromVector"); var to = n.V("ToVector"); var rate = n.F("Rate"); var min = n.F("MinAngleRad"); var max = n.F("MaxAngleRad"); var o = n.OV("Vector"); var there = n.OB("IsReached");
            return () =>
            {
                Vec a = from.V.Normalized().Direction, b = to.V.Normalized().Direction; Real x = a.Y * b.Z - a.Z * b.Y, y = a.Z * b.X - a.X * b.Z, z = a.X * b.Y - a.Y * b.X, angle = Real.Atan2(Real.Sqrt(z * z + (x * x + y * y)), Vec.Dot(a, b)), least = n.Frames * min.F;
                if (angle <= least) { o.Set(b); there.Set(true); return; }
                Real most = n.Frames * max.F; angle *= 1f - Real.Pow(1f - Real.Between(0f, rate.F, 1f), n.Frames); angle = Clamp(angle, least, most); Vec v = Quat.Between(angle, a, b).Rotate(a);
                if (Real.Abs(v.Length + -1f) > 1.1920929e-06f) v = v.NormalizedZ().Direction; o.Set(v); there.Set(IsNear(v, b, Eps));
            };
        });
        Query("QueryMathApproachFrontDirToTargetDir", n =>
        {
            var flat = n.PB("CalcOnXZPlane"); var rate = n.PF("Ratio"); var max = n.PF("MaxRotAngSpeed"); var near = n.PF("ReachingThreshold"); var to = n.V("TargetPosition"); var o = n.OV("ApproachedFrontVector"); var there = n.OB("ReachedToTarget");
            return () =>
            {
                Vec front = Front(n.Place), d = to.V - (Vec)n.Place.Position; if (flat.Bool) d = d.Flat; (d, var l) = d.Normalized(); if (l <= 0f) { o.Set(front); there.Set(false); return; }
                Vec v = Toward(front, d, n.Rate(rate.F)).Normalized().Direction; Real a = Vec.Angle(v, front), most = max.F * n.Seconds; if (0f < a && most < a) v = Toward(front, v, Real.Between(0f, most / a, 1f)).Normalized().Direction;
                o.Set(v); there.Set(Vec.Angle(v, d) <= near.F);
            };
        });
        Query("QueryMathVectorRotationApproachVFR", n =>
        {
            var axis = n.PV("RotationLimitAxisVec"); var unit = n.PB("EnableNormalizeDstVec"); var from = n.V("SrcVector"); var to = n.V("TargetVector"); var rate = n.F("AngularSpeedRate"); var max = n.F("MaxAngularSpeedDpf"); var min = n.F("MinAngularSpeedDpf");
            var near = n.F("ApproachReachedAngleDistDegree"); var o = n.OV("DstVector"); var there = n.OB("IsReached"); var rest = n.OF("RestAngleRadian"); var move = n.OF("MoveAngleRadian");
            return () =>
            {
                var q = new Quat(0f, 0f, 0f, 1f) * Quat.Between(Vec.AxisY, axis.V, out _); Vec a = q.RotateBack(from.V), b = to.V; Real now = Real.Atan2(a.X, a.Z);
                if (b.X * b.X + b.Z * b.Z < Eps) { o.Set(from.V); there.Set(false); rest.Set(Zero); move.Set(Zero); return; }
                b = q.RotateBack(b); Real d = Real.AngleBetween(Real.Atan2(b.X, b.Z), now); there.Set(Real.Abs(d) <= near.F * Real.ToRadians); Real step = Approach(0f, d, rate.F, min.F * Real.ToRadians, max.F * Real.ToRadians, n.Frames);
                Vec v = q.Rotate(Quat.About(Vec.AxisY, step).Rotate(q.RotateBack(from.V))); o.Set(unit.Bool ? v.Normalized().Direction : v); rest.Set(d); move.Set(step);
            };
        });
        Query("QueryMathClampVectorXZWithAngleLimit", n =>
        {
            var along = n.V("BaseDirVecXZ"); var limit = n.F("LimitAngleDeg"); var from = n.V("SrcVec"); var o = n.OV("DstVecXZ");
            return () =>
            {
                Vec a = along.V, v = from.V; Real max = limit.F * Real.ToRadians, yaw = Real.Atan2(a.X, a.Z), d = Real.Wrap(Real.Atan2(v.X, v.Z) - yaw); if (!(max < Real.Abs(d))) { o.Set(v); return; }
                Vec u = Quat.About(Vec.AxisY, yaw + Clamp(d, -max, max)).Rotate(Vec.AxisZ); Real l = Vec.Dot(u, v); o.Set(u * Real.Max(l, 0f));
            };
        });
        Query("QueryMathPhysicsCctApproachForwardAndForwardDirY", n =>
        {
            var front = n.V("CurForward"); var up = n.V("CurForwardDirY"); var to = n.V("AxisZTargetVec"); var yawRate = n.F("YRotApproachRatio"); var pitchRate = n.F("XRotApproachRatio"); var max = n.F("XRotLimitMaxAngleDeg"); var min = n.F("XRotLimitMinAngleDeg");
            var next = n.OV("NextForward"); var nextUp = n.OV("NextForwardDirY");
            return () =>
            {
                Vec goal = to.V, flat = goal.Flat, f = front.V, u = up.V; if (flat.X * flat.X + 0f + flat.Z * flat.Z <= BitConverter.UInt32BitsToSingle(0x3727c5ac)) { next.Set(f); nextUp.Set(u); return; }
                var q = Quat.Between(f, flat.Normalized().Direction, out _); Real a = Real.Acos(Real.Between(-1f, q.W, 1f)); a += a; Real yaw = 0f <= q.Axis.Y ? a : -a;
                Real s = Real.Sqrt(u.X * u.X + u.Z * u.Z); if (!(f.X * u.X + f.Y * u.Y + f.Z * u.Z >= 0f)) s = -s; Real pitch = MSysROMSharp.Banc.SdkMath.Asin(Real.Between(-1f, s, 1f)), toRadians = BitConverter.UInt32BitsToSingle(0xbc8efa35);
                Real want = Clamp(Real.Atan2(-goal.Y, Real.Sqrt(goal.X * goal.X + goal.Z * goal.Z)), max.F * toRadians, min.F * toRadians), y = Real.Pow(1f - yawRate.F, n.Frames), p = Real.Pow(1f - pitchRate.F, n.Frames);
                var m = AIMatrix33.FromAngles(new(pitch + (want - pitch) * (1f - p) + 0f, yaw * (1f - y) + 0f + Real.Atan2(f.X, f.Z), 0f)); next.Set(m.Column(2).Flat.Normalized().Direction); nextUp.Set(m.Column(1));
            };
        });
        Query("QueryMathVec3fFigureEightKnot", n =>
        {
            var at = n.V("BasePos"); var turn = n.P("BaseRot"); var time = n.F("T"); var scale = n.V("Scale"); var o = n.OV("Result");
            return () =>
            {
                if (turn.M33 is not { } m) return; Real t = time.F; Vec s = scale.V, v = new(s.X * Real.Sin(t + t), s.Y * (Real.Sin(t) * Real.Cos(t * 0.5f)), Real.Sin(t * 4f) * s.Z); o.Set(AIMatrix34.Of(m, Vec.Zero) * v + at.V);
            };
        });

        // ---- matrices
        Query("QueryMathGetIdentityMat33f", n => { foreach (var x in n.Data.Outputs) n.OP(x.Name).Point(AIMatrix33.Identity); n.IsConstant(); return null; });
        Query("QueryMathMat33fGetElements", n =>
        {
            var p = n.P("Mat33F"); var x = n.OV("Vector3f_X"); var y = n.OV("Vector3f_Y"); var z = n.OV("Vector3f_Z"); return () => { var m = p.M33; x.Set(m?.Column(0) ?? Vec.AxisX); y.Set(m?.Column(1) ?? Vec.AxisY); z.Set(m?.Column(2) ?? Vec.AxisZ); };
        });
        Values("QueryMathGetMtxBaseVector", Runs.Always | Runs.Succeeds, n =>
        {
            var axis = n.PI("BaseAxisNum"); var a = n.P("Mat33F"); var b = n.P("Mat34F"); var o = n.OV("Vector"); return () => o.Set(a.M33 is { } m ? m.Column(axis.Int) : b.M34 is { } k ? new Vec(k[axis.Int], k[axis.Int + 4], k[axis.Int + 8]) : Vec.AxisZ);
        });
        Query("QueryMathMatrix33fGetBase", n =>
        {
            var unit = n.PB("IsNormalize"); var p = n.P("Matrix33f"); var axis = n.I("Axis"); var o = n.OV("Vector3f");
            return () => { o.Set(Vec.Zero); if (p.M33 is not { } m) { n.Fail(); return; } Vec v = m.Column(axis.Int); o.Set(unit.Bool ? v.Normalized().Direction : v); n.Succeed(); };
        });
        Query("QueryMathMtx34fToVec3fMat33f", n =>
        {
            var own = new AIMatrix33(); var p = n.P("Matrix34f"); var r = n.OP("Rotation"); var t = n.OV("Translation"); return () => { if (p.M34 is not { } m) return; own.Set(m.Rotation); r.Point(own); t.Set(m.Place); };
        });
        Query("QueryMathVec3fMat33fToMtx34f", n => { var own = new AIMatrix34(); var r = n.P("Rotation"); var t = n.V("Translation"); var o = n.OP("Matrix34f"); return () => { if (r.M33 is not { } m) return; own.Set(AIMatrix34.Of(m, t.V)); o.Point(own); }; });
        Query("QueryMathRotateMat33FAndVector3f", n => { var p = n.P("Mat33F"); var v = n.V("Vector"); var o = n.OV("Vector"); return () => o.Set(p.M33 is { } m ? m * v.V : v.V); });
        Query("QueryMathRotateMat34fAndVecor3f", n => { var p = n.P("Mat34F"); var v = n.V("Vector"); var o = n.OV("Vector"); return () => o.Set(p.M34 is { } m ? Vec.Turn(m, v.V) : v.V); });
        Query("QueryMathMulVector3fAndMat34f", n => { var p = n.P("Mat34F"); var v = n.V("Vector"); var o = n.OV("Vector"); return () => { if (p.M34 is { } m) o.Set(m * v.V); }; });
        Query("QueryMathVec3fMulByInvActorMatrix", n =>
        {
            var flat = n.PB("CalcOnXZPlane"); var unit = n.PB("NormalizeResult"); var turnOnly = n.PB("OnlyUseActorRot"); var v = n.V("Input"); var o = n.OV("Result");
            return () =>
            {
                var t = n.Place; if (turnOnly.Bool) t = t with { Position = default }; if (Matrix(t).Inverse() is not { } m) return; Vec x = m * v.V; if (flat.Bool) x = x.Flat;
                if (unit.Bool) { (x, var l) = x.Normalized(); if (l < BitConverter.UInt32BitsToSingle(0x3a83126f)) x = Front(t); } o.Set(x);
            };
        });
        Turning("QueryMathRotateYMat33f", a => new(0f, a, 0f)); Turning("QueryMathRotatePitchMat33f", a => new(a, 0f, 0f));
        static void Turning(string name, Func<Real, Vec> angles) => Query(name, n =>
        {
            var own = new AIMatrix33(); var p = n.P("Mat33f"); var a = n.F("RotAmountDeg"); var o = n.OP("Mat33f"); return () => { if (p.M33 is not { } m) return; own.Set(m * AIMatrix33.FromAngles(angles(a.F * Real.ToRadians))); o.Point(own); };
        });
        Query("QueryMathRotateAxisMat33f", n =>
        {
            var own = new AIMatrix33(); var p = n.P("Mat33f"); var axis = n.V("RotateAxis"); var a = n.F("RotAmountRad"); var o = n.OP("Mat33f"); return () => { if (p.M33 is not { } m) return; own.Set(m * AIMatrix33.About(axis.V, a.F)); o.Point(own); };
        });
        Query("QueryMathMakeRotMat33fFromVec3f", n => { var own = new AIMatrix33(); var v = n.V("Vector"); var o = n.OP("Mat33F"); return () => { own.Set(AIMatrix33.FromAngles(v.V)); o.Point(own); }; });
        Query("QueryMathMakeRotFromForward", n => { var own = new AIMatrix33(); var v = n.V("Vector"); var o = n.OP("Mat33F"); return () => { own.Set(AIMatrix33.Identity.TurnedTo(v.V.Normalized().Direction)); o.Point(own); }; });
        Query("QueryMathMakeVectorRotationToMat33f", n => { var own = new AIMatrix33(); var a = n.V("FromVector"); var b = n.V("ToVector"); var o = n.OP("Mat33F"); return () => { own.Set(AIMatrix33.From(Quat.Between(a.V, b.V, out _))); o.Point(own); }; });
        Query("QueryMathMakeQuatfRotatesVectorLimitedWithAngle", n =>
        {
            var own = new AIValue<Quaternion>(default); var a = n.V("FromVector"); var b = n.V("ToVector"); var most = n.F("LimitAngle"); var o = n.OP("Quatf"); return () => { var q = Quat.Between(most.F, a.V, b.V); own.Value = new(q.X, q.Y, q.Z, q.W); o.Point(own); };
        });
        Query("QueryMathRotateQuatfAndVector3f", n =>
        {
            var p = n.P("Quatf"); var v = n.V("Vector"); var o = n.OV("Vector"); return () => o.Set(p.Pointer is AIValue<Quaternion> { Value: var q } ? new Quat(q.X, q.Y, q.Z, q.W).Rotate(v.V) : v.V);
        });
        Query("QueryMathMakeMat34fFromUpFront", n =>
        {
            var own = new AIMatrix34(); var front = n.V("Front"); var up = n.V("Up"); var at = n.V("Pos"); var o = n.OP("Mat34F");
            return () =>
            {
                Vec u = up.V, f = front.V; var (x, l) = new Vec(u.Y * f.Z - u.Z * f.Y, u.Z * f.X - f.Z * u.X, f.Y * u.X - u.Y * f.X).NormalizedZ(); if (!(l != 0f)) { o.Point(AIMatrix34.Identity); n.Fail(); return; }
                own.Set(AIMatrix34.Of(AIMatrix33.Of(x.X, u.X, x.Y * u.Z - x.Z * u.Y, x.Y, u.Y, x.Z * u.X - x.X * u.Z, x.Z, u.Z, x.X * u.Y - x.Y * u.X), at.V)); o.Point(own); n.Succeed();
            };
        });
        Query("QueryMathCalcRotTowardTarget", n =>
        {
            var own = new AIMatrix33(); var actors = new AIMatrix33(k => Number(n.Place, k)); var from = n.V("FromPos"); var to = n.V("TargetPos"); var up = n.V("UpVec"); var o = n.OP("Rotation");
            return () =>
            {
                var (d, l) = (to.V - from.V).Normalized(); Vec u = up.V; o.Point(actors); if (l < Eps) return;
                var (s, k) = new Vec(u.Y * d.Z - u.Z * d.Y, u.Z * d.X - d.Z * u.X, d.Y * u.X - u.Y * d.X).Normalized(); if (k < Eps) return; (u, k) = u.Normalized(); if (k < Eps) return;
                own.Set(AIMatrix33.Of(s.X, u.X, s.Y * u.Z - s.Z * u.Y, s.Y, u.Y, s.Z * u.X - u.Z * s.X, s.Z, u.Z, u.Y * s.X - s.Y * u.X)); o.Point(own);
            };
        });
        Query("QueryMathMulMat33fMat33fToMat33f", n => { var own = new AIMatrix33(); var a = n.P("Mat33F_a"); var b = n.P("Mat33F_b"); var o = n.OP("Mat33F"); return () => { if (a.M33 is not { } x || b.M33 is not { } y) return; own.Set(x * y); o.Point(own); }; });
        Query("QueryMathMulMat34fMat34fToMat34f", n => { var own = new AIMatrix34(); var a = n.P("Mat34f_A"); var b = n.P("Mat34f_B"); var o = n.OP("Mat34F"); return () => { if (a.M34 is not { } x || b.M34 is not { } y) return; own.Set(x * y); o.Point(own); }; });
        Query("QueryMathMulMat34fMat33fToMat34f", n => { var own = new AIMatrix34(); var a = n.P("Mat34F"); var b = n.P("Mat33F"); var o = n.OP("Mat34F"); return () => { if (a.M34 is not { } x || b.M33 is not { } y) return; own.Set(x * y); o.Point(own); }; });
        Query("QueryMathInverseMat34f", n => { var own = new AIMatrix34(); own.Set(AIMatrix34.Identity); var a = n.P("Mat34F"); var o = n.OP("Mat34F"); return () => { if (a.M34?.Inverse() is { } m) own.Set(m); o.Point(own); }; });
        Query("QueryMathSlerpMatrix33f", n =>
        {
            var own = new AIMatrix33(); var near = n.PF("ArrivedThreshold"); var a = n.P("From"); var b = n.P("To"); var t = n.F("SlerpRate"); var o = n.OP("Result"); var there = n.OB("IsArrived");
            return () => { if (a.M33 is not { } x || b.M33 is not { } y) return; own.Set(AIMatrix33.Slerp(t.F, x, y)); o.Point(own); there.Set(AIMatrix33.IsWithin(near.F, own, y)); };
        });
        Query("QueryMathSlerpMatrix34f", n =>
        {
            var own = new AIMatrix34(); var near = n.PF("ArrivedThreshold"); var timed = n.PB("IsVFR"); var a = n.P("From"); var b = n.P("To"); var t = n.F("SlerpRate"); var o = n.OP("Result"); var there = n.OB("IsArrived");
            return () => { if (a.M34 is not { } x || b.M34 is not { } y) return; own.Set(AIMatrix34.Slerp(timed.Bool ? n.Rate(t.F) : t.F, x, y)); bool ok = AIMatrix34.IsWithin(near.F, own, y); if (ok) own.Set(y); o.Point(own); there.Set(ok); };
        });
        Query("QueryMathCalcDiffRotation", n =>
        {
            var a = n.P("rotA"); var b = n.P("rotB"); var o = n.OF("rad");
            return () =>
            {
                if (a.M33 is not { } p || b.M33 is not { } q) return; Real ax = p.At(2), az = p.At(8), bx = q.At(2), bz = q.At(8), x = bz * 0f - az * 0f, y = az * bx - ax * bz, z = ax * 0f - bx * 0f;
                o.Set(Real.Atan2(Real.Sqrt(z * z + x * x + y * y), ax * bx + 0f + az * bz));
            };
        });
        Query("QueryMathCalcNearestLocalAxisAlinedVec", n =>
        {
            var isLocal = n.PB("IsInputVecLocal"); var toLocal = n.PB("EnableOutputVecChangeToLocal"); var v = n.V("TargetVector"); var p = n.P("Rotation"); var o = n.OV("AxisAlinedVecLocal");
            return () =>
            {
                var m = p.M33; if (m == null && !(isLocal.Bool && toLocal.Bool)) return; var (axis, x) = NearestAxis(v.V, m, isLocal.Bool); Real s = (axis == 0 ? x.X : axis == 1 ? x.Y : x.Z) >= 0f ? 1f : -1f, z = s * 0f;
                Vec a = axis == 0 ? new(s, z, z) : axis == 1 ? new(z, s, z) : new(z, z, s); o.Set(toLocal.Bool ? a : m! * a);
            };
        });
        Query("QueryMathCalcNearestLocalAxisIndex", n =>
        {
            var isLocal = n.PB("IsInputVecLocal"); var v = n.V("SrcVector"); var p = n.P("Rotation"); var o = n.OI("AxisIndex");
            return () => { if (p.M33 == null && !isLocal.Bool) return; var (axis, x) = NearestAxis(v.V, p.M33, isLocal.Bool); o.Set(2 * axis + ((axis == 0 ? x.X : axis == 1 ? x.Y : x.Z) < 0f ? 0 : 1)); };
        });
        Query("QueryMathCalcNearestDirectionTypeFromVector", n =>
        {
            var p = n.P("BaseMtx"); var v = n.V("SrcVecXZWorld"); var o = n.OI("DirectionType");
            return () =>
            {
                Vec x = v.V; if (p.M33 is { } m) { if (m.Inverse() is not { } i) return; x = i * x; } Real a = Real.Round(Real.Atan2(x.X, x.Z) + BitConverter.UInt32BitsToSingle(0x3f490fdb)) / Real.HalfPi; int k = (int)(float)Real.Floor(a); if ((uint)k > 2) k = 3; o.Set(k);
            };
        });
        Query("QueryMathCalcSpecifiedPointFromPosAndRot", n =>
        {
            var p = n.P("BaseMatrix"); var length = n.F("Distance"); var angle = n.F("Angle"); var o = n.OV("ResultPosition"); return () => { var m = p.M34 ?? AIMatrix34.Identity; o.Set(PointInFront(m, length.F, angle.F)); };
        });
        Query("QueryMathCalcRandomPointFromBasePosAndRot", n =>
        {
            var at = n.V("BasePos"); var p = n.P("BasePosAndRot"); var min = n.F("MinDistance"); var max = n.F("MaxDistance"); var angle = n.F("Angle"); var o = n.OV("ResultPosition");
            return () =>
            {
                var m = p.M34 ?? AIMatrix34.Of(AIMatrix33.Identity, at.V); Real l = min.F; if (l < max.F) l = AI.Values.Between(n.Random, l, max.F); Real a = angle.F, turn = -a; if (turn <= a) turn = (a + a) * (Real)n.Random.GetF32() - a; o.Set(PointInFront(m, l, turn));
            };
        });
    }

    private static int Divide(int a, int b) => b == 0 ? 0 : b == -1 ? unchecked(-a) : a / b;
    private static Vec Toward(Vec a, Vec b, Real t) => new(a.X + t * (b.X - a.X), a.Y + t * (b.Y - a.Y), a.Z + t * (b.Z - a.Z));
    private static Vec PointInFront(AIMatrix34 m, Real length, Real degrees)
    {
        Vec front = new(m.At(2), m.At(6), m.At(10)), d = AIMatrix33.FromAngles(new(0f, degrees * Real.ToRadians, 0f)) * front; return new(m.At(3) + length * d.X, m.At(7) + length * d.Y, m.At(11) + length * d.Z);
    }

    // a place in a box that has a smaller box cut out of its middle: first one of the eight parts, by their size
    private static Vec? RandomInBox(ValueNode n, Vec area, Vec hole)
    {
        if (area.X == 0f && area.Y == 0f && area.Z == 0f) return null; Real R() => n.Random.GetF32(); Vec a = area * 0.5f;
        if (hole.X == 0f && hole.Y == 0f && hole.Z == 0f) { Real Any(Real h) => -h <= h ? (h + h) * R() - h : -h; Real x0 = Any(a.X), y0 = Any(a.Y); return new(x0, y0, Any(a.Z)); }
        Vec h = hole * 0.5f; if (a.X < h.X && a.Y < h.Y && a.Z < h.Z) return null;
        Real dx, dy = a.Y - h.Y, dz = a.Z - h.Z, r = R(), all = a.X * a.Y * a.Z - h.X * h.Y * h.Z, sum = a.X * a.Y * dz / all + 0f, x = 0f, y, z; bool ox = false, oy, oz;
        if (r < sum) (oy, oz) = (false, true);
        else if (r < (sum = a.Z * a.X * dy / all + sum)) (oy, oz) = (true, false);
        else if (r < (sum = a.X * dy * dz / all + sum)) (oy, oz) = (true, true);
        else
        {
            dx = a.X - h.X; ox = true;
            if (r < (sum = a.Z * dx * a.Y / all + sum)) (oy, oz) = (false, false);
            else if (r < (sum = dx * a.Y * dz / all + sum)) (oy, oz) = (false, true);
            else if (r < (sum = a.Z * dx * dy / all + sum)) (oy, oz) = (true, false);
            else if (!(r < dx * dy * dz / all + sum)) (ox, oy, oz) = (false, false, false);
            else (oy, oz) = (true, true);
        }
        if (ox) x = h.X <= a.X ? h.X + (a.X - h.X) * R() : h.X; else if (0f <= a.X) x = a.X * R() + 0f;
        x *= Flip(n.Random.GetU32());
        y = Along(oy, a.Y, h.Y, dy); y *= Flip(n.Random.GetU32()); z = Along(oz, a.Z, h.Z, dz); z *= Flip(n.Random.GetU32()); return new(x, y, z);
        Real Along(bool outer, Real size, Real inner, Real d) => outer ? inner <= size ? d * R() + inner : inner : size >= 0f ? 0f + size * R() : 0f;
    }
}
