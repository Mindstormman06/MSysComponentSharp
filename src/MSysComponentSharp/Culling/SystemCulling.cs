using System.Numerics;
using MSysROMSharp.Banc;

namespace MSysComponentSharp.Culling;

/// <summary>What is hidden at the place that the player is in: +0x30 of the settings of the SystemCullingMgr. The names say what the SystemCullingMgr or those that ask it do with a bit.</summary>
[Flags]
public enum PlaceCullingBits : uint
{
    /// <summary>Only what is in the box is there.</summary>
    OnlyInBox = 1,
    /// <summary>Only what is in the cylinder is there.</summary>
    OnlyInCylinder = 1 << 1,
    /// <summary>What is in the cylinder is not there.</summary>
    NotInCylinder = 1 << 2,
    /// <summary>What is in the box is not there.</summary>
    NotInBox = 1 << 3,
    /// <summary>The map does not show the sky islands (<c>MapWorld</c>).</summary>
    HidesSkies = 1 << 4,
    NoTerrain = 1 << 5, NoForest = 1 << 6,
    /// <summary>+0xdc of the module of the forests.</summary>
    NoForestDC = 1 << 7,
    NoAutoPlacement = 1 << 8, NoAutoPlacementNow = 1 << 9,
    /// <summary>The actor of the map with the key 0x4136df701b7a005d is left alone.</summary>
    KeepsActor4136 = 1 << 10,
    ShortRanges = 1 << 11, HidesPartners = 1 << 12,
    /// <summary>What is lower than <see cref="SystemCulling.Low"/> is not there.</summary>
    NotBelow = 1 << 13,
    /// <summary>What is higher than <see cref="SystemCulling.Low"/> is not there.</summary>
    NotAbove = 1 << 14,
    /// <summary>What is lower than <see cref="SystemCulling.Low"/> and has a smaller Z than <see cref="SystemCulling.Edge"/> is not there.</summary>
    NotBelowBehind = 1 << 15,
    /// <summary>The caves do not hide what is outside of them: <see cref="AreaCulling.IsCaveOff"/>.</summary>
    NoCaves = 1 << 16, NoSky = 1 << 17, NoCloth = 1 << 18, NoCaves138B = 1 << 19, Swarm5 = 1 << 20, NoGrass = 1 << 21, Bit22 = 1 << 22,
    /// <summary>Nine actors of the maps are not there.</summary>
    HidesList1 = 1 << 23,
    /// <summary>Five actors of the maps are not there.</summary>
    HidesList2 = 1 << 24,
    Graphics25 = 1 << 25, HalfDetail = 1 << 26, Graphics27 = 1 << 27,
}

/// <summary>+0x18 of the SystemCullingMgr.</summary>
[Flags]
public enum SystemCullingState : ushort
{
    Swarm0 = 1, Swarm2 = 1 << 1, Swarm3 = 1 << 2, Swarm5ByStory = 1 << 3, Swarm5ByPlace = 1 << 4, Graphics27 = 1 << 5,
    /// <summary>Everything stays: while a map is loaded at once.</summary>
    Off = 1 << 6,
    /// <summary>The swarms of the miasma are hidden.</summary>
    SwarmsHidden = 1 << 7,
    /// <summary>Asked for by a step of the game's sequence (0x710296cdd4).</summary>
    SwarmsHiddenByOrder = 1 << 8,
    /// <summary>The player is deep in a cave.</summary>
    DeepInCave = 1 << 9,
    /// <summary>The two swarms are hidden that <see cref="ActorCulling.HidesSwarm"/> knows, whatever else counts.</summary>
    Swarm5 = 1 << 10,
    Bit11 = 1 << 11,
}

/// <summary>What the game remembers, as the SystemCullingMgr asks for it. Null: there is no such value.</summary>
public interface IStoryValues { bool? GetBool(uint hash); bool? GetBoolExp(uint hash); uint? GetEnum(uint hash); }

