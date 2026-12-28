using System.Numerics;
using MSysROMSharp.Param;
using MSysEngineSharp.Actors;
using MSysEngineSharp.Game.Actors;
using MSysComponentSharp.AI;

namespace MSysComponentSharp.LevelOfDetail;

/// <summary>+0xb0 of the LODComponent: what is known about the actor, and what others ask for. The names in brackets are those in the exe that set the bit.</summary>
[Flags]
public enum LodFlags : ulong
{
    /// <summary>Four reasons why the actor has to calculate, one bit for each: (0x710293d614), (0x710083334c), (0x71011e8d5c), (GameActor::reinitialize_).</summary>
    Needed0 = 1, Needed1 = 1 << 1, Needed2 = 1 << 2, Needed3 = 1 << 3, Needed = 0xf,
    /// <summary>The graphics chip saw it the last time that it was asked.</summary>
    Seen = 1 << 4,
    /// <summary>Its box is taken as it is and not larger.</summary>
    TightBox = 1 << 5,
    /// <summary>The graphics chip is not asked.</summary>
    NoOcclusion = 1 << 6,
    /// <summary>It may leave out its calculation (EnableCalcSkip).</summary>
    CanSkipCalc = 1 << 7,
    HasNoBones = 1 << 8,
    /// <summary>One that is bound to it has to calculate.</summary>
    ChildNeedsCalc = 1 << 9,
    NoDistanceRescue = 1 << 10, CanSkipCloth = 1 << 11, CanRescueCloth = 1 << 12, CanSkipDraw = 1 << 13, NoCalcRescue = 1 << 14,
    IsCharacter = 1 << 15, IsConst = 1 << 16, HasMoreBones = 1 << 17,
    /// <summary>In an event it always calculates (IsAlwaysDisableInEventMember).</summary>
    CalcsInEvent = 1 << 18,
    UsesPhysicsPause = 1 << 19, ActiveIsMoving = 1 << 20, ChecksTrackingBone = 1 << 21, HasCloth = 1 << 22, HasSupportBones = 1 << 23,
    /// <summary>Whether it is a character, or one that never moves. Own: it is. With: it or one that is bound to it.</summary>
    WithCharacter = 1 << 24, OwnCharacter = 1 << 25, WithConst = 1 << 26, OwnConst = 1 << 27,
    /// <summary>For all others: it has bodies, one of them is awake, one of them moves.</summary>
    HasBodies = 1 << 28, BodyIsActive = 1 << 29, BodyMoves = 1 << 30, CharacterMoves = 1ul << 31,
    /// <summary>It is attached to another one, so that its bodies do not count there (Attachment::attach_).</summary>
    IsAttached = 1ul << 32, CharacterStands = 1ul << 33,
    /// <summary>What those that are bound to it are like counts for it, too.</summary>
    TakesOver = 1ul << 34, IsRidden = 1ul << 35, FollowsParent = 1ul << 36,
    /// <summary>It counts as near and visible.</summary>
    AlwaysFar = 1ul << 37,
    /// <summary>What near is for it gets larger and smaller with <see cref="LodCalculation.NearScale"/>.</summary>
    ScalesNear = 1ul << 38,
    /// <summary>In this frame it has to calculate, and so has its cloth.</summary>
    CalcsNow = 1ul << 39, ClothCalcsNow = 1ul << 40,
    /// <summary>Its cloth may not stop (EquipmentBase::preCalc, Harness::preCalc), or not while it is near.</summary>
    KeepsCloth = 1ul << 41, KeepsClothNear = 1ul << 42,
    SkipsClothIfFar = 1ul << 43,
    /// <summary>The cloth stands still since the actor began, until the first frames are over (IsClothSkipKeepAtInit).</summary>
    ClothWaits = 1ul << 44,
    LeftOutInEvent = 1ul << 45, RunsEveryFrame = 1ul << 46,
    /// <summary>Somebody holds it (Lifter).</summary>
    IsLifted = 1ul << 47, ChildIsLifted = 1ul << 48,
    /// <summary>Its jobs run in every frame if they run at all, or not at all.</summary>
    NoOwnInterval = 1ul << 49, NoJobs = 1ul << 50,
    HasEffects = 1ul << 51,
    /// <summary>+0xb6, bit 4: it took the later jobs out of this frame. Bit 5: it does not calculate in this one.</summary>
    LaterJobsAreOff = 1ul << 52, SkipsThisCalc = 1ul << 53,
    ClearTime = 1ul << 54, ClearCalcTime = 1ul << 55, KeepTime = 1ul << 56,
    NoOwnJobs = 1ul << 57, IntervalIsOld = 1ul << 58, OwnJobsAreOff = 1ul << 59,
    DrawSkipRequested = 1ul << 60, PausesByItself = 1ul << 61, IgnoresCloth = 1ul << 62,
}

