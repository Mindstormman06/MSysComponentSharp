using System.Numerics;
using MSysEngineSharp.Actors;
using MSysEngineSharp.Game.Actors;
using MSysComponentSharp.LevelOfDetail;
using MSysROMSharp.Hashing;

namespace MSysComponentSharp.Culling;

/// <summary>The number of a cave, from the physics of the world.</summary>
public readonly record struct CaveId(int A, int B) { /// <summary>The key that the exe looks it up with.</summary>
    internal uint Hash { get { Span<byte> b = stackalloc byte[8]; BitConverter.TryWriteBytes(b, A); BitConverter.TryWriteBytes(b[4..], B); return Murmur3.Hash(b); } } }

/// <summary>What is known of a place and the cave near it.</summary>
/// <param name="Interior">How far in it is (WorldInfo::getInteriorCaveDistance).</param>
/// <param name="Exterior">How far away from the inside it is (getExteriorCaveDistance).</param>
public readonly record struct CavePlace(CaveId Cave, float Interior, float Exterior);

/// <summary>The component WorldInfo of an actor, as far as areas ask it.</summary>
public interface ICavePlaces { /// <summary>Null: it does not know yet, or is not to say.</summary>
    CavePlace? GetCavePlace(); }

/// <summary>vstats::WorldInfoQuery: the physics of the world look a place up while the frame goes on.</summary>
public interface ICaveQuery
{
    /// <summary>+0x8. -2: the answer is there. 0: nothing was asked. More: it is being looked up.</summary>
    int State { get; }
    void Submit(Vector3 at, Vector3 up);
    CavePlace Result { get; }
}

/// <summary>+0x5c0 of an actor: which area and which side of a cave wall it is in.</summary>
public sealed class CulledPlace
{
    /// <summary>+0x0. Null: the actor has no query.</summary>
    public ICaveQuery? Query { get; set; }
    /// <summary>+0x8: the first area that it is in. 0: none.</summary>
    public ulong Area { get; set; }
    /// <summary>+0x10: where it was when this was looked up. NaN: never.</summary>
    public Vector3 Position { get; set; } = new(float.NaN, 0, 0);
    /// <summary>+0x1c: <see cref="AreaCulling.Changes"/> at that time.</summary>
    public int Changes { get; set; }
    /// <summary>+0x2c.</summary>
    public CulledPlaceFlags Flags { get; set; }
}

/// <summary>The bits of a <see cref="CulledPlace"/>.</summary>
[Flags]
public enum CulledPlaceFlags : byte
{
    /// <summary>It is deep enough in a cave not to be seen from outside. And: it is far enough outside.</summary>
    InCave = 1, OutsideCave = 2,
    /// <summary>It never asks for areas, or for caves (the tag DisableCaveCulling).</summary>
    NoAreas = 4, NoCaves = 8,
    /// <summary>It counts as in a cave wherever it is.</summary>
    AlwaysInCave = 16,
    /// <summary>Look now, not when its turn comes.</summary>
    Now = 32,
}

/// <summary>One area of the maps (0x70 bytes, there are two of each: as it is, and with its margins).</summary>
internal struct AreaShape
{
    public LaneMatrix Matrix; public Lanes Center; public float Radius, RadiusSquared;
    /// <summary>Whether the point is in the box: no further from its centre than its corners, and within half of each side.</summary>
    public readonly bool Contains(Lanes p)
    {
        if (!(Lanes.DistanceSquared(p, Center) <= RadiusSquared)) return false; var l = Matrix.Transform(p);
        return MathF.Abs(l.X) <= 0.5f && MathF.Abs(l.Y) <= 0.5f && MathF.Abs(l.Z) <= 0.5f && MathF.Abs(l.W) <= 0.5f;
    }
}