/// <summary>The manager of the miasma's swarms, as far as the SystemCullingMgr knows it.</summary>
public interface IMiasmaSwarms
{
    /// <summary>+0x7880.</summary>
    int Mode { set; }
    /// <summary>+0x7884.</summary>
    float Value { get; }
    /// <summary>+0x7888: a swarm takes part in the fight of the desert.</summary>
    bool IsInBossBattle { get; }
    /// <summary>+0x1224, bit 3.</summary>
    bool IsHidden { get; }
}

/// <summary>What the SystemCullingMgr tells others each frame. Those that belong to other libraries read it from here.</summary>
public sealed class SystemCullingOrders
{
    /// <summary>Bit 0 of +0x2c4 of the terrain, and +0x1475 of the module of the caves.</summary>
    public bool ShowsTerrain { get; internal set; } = true;
    /// <summary>+0x138b and +0x138c of the module of the caves.</summary>
    public bool Caves138B { get; internal set; } = true;
    /// <summary>+0xdb of the module of the forests.</summary>
    public bool ShowsForest { get; internal set; } = true;
    /// <summary>+0xdc of the module of the forests: set after <see cref="ShowsForest"/>, from another bit.</summary>
    public bool ForestDC { get; internal set; } = true;
    /// <summary>The grass may go, once each of its scenes agrees.</summary>
    public bool StopsGrass { get; internal set; }
    /// <summary>Bit 1 of +0x1028 of the module of the physics. Only changes when <see cref="SystemCullingState.Swarm0"/> does.</summary>
    public bool Physics1028 { get; internal set; }
    /// <summary>+0x1a, bit 1, of the AutoPlacementMgr: it is off, and what it has placed is deleted.</summary>
    public bool StopsAutoPlacement { get; internal set; }
    /// <summary>What the AutoPlacementMgr has placed is deleted once (0x71019536d8).</summary>
    public bool ClearsAutoPlacement { get; internal set; }
    /// <summary>+0x4a of the AutoPlacementMgr, bits 0 and 1.</summary>
    public int AutoPlacement4A { get; internal set; }
    /// <summary>Bit 2 of +0x940 of the WorldMgr; the ChallengeFollowerMgr is told the opposite.</summary>
    public bool HidesSky { get; internal set; }
    /// <summary>+0x8c, +0x90 and +0x94 of the module of the detail.</summary>
    public (int ClothCount, int ClothTurns, float NearScale) Detail { get; internal set; } = (-1, 6, 1);
    /// <summary>Bit 25 of +0xca4 of what the graphics have at +0x128.</summary>
    public bool Graphics25 { get; internal set; }
    /// <summary>Bit 16 of +0x49d0 of the graphics. Only changes when <see cref="SystemCullingState.Graphics27"/> does.</summary>
    public bool Graphics27 { get; internal set; } = true;
}

/// <summary>
/// game::scene::component::SystemCullingMgr: hides actors, terrain, sky and more at places that the exe itself knows, such as in the temples. The places are not in any file; they are numbers in the code.
/// </summary>
public sealed class SystemCulling
{
    private static readonly HashSet<ulong> List1 = [0x8d432758df151371, 0xa68cdb700008a1b5, 0xd994b3861658a6ba, 0xdddf737d2a5f7b0f, 0x2523101c04ea2c9e, 0x30350cbaeaaff8d9, 0x3c860e18b23caf0f, 0x3d6c327ae80d028b, 0x7070f9cc211774c9];
    private static readonly HashSet<ulong> List2 = [0x80966b8073ea88e3, 0x8aba912775cfeef1, 0x985f8e9cdbdd7ff6, 0xd848156ba98522b9, 0x764febda00a99935];
    private const uint Yes = 0xffa8da63; private const float Turn = 0.7853982f;

    private readonly struct Settings { public readonly Matrix34 Matrix; public readonly PlaceCullingBits Bits; public readonly Vector3 At; public Settings(Matrix34 m, uint bits, Vector3 at) { Matrix = m; Bits = (PlaceCullingBits)bits; At = at; } }
    private readonly Settings[] _settings = new Settings[2]; private int _now;