/// <summary>+0x5c: what the game adds (game::lod::LODCallback). Those that are called BitN are read there, but what sets them is not in this library yet.</summary>
[Flags]
public enum LodGameFlags : uint
{
    /// <summary>It has the component with number 117. Then it and those that are bound to it keep their cloth in a fight with many (<see cref="LodCalculation.IsCrowded"/>).</summary>
    Has117 = 1,
    /// <summary>It has a BSA component (43).</summary>
    HasBrain = 1 << 1,
    /// <summary>Its area does not hide it (calcAreaCulling, 0x7100aed5f0).</summary>
    IgnoresAreas = 1 << 2,
    /// <summary>GameLODParam IsNoBgUpdateEntityWorld: postCalc runs also while it calculates only the least.</summary>
    KeepsPostCalc = 1 << 3,
    /// <summary>It is looked at also while it does not calculate, since it has component 31 or 60.</summary>
    AlwaysJudged = 1 << 4,
    /// <summary>It never calculates only the least (CalcSkipInFrontEnable).</summary>
    NeverSimple = 1 << 5,
    /// <summary>It does so also in front of the player (AlwaysCalcSkipInFront).</summary>
    SimpleInFront = 1 << 6,
    /// <summary>UseCalcSkipInFrontInterval: every 30th frame has a little more.</summary>
    SimpleInTurns = 1 << 7,
    /// <summary>IsEnemyForCalcSkipInFront: not while it is near and visible.</summary>
    IsEnemy = 1 << 8,
    /// <summary>IgnoreLODDisableOnAreaCulling.</summary>
    IgnoresAreaCulling = 1 << 9,
    /// <summary>The area that it is in is hidden (12), and it does not calculate for that in an event either (10).</summary>
    StopsInHiddenArea = 1 << 10, Bit11 = 1 << 11, IsInHiddenArea = 1 << 12, Bit13 = 1 << 13, Bit14 = 1 << 14, Bit15 = 1 << 15, Bit16 = 1 << 16, Bit17 = 1 << 17, Bit18 = 1 << 18, Bit19 = 1 << 19, Bit20 = 1 << 20, Bit21 = 1 << 21,
}

/// <summary>+0xbc: what the actor leaves out in this frame.</summary>
[Flags]
public enum LodSkips : ushort
{
    /// <summary>What <see cref="LodCalculation"/> asks the game for. With both of the next two bits the actor calculates only the least.</summary>
    MaySimple = 1, Simple1 = 1 << 1, Simple2 = 1 << 2,
    /// <summary>It pauses for its area.</summary>
    Area = 1 << 3,
    Calc = 1 << 4, Cloth = 1 << 5, SupportBones = 1 << 7,
    /// <summary>It is not in the first class (<see cref="LodState.Class"/>): the end of its animation is coarser.</summary>
    Coarse = 1 << 8,
    Effects = 1 << 10, Draw = 1 << 11, Physics = 1 << 12,
    /// <summary>None of its jobs runs in the next frame.</summary>
    Jobs = 1 << 13,
}

