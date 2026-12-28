using System.Runtime.CompilerServices;
using MSysComponentSharp.Blackboards;
using MSysComponentSharp.GameParameters;
using MSysEngineSharp.Actors;
using MSysEngineSharp.AI;
using MSysROMSharp.Actor;
using MSysROMSharp.AI;

namespace MSysComponentSharp.AI;

/// <summary>What the AIs of all actors share.</summary>
public sealed class AIResources
{
    /// <summary>Those that make the nodes that files name, asked one after the other. The nodes of this library come last, so others can take their place.</summary>
    public List<IAINodeFactory> Factories { get; } = [new BasicNodes()];
    internal IAINodeFactory Nodes { get; }
    private readonly ConditionalWeakTable<ActorBase, BlackboardAccessor> _accessors = [];

    public AIResources() => Nodes = new Chain(Factories);

    /// <summary>
    /// The accessor of an actor (+0x3c8), which all its AIs share. ActorBase::initialize (0x7100d2c054) makes it and, once every component has done its last step, has it note the game parameters.
    /// So it must not be asked for before <see cref="Component.PostInitialize"/>.
    /// </summary>
    public BlackboardAccessor AccessorOf(ActorBase actor) => _accessors.GetValue(actor, a =>
    {
        var parameters = new GameParameterFinder(a.Data); if (a.Data != null) parameters.LoadFor(GameParameterFinder.AIFiles(a.Data));
        return new(a.Get<ActorBlackboard>(ComponentSlots.Blackboard)?.Values, parameters);
    });

    private sealed class Chain(List<IAINodeFactory> all) : IAINodeFactory
    {
        public AIElement? CreateNode(AIContext context, AINode data) { foreach (var f in all) if (f.CreateNode(context, data) is { } n) return n; return null; }
        public AIAttachmentElement? CreateAttachment(AIContext context, AIAttachment data) { foreach (var f in all) if (f.CreateAttachment(context, data) is { } n) return n; return null; }
    }
}

/// <summary>For a node that wants to know when the actor starts over (the list at +0x1e0 of the controller).</summary>
public interface IAIResetListener { void OnReset(); }

/// <summary>For a node that takes messages while it runs (bit 5 of its flags) (the list at +0x1c8 of the controller).</summary>
public interface IAIMessageListener { bool OnMessage(in ActorMessage message); }

/// <summary>
/// engine::component::AIComponent: up to four AI files that the actor runs, each in its own part of the frame. This is the AI of things, and of what characters do beside their brain. The brain
/// itself (game::component::BSA) is another component.
/// </summary>
public class ActorAI(ActorBase actor, ActorComponent? data, AIResources resources) : AIComponent(actor, data)
{
    // the parts of the frame are 0 pre, 1 post, 2 after the sensors, 3 after the matrix
    private static readonly string[] Members = ["RootAIRef", "PostCalcAIRef", "PostSensorAIRef", "PostUpdateMatrix"];
    private readonly AIController?[] _controllers = new AIController?[4];

    /// <summary>By the part of the frame. Null: the actor has none for it.</summary>
    public IReadOnlyList<AIController?> Controllers => _controllers;

    /// <summary>postInitialize (0x710245bea4). Without a file for any part there will be no actor; that all are there is known since the actor was loaded.</summary>
    protected override bool Initialize(int? step) => step != null || Members.Any(m => Root(m) != null);

    private ActorFile? Root(string member) => Data?.Files.FirstOrDefault(f => f.AI != null && f.Member == member);

    /// <summary>0x710245c8e4: the nodes read their parameters now. Then each AI waits with its first command for the first step, whatever the command's name is.</summary>
    protected override void PostInitialize()
    {
        var system = Actor.Actors.System;
        for (int k = 0; k < 4; k++) if (Root(Members[k]) is { } root)
        {
            _controllers[k] = new(new()
            {
                Files = [root.AI!, .. Data!.Files.Where(f => f.Member == "Modules[]" && RootOf(f) == root).Select(f => f.AI!)], Factory = resources.Nodes, Actor = Actor, Random = system.Random,
                Shared = resources.AccessorOf(Actor).Find, Report = system.StandIns.Report,
            });
            _controllers[k]!.SetCommand("");
        }
    }
    private static ActorFile RootOf(ActorFile f) { while (f.NamedBy != null && f.Member == "Modules[]") f = f.NamedBy; return f; }

    /// <summary>
    /// AIControllerActor::calc (0x71007ddab8). While an event plays with the actor (EventPerformerComponent +0x84), it runs its own commands in the first AI and lets the others leave. That is part
    /// of the event performer.
    /// </summary>
    protected override void Calc(int part, float frames, float seconds) => _controllers[part]?.Calc(frames, seconds);

    protected override void Leave() { foreach (var c in _controllers) if (c?.Contexts[0].Slots.Any(s => s.State != AISlotState.Empty) == true) c.LeaveAll(); }

    /// <summary>onReset (0x7102adb2e4).</summary>
    protected override void Reset() { foreach (var c in _controllers) if (c != null) foreach (var x in c.Contexts) foreach (var e in x.Elements) if (e is IAIResetListener r) r.OnReset(); }

    /// <summary>onTransceiverMessage (0x7102adb37c): the first node that runs and says that it was for it ends the search.</summary>
    protected override bool OnMessage(in ActorMessage message)
    {
        foreach (var c in _controllers) if (c != null) foreach (var x in c.Contexts) foreach (var e in x.Elements)
            if (e is IAIMessageListener l && (e.Flags & AIElementFlags.IsRunning) != 0 && l.OnMessage(message)) return true;
        return false;
    }
}