    /// <summary>+0x1a, bit 1: nothing is hidden by place.</summary>
    public bool IsStopped { get; set; }
    /// <summary>+0x1a, bit 2.</summary>
    public bool HidesSwarms { get; set; }
    /// <summary>+0x9d: the settings that the last <see cref="Update"/> saw.</summary>
    internal int Seen { get; private set; }
    public SystemCullingState State { get; set; }
    public PlaceCullingBits Bits => _settings[_now].Bits;
    /// <summary>What the bits speak of: the inverse of a box or cylinder, or with <see cref="PlaceCullingBits.NotBelow"/> and its kin <see cref="Low"/> and <see cref="Edge"/>.</summary>
    public Matrix34 Matrix => _settings[_now].Matrix;
    public float Low => Matrix.M(0, 0);
    public float Edge => Matrix.M(0, 1);
    /// <summary>The place that the settings are for.</summary>
    public Vector3 At => _settings[_now].At;
    public SystemCullingOrders Orders { get; } = new();
    internal int Now => _now;
    private bool IsOff => (State & SystemCullingState.Off) != 0 || IsStopped;

    private static Matrix34 Srt(Vector3 s, float turn, Vector3 t)
    {
        var m = Matrix34.FromRotateTranslate(new(0, turn, 0), t);
        return Matrix34.Make(s.X * m.M(0, 0), s.Y * m.M(0, 1), s.Z * m.M(0, 2), t.X, s.X * m.M(1, 0), s.Y * m.M(1, 1), s.Z * m.M(1, 2), t.Y, s.X * m.M(2, 0), s.Y * m.M(2, 1), s.Z * m.M(2, 2), t.Z);
    }
    private static Matrix34 Inverse(in Matrix34 m) => m.TryInvert(out var r) ? r : default;
    private static Matrix34 Box(float sx, float sy, float sz, float turn, float x, float y, float z) => Inverse(Srt(new(sx, sy, sz), turn, new(x, y, z)));
    /// <summary>Vector3::setMul (0x71006ec2e0).</summary>
    private static Vector3 Mul(in Matrix34 m, Vector3 p)
    {
        float Row(in Matrix34 m, int r) { float a = p.X * m.M(r, 0), b = p.Y * m.M(r, 1), c = p.Z * m.M(r, 2); float s = a + b; s += c; return m.M(r, 3) + s; }
        return new(Row(m, 0), Row(m, 1), Row(m, 2));
    }
    private static bool Half(float v) => v is > -0.5f and < 0.5f;
    private static bool Unit(float v) => v is > 0 and < 1;
    private static bool InBox(Vector3 v) => Half(v.X) && Half(v.Y) && Half(v.Z);
    private static float Squares(float a, float b) { float x = a * a, y = b * b; return x + y; }
    private static float Squares(float a, float b, float c) { float z = c * c; return Squares(a, b) + z; }
    private static bool InRing(Vector3 v) => Squares(v.X, v.Z) < 1;