/// <summary>+0x158 of the module.</summary>
[Flags]
public enum LodModes : byte
{
    /// <summary>All count as near and visible.</summary>
    AllNear = 1,
    NoInterval = 2,
    /// <summary>Nothing is left out. The game begins with this, until SeqOneShotInitializeLODModule takes it back.</summary>
    Off = 4,
    /// <summary>All that can be left out is left out.</summary>
    AllSkip = 8,
    /// <summary>After a cut in an event: what the graphics chip saw before does not count.</summary>
    ForgetOcclusion = 16,
}

/// <summary>What decides about the nearest ones: whose turn it is to calculate, although it is far away.</summary>
public enum LodTurn { Simple, Calc, Cloth }

/// <summary>engine::component::LODParam, with the defaults filled in.</summary>
public sealed record LodParameters
{
    public bool IsAutoPause { get; init; }
    /// <summary>A bit for each of preCalc, postCalc and postSensor. The first ones run less often far away, and then with <see cref="DefaultBlank"/> the others always.</summary>
    public byte Jobs { get; init; } = 7; public byte DefaultJobs { get; init; }
    public int DefaultBlank { get; init; } public bool AlwaysForbidPushJob { get; init; } public float ForbidPushJobDistance { get; init; } = 500;
    public ApplyScaleType ForbidPushJobScale { get; init; } = ApplyScaleType.Ignore; public int ForbidPushJobBlank { get; init; } = 64; public float ForbidPushJobRadiusOutsideView { get; init; }
    public bool AlwaysForbidCalcOnSleepJob { get; init; } public bool UseAreaJudge { get; init; } = true;
    /// <summary>For this and the likes of it: 0, the actor decides. 1: no. 2: yes.</summary>
    public int UseOcclusionQuery { get; init; } public bool UseOcclusionQuerySphere { get; init; }
    public float ActorRadiusScale { get; init; } = 1; public float ActorHeightScale { get; init; } = 1; public Vector3 ActorPositionOffset { get; init; }
    public float AreaNearDistance { get; init; } = 10; public int AreaMiddle0DistanceScale { get; init; } = 5;
    public int EnableCalcSkip { get; init; } public int CalcIntervalOnCalcSkipForce { get; init; } public bool EnableXLinkSkip { get; init; } = true;
    public bool IsCheckKinematicRigidBodyMove { get; init; } = true; public float ForbidCalcSkipInFrontViewDist { get; init; }
    public int EnableClothSkip { get; init; } public bool IsAlwaysClothSkip { get; init; } public int IsClothSkipForceIfDistant { get; init; } public int EnableClothSkipRescue { get; init; }
    public int ClothSkipNearestPriority { get; init; } public int IsClothSkipKeepAtInit { get; init; } public int EnableDrawSkip { get; init; }
    public int CalcSkipRescuePriority { get; init; } = -1; public bool EnableRescueDistanceLimit { get; init; } = true; public float CalcSkipRescueDistance { get; init; } = 50;
    public bool EnableRescueInOutsideViewFar { get; init; } public bool IgnoreProhibitionByXLink { get; init; } public bool IsAlwaysDisableInEventMember { get; init; } = true;
    public int IsCharacter { get; init; } public int IsConstActor { get; init; } public int UsePhysicsPause { get; init; } public bool UseActiveAsMoving { get; init; }
    public bool CheckMainRigidBodyTrackingBone { get; init; } public bool IsNoAutoParentOnModelBind { get; init; } public bool IsFixPostCalcJobInterval { get; init; }