/// <summary>
/// game::scene::AreaCullingMgr: the areas "AreaCulling" of the maps. While the player is not in an area, nothing that is in it is drawn or calculated; and what is deep in a cave is not while the player is outside, and the other way round.
/// </summary>
public sealed class AreaCulling
{
    /// <summary>How many areas there is room for, how many can be shown at once, and how many remember which areas touch them.</summary>
    public const int MaxAreas = 640, MaxActive = 32, MaxNodes = 32, MaxNeighbors = 32;
    /// <summary>How many boxes are compared in a frame.</summary>
    private const int TestsPerFrame = 3;
    private const float FarSquared = 1e6f;

    private sealed class Area
    {
        public AreaShape Plain, Outer; public ulong Hash; public int Map; public short Next; public uint Flag; public bool Connects, IsExp, IsInverse, IsHidden;
    }
    private sealed class Node(int area, int changes) { public readonly int Area = area, Changes = changes; public int Map; public short Next = -1; public readonly List<ulong> Neighbors = []; }

    private readonly Area[] _areas = [.. Enumerable.Range(0, MaxAreas).Select(_ => new Area())];
    private readonly Stack<int> _free = new(Enumerable.Range(0, MaxAreas).Reverse());
    private readonly short[] _heads; private readonly SortedSet<ulong> _active = []; private List<Node> _nodes = []; private readonly Dictionary<uint, float> _entrances = [];

    /// <param name="maps">How many maps there can be at once.</param>
    public AreaCulling(int maps) { _heads = new short[maps]; Array.Fill(_heads, (short)-1); }

    /// <summary>+0x568. Bit 0 comes from the settings of the place. The others: during events as well, and what is hidden then does not calculate either.</summary>
    public bool IsCaveOff { get; set; }
    public bool RunsInEvents { get; set; } public bool StopsInEvents { get; set; }
    /// <summary>+0x508: goes up when an area comes, or is hidden or shown by the game data.</summary>
    public int Changes { get; private set; }
    /// <summary>+0x438: where the player is. Null: there is none.</summary>
    public Vector3? Player { get; set; }
    /// <summary>+0x458 and +0x448: the cave near the player. +0x454: how far outside of it.</summary>
    public bool HasCave { get; set; } public CaveId Cave { get; set; } public float CaveDistance { get; set; }
    /// <summary>+0x450: 0 outside, 1 inside, and what is between while it changes.</summary>
    public float CaveRate { get; set; }
    /// <summary>+0x18: the areas that are shown.</summary>
    public IReadOnlyCollection<ulong> Active => _active;
    /// <summary>How many areas there are at the moment.</summary>
    public int Count => MaxAreas - _free.Count;

    /// <summary>reset (0x7101161c40).</summary>
    public void Reset() => IsCaveOff = RunsInEvents = StopsInEvents = false;
    /// <summary>The CaveParams of the AreaCullingMgrParam: how far in it is dark enough. The first one counts.</summary>
    /// <summary>How many caves have a distance.</summary>
    public int CaveCount => _entrances.Count;
    public void AddCave(CaveId id, float entranceDistance) { if (id.Hash is not 0 and var h) _entrances.TryAdd(h, entranceDistance); }
    internal float GetEntrance(CaveId id) => _entrances.TryGetValue(id.Hash, out float d) ? d : 255;