    // The boxes that are made as the program starts (0x71010c0b78) and the others that never change.
    private static readonly Matrix34 A1 = Box(230, 200, 230, Turn, -3220, 180, 2550), A2 = Box(2000, 1200, 5000, Turn, -3100, 600, 2589.67f), W1 = Box(350, 70, 350, 0, -3831, 95, 2678), W2 = Box(220, 500, 180, Turn, -3851, 135.5f, 2928), W3 = MakeW3();
    private static readonly Matrix34 D1 = Box(93.6f, 46, 93.6f, Turn, -4517.5f, 254, 3611.5f), D2 = Box(330, 300, 300, Turn, -4517.5f, 167.5f, 3611.5f), D3 = Box(105, 55, 39.5f, Turn, -4447, 100, 3540), E1 = Box(110, 110, 110, 0, -260, 458, -1062), S1 = Box(349, 349, 349, Turn, -4515.729f, 227.9f, 3610.89f);
    private static readonly Matrix34[] H = [Box(120, 320, 320, 0, 1350, -577, -2670), Box(220, 320, 150, 0, 1340, -557, -2900), Box(150, 320, 150, 0, 1340, -557, -3022), Box(150, 200, 200, 0, 1220, -557, -2730), Box(160, 120, 160, 0, 1220, -657, -2850)];
    private static readonly Matrix34 HM = Diagonal(20, 20, 20, B(0x44b5c333), B(0xc4390666), B(0xc546699a)), J = Diagonal(350, 750, 350, -2870, 1330, -3010), K = Diagonal(800, 800, 800, 3380, 0, -730);
    private static float B(uint bits) => BitConverter.UInt32BitsToSingle(bits);
    private static Matrix34 Diagonal(float x, float y, float z, float tx, float ty, float tz) => Inverse(Matrix34.Make(x, 0, 0, tx, 0, y, 0, ty, 0, 0, z, tz));
    /// <summary>0x710108e308.</summary>
    private static Matrix34 MakeW3()
    {
        var r = Matrix34.FromRotateTranslate(new(0, Turn, 0), default); float s = B(0x3b23d70a), t = B(0x3c088889);
        float T(int c) { float a = r.M(0, c) * 3835, b = r.M(1, c) * 200, d = r.M(2, c) * 2915; a -= b; return a - d; }
        return Matrix34.Make(s * r.M(0, 0), s * r.M(1, 0), s * r.M(2, 0), s * T(0), t * r.M(0, 1), t * r.M(1, 1), t * r.M(2, 1), t * T(1), s * r.M(0, 2), s * r.M(1, 2), s * r.M(2, 2), s * T(2));
    }

    /// <summary>isCulled (0x71013f21fc): the actor of a map with this key is not there at this place.</summary>
    public bool IsCulled(Vector3 at, ulong hash)
    {
        ref readonly var s = ref _settings[_now]; bool Is(PlaceCullingBits b) => (_settings[_now].Bits & b) != 0;
        if (Is(PlaceCullingBits.HidesList1) && List1.Contains(hash) || Is(PlaceCullingBits.HidesList2) && List2.Contains(hash)) return true;
        if (Is(PlaceCullingBits.NotBelow)) return at.Y < Low;
        if (Is(PlaceCullingBits.NotAbove)) return Low < at.Y;
        if (Is(PlaceCullingBits.NotBelowBehind)) return at.Y < Low && at.Z < Edge;
        if (Is(PlaceCullingBits.OnlyInCylinder)) { var v = Mul(s.Matrix, at); return !(InRing(v) && Unit(v.Y)); }
        if (Is(PlaceCullingBits.NotInCylinder)) { var v = Mul(s.Matrix, at); return InRing(v) && Unit(v.Y); }
        bool In(in Matrix34 m) { var v = Mul(m, at); return MathF.Abs(v.X) <= 0.5f && MathF.Abs(v.Y) <= 0.5f && MathF.Abs(v.Z) <= 0.5f; }
        return Is(PlaceCullingBits.OnlyInBox) ? !In(s.Matrix) : Is(PlaceCullingBits.NotInBox) && In(s.Matrix);
    }

