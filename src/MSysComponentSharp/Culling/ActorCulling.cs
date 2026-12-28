using System.Numerics;
using MSysEngineSharp.Actors;
using MSysEngineSharp.Game;
using MSysEngineSharp.Game.Actors;
using MSysEngineSharp.GameData;
using MSysEngineSharp.Modules;
using MSysComponentSharp.LevelOfDetail;

namespace MSysComponentSharp.Culling;

/// <summary>Where the player is, as the PlayingInfoMgr tells the AreaCullingMgr in each frame (0x7100b74cd8).</summary>
/// <param name="At">The player's place.</param>
/// <param name="Cave">The cave next to the player, how far the change from outside to inside is, and how far away it is. Null: the player is not near one.</param>
public readonly record struct PlayerPlace(Vector3 At, (CaveId Id, float Rate, float Distance)? Cave);

/// <summary>What hiding asks of parts of the game that this library does not have: the player, events and the miasma.</summary>
public interface ICullingWorld
{
    /// <summary>Null: there is no player.</summary>
    PlayerPlace? Player { get; }
    /// <summary>+0x58 of the EventMgr: an event has the scene.</summary>
    bool HasEvent => false;
    /// <summary>And the one that is current there (+0xeb8, by the number at +0xf18) runs (+0x220, 0x40).</summary>
    bool IsEventRunning => false;
    /// <summary>The event that runs, or "".</summary>
    string EventName => "";
    IMiasmaSwarms? Swarms => null;
}

/// <summary>
/// Hides the actors of the game: the search for actors around the player asks it which ones not to make, and each actor asks in its frame whether it has to stand still.
/// <see cref="Areas"/> and <see cref="Places"/> are the two managers of the scene that is there.
/// </summary>
public sealed class ActorCulling(ActorMgr actors) : IPlacementCulling, IActorAreaCulling
{
    /// <summary>Null: the scene has none.</summary>
    public AreaCulling? Areas { get; internal set; }
    public SystemCulling? Places { get; internal set; }
    /// <summary>Null: the player is where the search for actors begins, near no cave, and there are no events.</summary>
    public ICullingWorld? World { get; set; }

    private ModuleSystem System => actors.System;
    private void StandIn(string what) => System.StandIns.Report("culling: " + what);
    internal IStoryValues Story => new Values((System.Modules[GameDataModule.Slot].Module as GameDataModule)?.Manager);
    private sealed class Values(GameDataMgr? data) : IStoryValues
    {
        public bool? GetBool(uint hash) => data?.TryGet(GameDataType.Bool, hash, out bool v) == true ? v : null;
        public bool? GetBoolExp(uint hash) => data?.TryGetBoolExp(hash, out bool v) == true ? v : null;
        public uint? GetEnum(uint hash) => data?.TryGet(GameDataType.Enum, hash, out uint v) == true ? v : null;
    }

    // ---- once a frame, from the scene ----
    internal void UpdateAreas()
    {
        if (Areas is not { } a) return; PlayerPlace? player = null;
        if (World is { } w) player = w.Player; else { StandIn("where the player is (PlayingInfoMgr), and the caves there"); if ((System.Game as ZeldaGameSystem)?.PresenceJudge?.GetPosition(0) is { } at) player = new(at, null); }
        a.Player = player?.At; a.HasCave = player?.Cave != null; if (player?.Cave is { } c) (a.Cave, a.CaveRate, a.CaveDistance) = c;
        var story = Story; a.Update((h, exp) => exp ? story.GetBoolExp(h) : story.GetBool(h));
    }
    internal void UpdatePlaces()
    {
        if (Places is not { } p) return; if (World?.Swarms == null) StandIn("the swarms of the miasma");
        if (p.Update(Story, Areas, World?.Swarms, World?.EventName ?? "") is not null) StandIn("what the actor 0x4136df701b7a005d of the map is told (0x710198baa8)");
        // others take what they need from Orders
        if (System.Modules[LODModuleBase.Slot].Module is LodModule { Calculation: { } lod }) (lod.ClothCount, lod.ClothTurns, lod.NearScale) = p.Orders.Detail;
    }