    /// <summary>In InitPreActorMapData (0x7100770cf0), with loadCullingArea (0x710077623c). False: there is no room for it.</summary>
    public bool Load(PreActor a)
    {
        var it = a.Dynamic; Vector3? Margin(string key)
        {
            if (!it.IsValid || !it.TryGetIterByKey(key, out var m)) return null; float V(int k) => m.TryGetFloatByIndex(k, out float v) ? v : 0; return new(V(0), V(1), V(2));
        }
        return Load(a.Transform, a.Scale, Margin("MarginPositive"), Margin("MarginNegative"), it.IsValid && it.TryGetBoolByKey("IsConnectNeighborArea", out bool c) && c, a.Hash, a.Index, a.PresenceFlag, a.Judge);
    }
    internal bool Load(in Transform at, Vector3 s, Vector3? more, Vector3? less, bool connects, ulong hash, int map, uint flag, PreActorJudge judge)
    {
        if (map < 0 || !_free.TryPop(out int i)) return false; var area = _areas[i];
        float most = s.X > s.Y ? s.X > s.Z ? s.X : s.Z : s.Y > s.Z ? s.Y : s.Z, least = Fz(most * 0.5f) <= 4 ? 4 : Fz(most * 0.5f);
        Vector3 Or(Vector3? v) => v is { } m ? new(m.X <= 0 ? least : m.X, m.Y <= 0 ? least : m.Y, m.Z <= 0 ? least : m.Z) : new(least);
        Shape(at, s, Or(more), Or(less), out area.Plain, out area.Outer); area.Hash = hash; area.Map = map; area.Flag = flag; area.IsHidden = false; area.Connects = connects;
        area.IsExp = (judge & PreActorJudge.IsExp) != 0; area.IsInverse = (judge & PreActorJudge.IsInverse) != 0;
        int k = map < _heads.Length ? map : 0; area.Next = _heads[k]; _heads[k] = (short)i; Changes++; return true;
    }
    internal (AreaShape Plain, AreaShape Outer) Last(int map) { var a = _areas[_heads[map]]; return (a.Plain, a.Outer); }
    /// <summary>For comparisons: the areas that the game data hide, and what the nodes know so far.</summary>
    internal string State() => $"{Changes} {string.Join(',', _active.Select(h => h.ToString("x")))} {string.Concat(_heads.SelectMany(Listed).Select(a => a.IsHidden ? '1' : '0'))} " +
        string.Join(' ', _nodes.Select(n => $"{_areas[n.Area].Hash:x}:{n.Map},{n.Next}:{string.Join(',', n.Neighbors.Select(h => h.ToString("x")))}").Order(StringComparer.Ordinal));
    private IEnumerable<Area> Listed(short head) { for (short i = head; i >= 0; i = _areas[i].Next) yield return _areas[i]; }
    private static float Fz(float v) => MathF.Abs(v) < 1.17549435e-38f ? MathF.CopySign(0, v) : v;
    private static void Shape(in Transform t, Vector3 s, Vector3 more, Vector3 less, out AreaShape plain, out AreaShape outer)
    {
        Lanes c0 = new(t.R00, t.R10, t.R20, 0), c1 = new(t.R01, t.R11, t.R21, 0), c2 = new(t.R02, t.R12, t.R22, 0), up = c1, half = Lanes.From(s), p = Lanes.From(t.Position), mp = Lanes.From(more), mn = Lanes.From(less);
        // the three rows of the way back: where the actor stands is the middle of the floor
        Lanes r0 = c0, r1 = c1, r2 = c2, x = new(r0.X, r1.X, r2.X, 0), y = new(r0.Y, r1.Y, r2.Y, 0), z = new(r0.Z, r1.Z, r2.Z, 0), w = y * -p.Y - x * p.X - z * p.Z - new Lanes(0, s.Y, 0, 0);
        Lanes one = new(1, 1, 1, 0), size = half + half, zero = default;
        LaneMatrix Rows(Lanes last, Lanes by) => new(x * by + zero, y * by + zero, z * by + zero, last * by + zero);
        Lanes center = p + up * s.Y; float Radius2(Lanes h) { h *= h; return Fz(Fz(h.X + h.Y) + h.Z); } float Radius2Plain(Lanes h) { h *= h; return Fz(Fz(h.Y + h.X) + h.Z); }
        plain = new() { Matrix = Rows(w, Over(one, size)), Center = center, RadiusSquared = Radius2Plain(half) }; plain.Radius = MathF.Sqrt(plain.RadiusSquared);
        var off = (mp - mn) * 0.5f; var wide = mn * 0.5f + (mp * 0.5f + half);
        outer = new() { Matrix = Rows(w - off, Over(one, mn + (mp + size))), Center = center + (c0 * off.X + c1 * off.Y + c2 * off.Z), RadiusSquared = Radius2(wide) }; outer.Radius = MathF.Sqrt(outer.RadiusSquared);
    }
    private static Lanes Over(Lanes a, Lanes b) => new(Fz(a.X / Fz(b.X)), Fz(a.Y / Fz(b.Y)), Fz(a.Z / Fz(b.Z)), 0);