    /// <summary>updateCullingConfig (0x710108c894): settings for where the player is, as a new search for actors begins.</summary>
    public void UpdateSettings(Vector3 p, IStoryValues story, IMiasmaSwarms? swarms)
    {
        int next = 1 - _now; if (IsOff) { _settings[next] = new(_settings[next].Matrix, 0, _settings[next].At); _now = next; return; }
        var m = _settings[next].Matrix; float x = p.X, y = p.Y, z = p.Z; uint b = 0;
        bool Has(uint h) => story.GetBoolExp(h) == true; bool HasNot(uint h) => story.GetBoolExp(h) == false; bool Is(uint h, uint v) => story.GetEnum(h) == v; static float L(float v, float a, float t) { float r = v * a; return r + t; }

        if (HasNot(0x06675b10) && Squares(L(x, 0.006666667f, -19.6f), L(z, 0.006666667f, -23.266666f)) < 1 && Unit(L(y, 0.02f, -1.8f))) b = 0x100100;
        if (Has(0xae51bba7)) { var v = Mul(A1, p); if (InRing(v) && Half(v.Y)) { m = A2; b |= 0x911; } }
        float xk = x * 0.003535534f, zk = z * 0.003535534f, across = xk - zk + 23.967384f, along = xk + zk + 3.263298f;
        if (Has(0xc10ec66a)) { m = W3; b |= 0x800911; }
        else if (Half(across))
        {
            float a = x * 0.004419417f, c = z * 0.004419417f;
            if (Half(L(y, 0.04761905f, -6.452381f)) && Half(a + c + 4.0791216f))
            {
                if (HasNot(0x5f8eca3b)) { m = W2; b |= 0x151; }
                else if (InBox(Mul(Local, p))) { m = W1; b |= 0x148; }
                else b |= 0x140;
            }
            else if (Half(L(y, 0.0055555557f, -1.3111111f)) && Half(along)) { m = W1; b |= 0x800008; }
        }
        if (Half(across) && Half(along) && Half(L(y, 0.0055555557f, -1.1111112f))) b |= 0x10000;
        if (Squares(L(x, 0.003030303f, 0.76969695f), L(z, 0.003030303f, 2.8181818f)) < 1 && Unit(y * 0.002222222f)) b |= 0x10000;
        if (Has(0xd2a685e4) && y - 435 is >= 0 and < 55 && Squares(x + 260, z + 1062) < 2500) { m = E1; b |= 0x141; }
        if (Has(0x35026f0a))
        {
            if (IsInDesertTemple(p, out bool deep))
            {
                bool top = InBox(Mul(D1, p)); if (!(top && Has(0xcbc9b667))) { m = D2; b |= 0x11; }
                b |= IsDesertBossBattle(story, swarms, top) ? 0x1020140u : 0x20140u;
            }
            if (deep && HasNot(0xcc417831)) b |= 0x20000;
        }
        if (Is(0xeea87aec, 0x24cfd08f)) b |= 0x800;
        if (y is > -827 and < -327 && Squares(1328.64f - x, -2798.159f - z) < 2.5e5f) foreach (var h in H) if (InBox(Mul(h, p))) { m = HM; b |= 0x8600114; break; }
        if (Half(x * 0.00057003356f + z * -0.0015661544f + -5.196062f) && Half(L(y, 0.0031249998f, 1.7718749f)) && Half(x * 0.003614202f + z * 0.0013154622f + -1.1202724f)) b |= 0x80;
        if (Half(L(x, 0.004347826f, -6.869565f)) && Half(L(y, 0.002f, 1.0200001f)) && Half(L(z, 0.00083333335f, 2.375f))) b |= 0x2000000;
        if (HasNot(0x0cd97b8e))
        {
            float h = L(y, 0.0016666667f, -2.4666667f), r; if (h >= 0.4f) { r = (h + -0.4f) * -60; r /= 0.6f; r += 230; } else { r = h * 60; r /= 0.4f; r += 170; } r /= 230;
            if (Squares(L(x, 0.0043478264f, 12.478262f), L(z, 0.0043478264f, 13.086957f)) < r * r && Unit(h)) { m = J; b |= 0x172; }
        }
        if (Squares(L(x, 0.005f, -16.9f), L(z, 0.005f, 3.6499999f)) < 1 && Unit(L(y, 0.005f, -8.9f))) b |= 0x100;
        if (Is(0x16c8291d, 0x576277fa) && Squares(L(x, 0.016666668f, -56.166668f), L(z, 0.016666668f, 12.166667f)) < 1 && Unit(L(y, 0.025f, -45.75f))) { m = K; b |= 4; }
        float wind = Squares(x + 254, y - 157, z + 98); if (wind <= 19600) b |= wind <= 4900 ? 0x1900u : 0x1000u;
        if (Squares(x + 255, z + 150) <= 400 && y is > 124.4f and < 250) { m = WithEdges(m, 114, -200); b |= (story.GetBoolExp(0x0d42e084) ?? true) || !Has(0x5489421a) ? 0x8000u : 0x4048000u; }
        if (Squares(z + 495, y - 250, x - 3315) <= 16900 || Squares(z - 1000, y - 230, x - 1820) <= 14400) b |= 0x900;
        if ((Squares(z + 734, x + 252) < 1.6e5f && y < -2100 || Has(0x32a14f9a) && story.GetBool(0x29e0a2f2) != true) && y < -1380) { m = WithLow(m, -1380); b |= 0x4040; }
        if (Squares(x + 2535.1f, z - 628.8f) <= 16900 && y is >= 250 and <= 400) b |= 0x200;
        b = b & 0xff00000 | b & 0x7fbff | (y > 100 ? 1u << 19 : 0);
        if (story.GetBool(0x924997c1) == true && Has(0x35026f0a)) { var v = Mul(S1, p); if (!(MathF.Abs(v.X) <= 0.5f && MathF.Abs(v.Y) <= 0.5f && MathF.Abs(v.Z) <= 0.5f)) b |= 0x400; }
        if (new uint[] { 0xefee5400, 0x44ee974f, 0x4fc6f080, 0xcf8f7ff4, 0x9018a86f, 0x5c74e434, 0xa8279e61 }.Any(h => Is(h, Yes))) b |= 0x800;
        _settings[next] = new(m, b, p); _now = next;
    }
    private static readonly Matrix34 Local = Inverse(Matrix34.Make(B(0x427e8ef6), 0, B(0x42e24630), -3891, 0, 180, 0, 135.5f, B(0xc27e8ef6), 0, B(0x42e24630), 2968));
    private static Matrix34 WithEdges(in Matrix34 m, float a, float b) => Matrix34.Make(a, b, m.M(0, 2), m.M(0, 3), m.M(1, 0), m.M(1, 1), m.M(1, 2), m.M(1, 3), m.M(2, 0), m.M(2, 1), m.M(2, 2), m.M(2, 3));
    private static Matrix34 WithLow(in Matrix34 m, float a) => WithEdges(m, a, m.M(0, 1));

