using MSysComponentSharp.AI;
using MSysComponentSharp.Blackboards;
using MSysComponentSharp.GameParameters;
using MSysEngineSharp.Actors;

namespace MSysComponentSharp;

/// <summary>Puts the components of this library in place of the stand-ins of MSysEngineSharp.</summary>
public sealed class ComponentLibrary
{
    public BlackboardResources Blackboards { get; }
    public AIResources AI { get; } = new();

    /// <summary>Call this before the first actor is made.</summary>
    public ComponentLibrary(ActorMgr actors)
    {
        Blackboards = new(actors.System.Resources);
        actors.RegisterComponent("Blackboard", (a, d) => new ActorBlackboard(a, d, Blackboards));
        actors.RegisterComponent("GameParameterTable", (a, d) => new GameParameterTable(a, d));
        actors.RegisterComponent("AI", (a, d) => new ActorAI(a, d, AI));
        actors.LogicNodes = AI.Nodes; actors.MakeGroupShared = g => GroupBlackboard.Make(g, Blackboards, actors.System.StandIns);
    }
}