    /// <summary>0x710280222c: a map goes. <see cref="Changes"/> stays as it is.</summary>
    public void Unload(int map)
    {
        if (map < 0 || map >= _heads.Length) return; for (short i = _heads[map]; i >= 0; i = _areas[i].Next)
        {
            // the exe keeps its list of free ones in the first bytes. A search for neighbours that was at this one goes on through what is left of it.
            // An address read as two floats: the upper half is as good as 0, the lower one for half of all addresses. For the others the search finds nothing here
            _free.Push(i); ref var m = ref _areas[i].Plain.Matrix; m = m with { A = m.A with { X = 0, Y = 0 } };
        }
        _heads[map] = -1;
    }

    /// <summary>update (0x7100c2f9f4), in the calc of the scene: which areas are shown.</summary>
    /// <param name="flag">getBool, or getBoolExp if the second is true. Null: there is no such bool.</param>
    public void Update(Func<uint, bool, bool?> flag)
    {
        _active.Clear(); if (Player is not { } at || float.IsNaN(at.X)) return; List<int> around = []; var p = Lanes.From(at); bool changed = false;
        foreach (short head in _heads) for (short i = head; i >= 0; i = _areas[i].Next)
        {
            var a = _areas[i]; float d = Lanes.DistanceSquared(p, a.Outer.Center);
            if (d <= FarSquared && a.Flag != 0 && flag(a.Flag, a.IsExp) is { } v && v != a.IsInverse == a.IsHidden) { a.IsHidden = !a.IsHidden; changed = true; }
            if (a.IsHidden || !a.Outer.Contains(p)) continue; if (around.Count < MaxNodes) around.Add(i); Show(a.Hash);
        }
        if (changed) Changes++;
        int left = TestsPerFrame; List<Node> next = [];
        foreach (int i in around) if (_areas[i].Connects)
        {
            var n = _nodes.Find(n => n.Area == i && n.Changes == Changes);
            if (n != null) _nodes.Remove(n); else if (_nodes.Count + next.Count < MaxNodes) n = new(i, Changes); else continue;
            Connect(n, ref left); foreach (ulong h in n.Neighbors) Show(h); next.Add(n);
        }
        _nodes = next;
    }
    private void Show(ulong hash) { if (_active.Count < MaxActive) _active.Add(hash); }

    /// <summary>updateConnectedAreas (0x7100c303e4): goes on with the search for areas that touch this one, a few in each frame.</summary>
    private void Connect(Node n, ref int left)
    {
        if (left < 1 || n.Map >= _heads.Length) return; ref var a = ref _areas[n.Area].Plain; Span<Lanes> corners = stackalloc Lanes[8]; Corners(a.Matrix, corners);
        do
        {
            if (n.Next < 0) { while (n.Map < _heads.Length && _heads[n.Map] < 0) n.Map++; if (n.Map >= _heads.Length) return; n.Next = _heads[n.Map]; }
            int i = n.Next; var b = _areas[i];
            if (i != n.Area && b.Connects && !n.Neighbors.Contains(b.Hash) && !(MathF.Sqrt(Lanes.DistanceSquared(a.Center, b.Plain.Center)) > Fz(a.Radius + b.Plain.Radius)))
            {
                if (Touch(a, b.Plain, corners) && n.Neighbors.Count < MaxNeighbors) n.Neighbors.Add(b.Hash); left--;
            }
            n.Next = b.Next; if (n.Next < 0) n.Map++;
        } while (left > 0);
    }
    private static void Corners(LaneMatrix box, Span<Lanes> to)
    {
        var i = box.Inverse(); Lanes h = Lanes.All(0.5f), l = Lanes.All(-0.5f);
        for (int k = 0; k < 8; k++) to[k] = (i.A * (k < 4 ? h : l)).Plus((k & 2) == 0 ? h : l, i.B).Plus((k & 1) == 0 ? h : l, i.C) + i.D;
    }
    /// <summary>0x7100c309f4: whether a corner of one is in the other. Boxes that only cross each other do not count.</summary>
    private static bool Touch(in AreaShape a, in AreaShape b, ReadOnlySpan<Lanes> corners)
    {
        foreach (var c in corners) if (b.Contains(c)) return true; var i = b.Matrix.Inverse();
        for (int k = 0; k < 8; k++) if (a.Contains(i.Transform(new(k < 4 ? 0.5f : -0.5f, (k & 2) == 0 ? 0.5f : -0.5f, (k & 1) == 0 ? 0.5f : -0.5f, 0)))) return true;
        return false;
    }