    /// <summary>game::scene::IsDungeonBossGerudoBattle (0x710198b8d0).</summary>
    private static bool IsDesertBossBattle(IStoryValues story, IMiasmaSwarms? swarms, bool top) => story.GetBool(0xac7fb697) == true && story.GetBoolExp(0xcbc9b667) == false && top && swarms?.IsInBossBattle == true;

    // The table at 0x7103823e18: how wide each floor is and how far from the middle; and from where to where it goes.
    private static readonly (float Low, Matrix34 Box)[] Floors = MakeFloors();
    private static (float, Matrix34)[] MakeFloors()
    {
        (float Size, float X, float Z, float Low)[] f = [(93.6f, 0, 0, 250.72f), (134, 0, 0, 197.868f), (218.52f, 0, 0, 185.02f), (261, 0, 0, 155.236f), (222.102f, -44.82f, 0, 142.826f), (223.2f, -52.92f, 15.3f, 58)]; float top = 277; var r = new (float, Matrix34)[6];
        for (int i = 0; i < 6; top = f[i++].Low) { float high = top - f[i].Low, half = high * 0.5f; r[i] = (f[i].Low, Box(f[i].Size, high, f[i].Size, Turn, f[i].X + -4517.5f, top - half, f[i].Z + 3611.5f)); }
        return r;
    }
    /// <summary>0x710108e41c. <paramref name="deep"/>: in the hall at its foot.</summary>
    private static bool IsInDesertTemple(Vector3 p, out bool deep)
    {
        deep = false; if (!(Squares(p.X + 4517.5f, p.Z - 3611.5f) <= 90000 && p.Y <= 277)) return false;
        var v = Mul(D3, p); deep = Half(v.X) && Unit(v.Y) && Half(v.Z);
        foreach (var (low, box) in Floors) if (p.Y >= low) { v = Mul(box, p); return MathF.Abs(v.X) < 0.5f && MathF.Abs(v.Z) < 0.5f; }
        return false;
    }