    // ---- for the search ----
    CullingRules IPlacementCulling.Begin(IReadOnlyList<Vector3?> positions)
    {
        StandIn("what the maps say is not to be seen from a place (CullingModule)"); if (positions[0] is not { } at || Places is not { } p) return default;
        p.UpdateSettings(at, Story, World?.Swarms); return new((p.Bits & PlaceCullingBits.ShortRanges) != 0, (p.Bits & PlaceCullingBits.HidesPartners) != 0, (p.State & SystemCullingState.SwarmsHidden) != 0);
    }
    bool IPlacementCulling.IsCulled(Vector3 at, ulong hash) => Places?.IsCulled(at, hash) == true;
    int? IPlacementCulling.GetPreCalculated(PreActor actor) => null;
    bool IPlacementCulling.HidesActor(PreActor actor) => false;
    bool IPlacementCulling.IsAreaCulled(Vector3 at) => World?.HasEvent != true && Areas?.GetStatus(at) == 2;
    bool? IPlacementCulling.HidesSkies => Places is { } p ? (p.Bits & PlaceCullingBits.HidesSkies) != 0 || (p.State & SystemCullingState.DeepInCave) != 0 : null;
    void IPlacementCulling.SetOff(bool off) { if (Places is { } p) p.State = off ? p.State | SystemCullingState.Off : p.State & ~SystemCullingState.Off; }
    void IPlacementCulling.ResetOrders() { Areas?.Reset(); Places?.Reset(World?.Swarms); }

    // isAlwaysMiasmaSwarmCulling (0x71014063b4)
    private static bool IsAlwaysHidden(ulong hash) => hash is 0xed216c0ab7a7d6f8 or 0x6e6f7ae7002958b4;
    /// <summary>In calcMiasmaSwarmCulling (0x7100cbd90c).</summary>
    public bool HidesSwarm(ulong hash) => Places is { } p && ((p.State & SystemCullingState.SwarmsHidden) != 0 || (p.State & SystemCullingState.Swarm5) != 0 && IsAlwaysHidden(hash));

    // ---- for one actor ----
    public void Calc(GameActor a, AreaCullingMoment moment) => Areas?.Calc(new Actor(this, a, a.Get<ActorLod>(ComponentSlots.LOD)?.State), moment, actors.CalcFrame, World?.IsEventRunning == true);

    private sealed class Actor(ActorCulling c, GameActor a, LodState? lod) : ICulledActor
    {
        public uint Id => (uint)a.Id; public Vector3 Position => a.Transform.Position; public Vector3 Up => new(a.Transform.R01, a.Transform.R11, a.Transform.R21);
        public CulledPlace Place => (CulledPlace)(a.AreaPlace ??= new CulledPlace() { Flags = a.IsCaveCullingDisabled ? CulledPlaceFlags.NoCaves : 0 });
        public bool IsFromCave => (a.PlacementFlag & 0xff) == PlacementFlag.Cave;
        public ICavePlaces? Cave
        {
            get
            {
                var info = a.GetComponent(163); if (info is ICavePlaces p) return p; bool asks = c.Areas?.IsCaveOff == false && (Place.Flags & CulledPlaceFlags.NoCaves) == 0;
                if (asks && info != null) c.StandIn("which cave an actor is in (WorldInfo)"); else if (asks && Place.Query == null) c.StandIn("the search for the cave that an actor is in"); return null;
            }
        }
        public uint PauseMask => a.PauseMask; public Vector3? PausedAt => a.PausedAt; public Vector3? UnboundPosition => a.UnboundPosition;
        public bool IgnoresAreas => a.IgnoresAreas; public bool IsBattlePresentation => a.IsBattlePresentation;
        public bool IsHeldByNone
        {
            get { var h = a.GetComponent(136); if (h is not (null or ILodHolder)) c.StandIn("whether a Shootable has something"); return h is ILodHolder { HasLink: true } && lod?.Own == null && lod?.Bound == null; }
        }
        public LodGameFlags? Lod { get => lod?.GameFlags; set { if (lod != null && value is { } v) lod.GameFlags = v; } }
        public bool PausesForArea => lod != null && (lod.Skips & LodSkips.Area) != 0;
        public void Pause() => a.RequestFadeOutPause(1); public void EndPause() => a.EndAreaPause();
    }
}