    private ulong FindArea(Vector3 at)
    {
        var p = Lanes.From(at); foreach (short head in _heads) for (short i = head; i >= 0; i = _areas[i].Next) if (!_areas[i].IsHidden && _areas[i].Plain.Contains(p)) return _areas[i].Hash; return 0;
    }
    /// <summary>getCullingStatus (0x7100c1bd6c). 0: the place is in no area. 1: in one that is shown. 2: in one that is not.</summary>
    public int GetStatus(Vector3 at) => FindArea(at) is not 0 and var h ? _active.Contains(h) ? 1 : 2 : 0;

    /// <summary>checkIsActive (0x710083f014): whether what is there is hidden. checkIsNotActive (0x7100aee134) is the opposite.</summary>
    public bool IsHidden(CulledPlace p)
    {
        if (p.Area != 0) return !_active.Contains(p.Area); if (!HasCave || IsCaveOff) return false;
        return CaveRate <= 0.0078125f && (p.Flags & CulledPlaceFlags.InCave) != 0 || CaveRate >= 0.9921875f && GetEntrance(Cave) < CaveDistance && (p.Flags & CulledPlaceFlags.OutsideCave) != 0;
    }

    /// <summary>updatePosRot (0x71008203f8): where the actor is now.</summary>
    /// <param name="up">Its own Y axis.</param>
    /// <param name="info">Its WorldInfo. Null: it has none, and asks with its query.</param>
    /// <param name="isFromCave">It belongs to the map of a cave. Only such a one can be inside.</param>
    public void UpdatePlace(CulledPlace p, Vector3 at, Vector3 up, ICavePlaces? info, bool isFromCave)
    {
        if ((p.Flags & CulledPlaceFlags.NoAreas) == 0) p.Area = FindArea(at);
        if ((p.Flags & CulledPlaceFlags.NoCaves) == 0)
        {
            const CulledPlaceFlags both = CulledPlaceFlags.InCave | CulledPlaceFlags.OutsideCave; CavePlace c; bool inside;
            if (IsCaveOff) { p.Flags &= ~both; goto done; }
            if ((p.Flags & CulledPlaceFlags.AlwaysInCave) != 0) { inside = true; c = default; }
            else
            {
                if (info != null) { if (info.GetCavePlace() is not { } known) { p.Flags &= ~both; return; } c = known; }
                else if (p.Query is not { } q) { p.Flags &= ~both; goto done; }
                else if (q.State != -2) { if (q.State == 0) q.Submit(at, up); p.Flags &= ~both; if (q.State > 0) return; goto done; }
                else c = q.Result;
                inside = GetEntrance(c.Cave) < c.Interior && isFromCave;
            }
            p.Flags = p.Flags & ~both | (inside ? CulledPlaceFlags.InCave : 0) | (!(c.Exterior <= 10) && !isFromCave ? CulledPlaceFlags.OutsideCave : 0);
        }
        done: p.Position = at; p.Changes = Changes; p.Flags &= ~CulledPlaceFlags.Now;
    }