    /// <summary>What the two far searches of the map ask besides <see cref="IsCulled"/> (0x71011fcffc): what is at <paramref name="at"/> cannot be seen from the place of the settings.</summary>
    public bool IsApart(Vector3 at)
    {
        var p = At; static bool In(in Matrix34 m, Vector3 v) { v = Mul(m, v); return InBox(v); }
        if (Squares(at.X + 255, at.Z + 150) < 1600 && at.Y is > 94.4f and < 280) return p.Y < 114 && p.Z < -200;
        if (p.X is >= -4006 and <= -3656 && p.Y is >= 60 and <= 130 && p.Z is >= 2503 and <= 2853) return !(at.X is >= -4006 and <= -3656 && at.Y is >= 60 and <= 130 && at.Z is >= 2503 and <= 2853);
        if (In(P1, at)) return !In(P2, p);
        if (In(P3, at)) return !In(P4, p);
        static float Far(Vector3 a) { float x = MathF.Abs(-4570.42f - a.X), z = MathF.Abs(3626.8f - a.Z); return x + z; }
        if (at.Y is > 58 and < 142.826f && Far(at) is > 157.82628f and < 187.82628f && Far(p) > 217.82628f) return true;
        if (!(at.Y is > 1380 and < 2180 && Squares(at.X + 2870, at.Z + 3010) < 52900)) return false;
        return !(p.Y is > 1380 and < 2180) || Squares(p.X + 2870, p.Z + 3010) >= 52900;
    }
    private static readonly Matrix34 P1 = Box(230, 51, 190, Turn, -3851, 135.5f, 2928), P2 = Box(220, 500, 180, Turn, -3851, 135.5f, 2928), P3 = Box(280, 250, 280, Turn, -3220, 180, 2550), P4 = Box(2000, 1200, 5000, Turn, -3100, 600, 2589.67f);

    /// <summary>0x71013f2588: the place is at one of three that the exe knows.</summary>
    public static bool IsAtOneOfThree(Vector3 p) => Squares(-254 - p.X, 157 - p.Y, -98 - p.Z) < 14400 || Squares(3315 - p.X, 250 - p.Y, -495 - p.Z) < 25600 || Squares(1820 - p.X, 230 - p.Y, 1000 - p.Z) < 22500;

    /// <summary>reset (0x7101161c48): the state but <see cref="SystemCullingState.Off"/> goes, and so do the bits.</summary>
    public void Reset(IMiasmaSwarms? swarms)
    {
        for (int i = 0; i < 2; i++) _settings[i] = new(_settings[i].Matrix, 0, _settings[i].At);
        State &= SystemCullingState.Off; swarms?.Mode = 1; Orders.Physics1028 = false; if (!Orders.Graphics27) State |= SystemCullingState.Graphics27;
    }