    public static LodParameters Of(GeneralFormatDocument document)
    {
        var r = new LodReader(document); byte Bits(string a) => (byte)((r.Bool(a + "PreCalc") ? 1 : 0) | (r.Bool(a + "PostCalc") ? 2 : 0) | (r.Bool(a + "PostSensor") ? 4 : 0));
        return new()
        {
            IsAutoPause = r.Bool(nameof(IsAutoPause)), Jobs = Bits("ForbidPushJob"), DefaultJobs = Bits("DefaultForbidPushJob"), DefaultBlank = r.Int("DefaultForbidPushJobBlank"), AlwaysForbidPushJob = r.Bool(nameof(AlwaysForbidPushJob)),
            ForbidPushJobDistance = r.Float(nameof(ForbidPushJobDistance)), ForbidPushJobScale = (ApplyScaleType)r.Int("ApplyScaleTypeToForbidPushJob"), ForbidPushJobBlank = r.Int(nameof(ForbidPushJobBlank)),
            ForbidPushJobRadiusOutsideView = r.Float(nameof(ForbidPushJobRadiusOutsideView)), AlwaysForbidCalcOnSleepJob = r.Bool(nameof(AlwaysForbidCalcOnSleepJob)), UseAreaJudge = r.Bool(nameof(UseAreaJudge)),
            UseOcclusionQuery = r.Int(nameof(UseOcclusionQuery)), UseOcclusionQuerySphere = r.Bool(nameof(UseOcclusionQuerySphere)), ActorRadiusScale = r.Float(nameof(ActorRadiusScale)), ActorHeightScale = r.Float(nameof(ActorHeightScale)),
            ActorPositionOffset = r.Vector(nameof(ActorPositionOffset)), AreaNearDistance = r.Float(nameof(AreaNearDistance)), AreaMiddle0DistanceScale = r.Int(nameof(AreaMiddle0DistanceScale)), EnableCalcSkip = r.Int(nameof(EnableCalcSkip)),
            CalcIntervalOnCalcSkipForce = r.Int(nameof(CalcIntervalOnCalcSkipForce)), EnableXLinkSkip = r.Bool(nameof(EnableXLinkSkip)), IsCheckKinematicRigidBodyMove = r.Bool(nameof(IsCheckKinematicRigidBodyMove)),
            ForbidCalcSkipInFrontViewDist = r.Float(nameof(ForbidCalcSkipInFrontViewDist)), EnableClothSkip = r.Int(nameof(EnableClothSkip)), IsAlwaysClothSkip = r.Bool(nameof(IsAlwaysClothSkip)),
            IsClothSkipForceIfDistant = r.Int(nameof(IsClothSkipForceIfDistant)), EnableClothSkipRescue = r.Int(nameof(EnableClothSkipRescue)), ClothSkipNearestPriority = r.Int(nameof(ClothSkipNearestPriority)),
            IsClothSkipKeepAtInit = r.Int(nameof(IsClothSkipKeepAtInit)), EnableDrawSkip = r.Int(nameof(EnableDrawSkip)), CalcSkipRescuePriority = r.Int(nameof(CalcSkipRescuePriority)),
            EnableRescueDistanceLimit = r.Bool(nameof(EnableRescueDistanceLimit)), CalcSkipRescueDistance = r.Float(nameof(CalcSkipRescueDistance)), EnableRescueInOutsideViewFar = r.Bool(nameof(EnableRescueInOutsideViewFar)),
            IgnoreProhibitionByXLink = r.Bool(nameof(IgnoreProhibitionByXLink)), IsAlwaysDisableInEventMember = r.Bool(nameof(IsAlwaysDisableInEventMember)), IsCharacter = r.Int(nameof(IsCharacter)), IsConstActor = r.Int(nameof(IsConstActor)),
            UsePhysicsPause = r.Int(nameof(UsePhysicsPause)), UseActiveAsMoving = r.Bool(nameof(UseActiveAsMoving)), CheckMainRigidBodyTrackingBone = r.Bool(nameof(CheckMainRigidBodyTrackingBone)),
            IsNoAutoParentOnModelBind = r.Bool(nameof(IsNoAutoParentOnModelBind)), IsFixPostCalcJobInterval = r.Bool(nameof(IsFixPostCalcJobInterval)),
        };
    }
}