    /// <summary>calcAreaCulling (0x7100aed5f0): whether an actor has to stand still for the area that it is in, or may go on. The exe has it a second time in postCalc_ (0x7100819f34) and makeupCalc_ (0x710084167c), for actors that calculate.</summary>
    /// <param name="frame">Each actor has its turn in one of ten frames.</param>
    /// <param name="inEvent">The current event runs.</param>
    public void Calc(ICulledActor a, AreaCullingMoment moment, uint frame, bool inEvent)
    {
        const LodGameFlags both = LodGameFlags.IsInHiddenArea | LodGameFlags.StopsInHiddenArea; bool calculates = moment == AreaCullingMoment.Calculates, byArea = moment == AreaCullingMoment.PausedByArea;
        if (inEvent && !RunsInEvents || (a.Lod & LodGameFlags.IgnoresAreas) is > 0) { if (byArea) a.EndPause(); a.Lod &= ~both; return; }
        if (a.IsHeldByNone || a.IgnoresAreas) return; var place = a.Place;
        if (calculates) { if (a.IsBattlePresentation) return; }
        else if (byArea && a.PausedAt is { } was && a.UnboundPosition is { } now)
        {
            // it was moved: it has to look around first
            float x = now.X - was.X, y = now.Y - was.Y, z = now.Z - was.Z; if (x * x + y * y + z * z > 1) { a.EndPause(); a.Lod &= ~both; place.Flags |= CulledPlaceFlags.Now; return; }
        }
        bool turn = frame % 10 == a.Id % 10, must = (place.Flags & CulledPlaceFlags.Now) != 0; var at = a.Position;
        if (must || turn && (place.Changes != Changes || float.IsNaN(place.Position.X) || Moved(place.Position.X, at.X) || Moved(place.Position.Y, at.Y) || Moved(place.Position.Z, at.Z))) UpdatePlace(place, at, a.Up, a.Cave, a.IsFromCave);
        bool hidden = (!calculates || turn) && IsHidden(place);
        if (!calculates || turn) a.Lod = !hidden ? a.Lod & ~both : RunsInEvents && StopsInEvents && (a.PauseMask & 0x80) != 0 ? a.Lod | both : a.Lod & ~both | LodGameFlags.IsInHiddenArea;
        if (moment == AreaCullingMoment.Paused) return; bool pauses = a.Lod == null ? hidden : a.PausesForArea;
        if (calculates) { if (pauses) a.Pause(); } else if (!pauses) a.EndPause();
    }
    private static bool Moved(float from, float to) { float d = from - to; return d < -1 || d > 1; }
}

/// <summary>What <see cref="AreaCulling.Calc"/> asks of an actor and does to it.</summary>
public interface ICulledActor
{
    uint Id { get; } Vector3 Position { get; } /// <summary>Its own Y axis.</summary>
    Vector3 Up { get; }
    CulledPlace Place { get; } /// <summary>It belongs to the map of a cave.</summary>
    bool IsFromCave { get; } /// <summary>Its WorldInfo.</summary>
    ICavePlaces? Cave { get; } uint PauseMask { get; }
    /// <summary>+0x5e0: where its body was as it was paused. And where it is now, if the body moves by itself.</summary>
    Vector3? PausedAt { get; } Vector3? UnboundPosition { get; }
    /// <summary>Its brain says so. Or: it has part in a fight on show.</summary>
    bool IgnoresAreas { get; } bool IsBattlePresentation { get; }
    /// <summary>Its component 136 has something, but nothing carries the actor.</summary>
    bool IsHeldByNone { get; }
    /// <summary>+0x5c of its LODComponent. Null: it has none.</summary>
    LodGameFlags? Lod { get; set; } /// <summary>Bit 3 at +0xbc there: the detail says that it is to pause.</summary>
    bool PausesForArea { get; }
    /// <summary>requestFadeOutPause(1), and what takes that back (0x71014052e0).</summary>
    void Pause(); void EndPause();
}