    /// <summary>update (0x7100875978): once a frame. <paramref name="areas"/> knows where the player is.</summary>
    /// <param name="eventName">The event that runs, or "".</param>
    /// <returns>Whether the actor of the map with the key 0x4136df701b7a005d is to be told <see cref="PlaceCullingBits.KeepsActor4136"/>, and what.</returns>
    public bool? Update(IStoryValues story, AreaCulling? areas, IMiasmaSwarms? swarms, string eventName)
    {
        var b = Bits; var o = Orders; bool Is(PlaceCullingBits f) => (b & f) != 0; bool On(SystemCullingState f) => (State & f) != 0; void Put(SystemCullingState f, bool on) => State = on ? State | f : State & ~f;
        Put(SystemCullingState.Bit11, Is(PlaceCullingBits.Bit22)); o.ShowsTerrain = !Is(PlaceCullingBits.NoTerrain); o.ShowsForest = !Is(PlaceCullingBits.NoForest); o.ForestDC = !Is(PlaceCullingBits.NoForestDC); o.StopsGrass = Is(PlaceCullingBits.NoGrass); o.Caves138B = !Is(PlaceCullingBits.NoCaves138B);
        bool? told = story.GetBool(0x924997c1) == true && Seen != _now ? !Is(PlaceCullingBits.KeepsActor4136) : null;
        areas?.IsCaveOff = Is(PlaceCullingBits.NoCaves); Put(SystemCullingState.DeepInCave, areas is { IsCaveOff: false, HasCave: true, CaveRate: >= 0.9921875f, Player: { Y: < 400 } } && areas.GetEntrance(areas.Cave) < areas.CaveDistance);

        void Swarm(SystemCullingState f, bool on, int mode) { if (on == On(f)) return; Put(f, on); swarms?.Mode = on ? mode : 1; if (f == SystemCullingState.Swarm0) o.Physics1028 = on; }
        bool Has(uint h) => story.GetBoolExp(h) == true;
        Swarm(SystemCullingState.Swarm0, story.GetBool(0xf31a08f8) == true && !Has(0x47797fa0), 0); Swarm(SystemCullingState.Swarm2, Has(0xae51bba7), 2); Swarm(SystemCullingState.Swarm3, Has(0xc10ec66a), 3);
        Swarm(SystemCullingState.Swarm5ByStory, (areas is { } a ? a.Player : Vector3.Zero) is { } p && IsInStoryPlace(story, p), 5); Swarm(SystemCullingState.Swarm5ByPlace, Is(PlaceCullingBits.Swarm5), 5);
        bool five = On(SystemCullingState.Swarm5ByStory) || Is(PlaceCullingBits.Swarm5);

        o.StopsAutoPlacement = Is(PlaceCullingBits.NoAutoPlacement) || five; o.ClearsAutoPlacement = Is(PlaceCullingBits.NoAutoPlacementNow) && (o.AutoPlacement4A & 1) == 0; bool now = Is(PlaceCullingBits.NoAutoPlacementNow);
        if (swarms != null) o.AutoPlacement4A = IsOff ? now ? 1 : 0 : (now || swarms.Value >= 5 ? 1 : 0) | (swarms.Value >= 10 ? 2 : 0);
        Put(SystemCullingState.Swarm5, five); if (IsOff) Put(SystemCullingState.SwarmsHidden, false); else if (swarms != null) Put(SystemCullingState.SwarmsHidden, swarms.IsHidden || HidesSwarms || On(SystemCullingState.SwarmsHiddenByOrder));
        o.HidesSky = Is(PlaceCullingBits.NoSky) && eventName is not ("DmT_GE_StoneMind" or "Dm_GE_0026"); o.Detail = (Is(PlaceCullingBits.NoCloth) ? 0 : -1, Is(PlaceCullingBits.NoCloth) ? 0 : 6, Is(PlaceCullingBits.HalfDetail) ? 0.5f : 1);
        o.Graphics25 = Is(PlaceCullingBits.Graphics25); if (Is(PlaceCullingBits.Graphics27) != On(SystemCullingState.Graphics27)) { o.Graphics27 = !Is(PlaceCullingBits.Graphics27); Put(SystemCullingState.Graphics27, Is(PlaceCullingBits.Graphics27)); }
        Seen = _now; return told;
    }

    /// <summary>The five places of the story in update: only the first whose part of the story runs counts.</summary>
    private static bool IsInStoryPlace(IStoryValues story, Vector3 p)
    {
        bool Runs(uint on, uint done) => story.GetBoolExp(on) == true && story.GetBool(done) == false; bool Has(uint h) => story.GetBoolExp(h) == true; bool At(float x, float z, float squared, float low, float high) => Squares(p.Z - z, p.X - x) < squared && low <= p.Y && p.Y <= high;
        if (Runs(0xbbe2bfc1, 0xc03a9e1e)) return At(-435, 610, 22500, 120, 220);
        if (Runs(0x0aa99052, 0x219c95e9)) return At(2258, 1808, 22500, 100, 200);
        if (Runs(0x4fdb1c3a, 0x77540afa)) return At(2421, -2963, 10000, 500, 600);
        if (Runs(0x78b2e96a, 0xbce26e25)) return At(3003, -1174, 22500, 350, 450);
        if ((story.GetBool(0xf8372a80) == true && story.GetBoolExp(0x261d0bb9) == false || Has(0xb3aad7cb)) && story.GetBool(0x72a87828) == false) return At(-60, 3465, 16900, 100, 200);
        return (Has(0x4abf8482) && story.GetBoolExp(0xf39da6c3) == false || Has(0x66972980)) && story.GetBool(0xc628b696) == false && At(-1820, -2240, 10000, 340, 440);
    }
}