/// <summary>game::lod::GameLODParam, one of the game parameters of an actor. An actor without one has the defaults.</summary>
public sealed record GameLodParameters
{
    public int CalcSkipInFrontEnable { get; init; } public int AlwaysCalcSkipInFront { get; init; } public bool UseCalcSkipInFrontInterval { get; init; } public int IsEnemyForCalcSkipInFront { get; init; }
    public bool IsNoBgUpdateEntityWorld { get; init; } public bool EnableSystemCullingMgr { get; init; } = true; public bool IgnoreLODDisableOnAreaCulling { get; init; }

    public static GameLodParameters Of(GeneralFormatDocument? document)
    {
        if (document == null) return new(); var r = new LodReader(document);
        return new()
        {
            CalcSkipInFrontEnable = r.Int(nameof(CalcSkipInFrontEnable)), AlwaysCalcSkipInFront = r.Int(nameof(AlwaysCalcSkipInFront)), UseCalcSkipInFrontInterval = r.Bool(nameof(UseCalcSkipInFrontInterval)),
            IsEnemyForCalcSkipInFront = r.Int(nameof(IsEnemyForCalcSkipInFront)), IsNoBgUpdateEntityWorld = r.Bool(nameof(IsNoBgUpdateEntityWorld)), EnableSystemCullingMgr = r.Bool(nameof(EnableSystemCullingMgr)),
            IgnoreLODDisableOnAreaCulling = r.Bool(nameof(IgnoreLODDisableOnAreaCulling)),
        };
    }
}

/// <summary>What a camera shows (0x4c0 bytes in the exe), one for each name that somebody registered.</summary>
public sealed class LodView(string name)
{
    public string Name { get; } = name;
    /// <summary>+0x50: where near and far begin, five units in front of the camera (<see cref="Focus"/>). NaN: there is no such camera, and then all count as near.</summary>
    public Vector3 Position { get; set; } = new(float.NaN, 0, 0);
    /// <summary>+0x5c, null if there is none.</summary>
    public LodFrustum? Frustum { get; set; }
    /// <summary>+0x284: the camera of the layer with that name, with which the graphics chip looks at the boxes.</summary>
    public Vector3 LayerPosition { get; set; } = new(float.NaN, 0, 0);
    /// <summary>+0x290.</summary>
    public LodFrustum? LayerFrustum { get; set; }
    /// <summary>+0x4b8: both are the same.</summary>
    public bool IsLayerCamera { get; set; } = true;

    /// <summary>In LODModule::calc: a point in front of a camera that is at one point and looks at another.</summary>
    public static Vector3 Focus(Vector3 at, Vector3 target)
    {
        Real x = (Real)target.X - at.X, y = (Real)target.Y - at.Y, z = (Real)target.Z - at.Z, length = Real.Sqrt(x * x + y * y + z * z);
        if (length <= 9.094947e-14f) return at;
        Real raw = length;
        if (float.IsPositiveInfinity(length)) { Real small = BitConverter.UInt32BitsToSingle(0x1f13cd3b), large = BitConverter.UInt32BitsToSingle(0x5fddb3d6); x *= small; y *= small; z *= small; raw = Real.Sqrt(x * x + y * y + z * z); length = raw * large; }
        Real by = 1f / raw; if (length == 0f) return at;
        return new(x * by * 5f + at.X, y * by * 5f + at.Y, z * by * 5f + at.Z);
    }
}

