using MSysComponentSharp.AI;
using MSysComponentSharp.Blackboards;
using MSysComponentSharp.GameParameters;
using MSysComponentSharp.LevelOfDetail;
using MSysEngineSharp.Actors;
using MSysEngineSharp.Modules;

namespace MSysComponentSharp;

/// <summary>Puts the components of this library in place of the stand-ins of MSysEngineSharp.</summary>
public sealed class ComponentLibrary
{
    public BlackboardResources Blackboards { get; }
    public AIResources AI { get; } = new();
    /// <summary>The defaults of the inputs that actors have in the logic of maps.</summary>
    public LogicInputs LogicInputs { get; }

    /// <summary>Puts the modules of this library in place. Call this before the modules are made.</summary>
    public static void Register(ModuleMgr modules) => LodModule.Register(modules);
    /// <summary>Call this before the first actor is made.</summary>
    public ComponentLibrary(ActorMgr actors)
    {
        Blackboards = new(actors.System.Resources); LogicInputs = new(actors.System.Resources);
        actors.RegisterComponent("Blackboard", (a, d) => new ActorBlackboard(a, d, Blackboards));
        actors.RegisterComponent("GameParameterTable", (a, d) => new GameParameterTable(a, d));
        actors.RegisterComponent("ActorLogicNode", (a, d) => new ActorLogicNode(a, d, LogicInputs));
        if (actors.System.Modules[LODModuleBase.Slot].Module is LodModule lod) lod.Actors = actors;
        actors.RegisterComponent("LOD", (a, d) => new ActorLod(a, d));
        actors.RegisterComponent("AI", (a, d) => new ActorAI(a, d, AI));
        actors.LogicNodes = AI.Nodes; actors.MakeGroupShared = g => GroupBlackboard.Make(g, Blackboards, actors.System.StandIns);
    }
}
