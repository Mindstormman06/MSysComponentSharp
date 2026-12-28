using MSysROMSharp.Param;
using MSysEngineSharp.Actors;
using MSysEngineSharp.Game;
using MSysEngineSharp.Modules;
using MSysEngineSharp.Scenes;
using MSysEngineSharp.Systems;

namespace MSysComponentSharp.Culling;

/// <summary>Component 50 of the scene (game::scene::component::AreaCullingMgr): the areas of the maps that are loaded.</summary>
public sealed class AreaCullingComponent(Scene scene, SceneComponentInfo info, string path, ActorMgr actors, ActorCulling culling) : SceneComponent(scene, info, path)
{
    /// <summary>The scene gives no path for it; the exe has this one.</summary>
    public const string ParamPath = "Game/AreaCullingMgrParam/Default.game__scene__AreaCullingMgrParam.bgyml";
    public AreaCulling Areas { get; } = new(actors.PreActors.Sets.Count);
    private ZeldaGameSystem? Game => Scene.Module.System.Game as ZeldaGameSystem;

    /// <summary>0x7100f37f7c.</summary>
    protected override bool Initialize(EngineHeap heap)
    {
        if (LoadDocument(ParamPath) is not { } param) return false; ReadCaves(Areas, param); culling.Areas = Areas; actors.PreActors.Emptying += Unload;
        if (Game is { } g) { if (g.PresenceJudge is { } j) { j.Culling = culling; j.AreaCulling = culling; } if (g.MapFiller is { } f) f.CullingArea = p => Areas.Load(p); }
        return true;
    }
    /// <summary>The CaveParams: for each cave how far in nothing outside is seen any more.</summary>
    public static void ReadCaves(AreaCulling areas, GeneralFormatDocument param)
    {
        if (param.MergedWithDefaults["CaveParams"] is not { IsArray: true } list) return;
        foreach (var c in list.AsArray) if (c["CaveInstanceId"]?.Value is ulong id && c["EntranceDistance"]?.Value is float d) areas.AddCave(new((int)id, (int)(id >> 32)), d); else throw new InvalidDataException("a cave without id or distance");
    }
    private void Unload(PreActorSet set) => Areas.Unload(set.Index);
    /// <summary>0x7100c2f9f4.</summary>
    protected override void Calc(ModuleCalcArg arg) => culling.UpdateAreas();
    protected override void Dispose()
    {
        actors.PreActors.Emptying -= Unload; if (culling.Areas == Areas) culling.Areas = null;
        if (Game is { } g) { if (g.PresenceJudge is { } j && j.AreaCulling == culling) j.AreaCulling = null; if (g.MapFiller is { } f) f.CullingArea = null; }
    }
}

/// <summary>Component 34 of the scene (game::scene::component::SystemCullingMgr): the places that the exe knows.</summary>
public sealed class SystemCullingComponent(Scene scene, SceneComponentInfo info, string path, ActorCulling culling) : SceneComponent(scene, info, path)
{
    public SystemCulling Places { get; } = new();
    private ZeldaGameSystem? Game => Scene.Module.System.Game as ZeldaGameSystem;

    protected override bool Initialize(EngineHeap heap) { culling.Places = Places; if (Game?.PresenceJudge is { } j) { j.Culling = culling; j.HidesSwarm = culling.HidesSwarm; } return true; }
    /// <summary>0x710198b6b0.</summary>
    protected override bool FinalizeComponent() { Places.Reset(culling.World?.Swarms); return true; }
    /// <summary>0x7100875978.</summary>
    protected override void Calc(ModuleCalcArg arg) => culling.UpdatePlaces();
    protected override void Dispose() { if (culling.Places == Places) culling.Places = null; if (Game?.PresenceJudge is { } j) j.HidesSwarm = null; }
}