/// <summary>What of agl::cull::ViewFrustumCulling counts here. It comes from the matrices of a camera, which the library that has the cameras calculates.</summary>
/// <param name="Planes">+0: the four sides, each one x, y, z and distance, as seen from the camera.</param><param name="View">+0xa0: the matrix of the camera, three rows of four.</param>
/// <param name="Near">+0x180.</param><param name="Far">+0x184.</param><param name="Scale">+0x194: how large something is at a distance of 1.</param>
public sealed record LodFrustum(float[] Planes, float[] View, float Near, float Far, float Scale)
{
    private Real Row(int r, Vector3 p) => (Real)View[4 * r] * p.X + (Real)View[4 * r + 1] * p.Y + (Real)View[4 * r + 2] * p.Z + View[4 * r + 3];
    private bool Depth(Vector3 at, Real radius, out Real z) { z = Row(2, at); return (Real)Near - radius <= -z && -z - radius <= Far; }
    private Real Side(int k, Real x, Real y, Real z) => x * Planes[4 * k] + y * Planes[4 * k + 1] + z * Planes[4 * k + 2] - Planes[4 * k + 3];

    /// <summary>isInside (0x7100a2cc0c): something of a ball is in view.</summary>
    public bool IsInside(Vector3 at, float radius)
    {
        if (!Depth(at, radius, out var z)) return false; Real x = Row(0, at), y = Row(1, at);
        for (int k = 0; k < 4; k++) if (!(Side(k, x, y, z) < radius)) return false;
        return true;
    }

    /// <summary>0x710248c028: how far into the picture a ball goes from the sides, from the top or bottom, and how large things are there. Infinity: it is wholly in it.</summary>
    internal (Real Side, Real Top, Real Size)? Depths(Vector3 at, Real radius)
    {
        if (!Depth(at, radius, out var z)) return null; Real x = Row(0, at), y = Row(1, at); Span<Real> d = stackalloc Real[4];
        for (int k = 0; k < 4; k++) if (!(0f < (d[k] = radius - Side(k, x, y, z)))) return null;
        Real a = d[1] <= d[0] ? d[1] : d[0], b = d[3] <= d[2] ? d[3] : d[2], s = z * Scale, inverse = 1f / (0f <= s ? s : -s);
        return (radius + radius <= a ? float.PositiveInfinity : a, radius + radius <= b ? float.PositiveInfinity : b, inverse);
    }
}

// ---- what other components tell the LOD component. The libraries that build them give their components these interfaces ----

/// <summary>A body of physics, as far as it counts here.</summary>
public interface ILodBody
{
    /// <summary>+0x68, bits 6 and 7: it stands still for good, or something else than physics moves it.</summary>
    bool IsFixed { get; } bool IsKeyframed { get; }
    /// <summary>Bit 15: physics works on it.</summary>
    bool IsActive { get; }
    Vector3 Velocity { get; } Vector3 AngularVelocity { get; } Transform Transform { get; }
}

/// <summary>The body of a character.</summary>
public interface ILodCharacter
{
    ILodBody? Body { get; }
    /// <summary>+0x240 of the body is not 0: it is moved like any other body.</summary>
    bool IsPlainBody { get; }
    /// <summary>+0x60 of the methods of the controller: above 0 it walks.</summary>
    float Speed { get; }
    /// <summary>+0x1ec of what is at +0x20.</summary>
    Vector3 Velocity { get; }
    /// <summary>The state that it is in has the number 1 at +8. There are three; with any other place it is the first one that counts.</summary>
    bool IsInFirstState { get; }
    /// <summary>setForwardSpeed(0), for one that is not to be seen.</summary>
    void Stop();
}

/// <summary>To be on the component for physics (slot 10).</summary>
public interface ILodPhysics
{
    /// <summary>+0x20 of the component: it has bodies at all.</summary>
    bool HasBodies { get; }
    ILodCharacter? Character { get; }
    /// <summary>+0x150.</summary>
    ILodBody? MainBody { get; }
    /// <summary>All bodies, in their groups. The last ones are those of the cloth or ragdoll (+0x128).</summary>
    IReadOnlyList<IReadOnlyList<ILodBody>> Bodies { get; }
    /// <summary>0x710248bfa8: this body follows a bone of the model.</summary>
    bool FollowsBone(int group, int body);
    /// <summary>+0x189, bit 3: without a main body, whether the actor stands still.</summary>
    bool IsFixed { get; }
    bool HasCloth { get; }
    /// <summary>+0x130 of the cloth.</summary>
    bool HasSupportBones { get; }
    /// <summary>+0x48 of the component, bit 6.</summary>
    bool HasBit6 { get; }
    /// <summary>Something else of physics holds it (the place at +0xc of what is at +0x140).</summary>
    bool IsTied { get; }
    /// <summary>pausePhysics, for the reason 0x9610d708.</summary>
    void PauseForLod();
}

/// <summary>To be on the component for the model (slot 1).</summary>
public interface ILodModel
{
    /// <summary>How many bones it has. Null: it has none that anything asks for.</summary>
    int? Bones { get; }
    /// <summary>+0xf0 of its methods: there is something to draw.</summary>
    bool IsDrawn { get; }
}

/// <summary>Asks the graphics chip whether something of a box can be seen (engine::lod::OcclusionQuery).</summary>
public interface ILodOcclusion
{
    void SubmitBox(Vector3 center, float width, float height); void SubmitBall(Vector3 center, float radius);
    /// <summary>Takes the answer, if there is one. Null: not yet.</summary>
    bool? Calc();
}

/// <summary>To be on the component for effects and sounds (slot 13).</summary>
public interface ILodXLink
{
    /// <summary>+0x148 of the methods of slot 14: they do not count.</summary>
    bool IsIgnored { get; }
    /// <summary>One of them runs, or was asked for.</summary>
    bool IsBusy { get; }
}

/// <summary>What an actor's events mean for it (the component in slot 17).</summary>
public interface ILodEventMember
{
    /// <summary>One of the four links at +0x18 is there.</summary>
    bool IsInEvent { get; }
    /// <summary>Bit 0 or 1 of one of them: the event needs all of the actor.</summary>
    bool NeedsAll { get; }
    /// <summary>Bits 0 and 1 of +0x84, both. Only for performers (0x7100786cd8).</summary>
    bool CannotSkip { get; }
}

/// <summary>To be on an actor of an AI that is no <see cref="ActorBase"/>: how much of it is calculated.</summary>
public interface ILodOwner { LodState? LevelOfDetail { get; } }

/// <summary>To be on the component that binds an actor to the model of another one (slot 3).</summary>
public interface ILodBind { ActorBase? BoundTo { get; } }

/// <summary>To be on component 77. 1: the actor calculates only the least, 2: it does not (+0x2e).</summary>
public interface ILodSimpleMode { int Mode { get; } }

/// <summary>To be on component 136: it has something (+0x70), or is in its state 3 (+0xd8).</summary>
public interface ILodHolder { bool IsHeld { get; } /// <summary>Only the first.</summary>
    bool HasLink { get; } }

/// <summary>To be on component 38: it has one of the kinds at +0x70 other than 0x10000000000000.</summary>
public interface ILodAttention { bool HasAttention { get; } }

internal sealed class LodReader(GeneralFormatDocument document)
{
    private readonly MSysROMSharp.Byml.ByamlNode _all = document.MergedWithDefaults;
    private object Value(string name) => _all[name]?.Value ?? throw new InvalidDataException($"LOD: {name} is missing");
    public bool Bool(string name) => (bool)Value(name);
    public float Float(string name) => Convert.ToSingle(Value(name));
    public Vector3 Vector(string name) { var n = _all[name]!; return new(Convert.ToSingle(n["X"]!.Value), Convert.ToSingle(n["Y"]!.Value), Convert.ToSingle(n["Z"]!.Value)); }
    public int Int(string name) => Value(name) switch
    {
        string s => s switch { "Null" => 0, "False" => 1, "True" => 2, _ => Enum.TryParse<ApplyScaleType>(s, out var t) ? (int)t : throw new InvalidDataException($"LOD: {name} is \"{s}\"") }, var v => Convert.ToInt32(v),
    };
}
