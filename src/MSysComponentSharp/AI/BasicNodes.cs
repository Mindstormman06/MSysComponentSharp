using MSysEngineSharp.AI;
using MSysROMSharp.AI;

namespace MSysComponentSharp.AI;

/// <summary>
/// The nodes that need nothing but the values of the AI, the blackboard of the actor and the actor's place. They are the classes of game::ai and engine::ai in the exe. One that is not here gives null,
/// and the runner puts a stand-in in its place and reports it.
/// </summary>
public sealed partial class BasicNodes : IAINodeFactory
{
    private static readonly Dictionary<string, Func<AIContext, AINode, AIElement>> Kinds = [];
    static BasicNodes() { AddMath(); AddValues(); AddActions(); AddSelectors(); AddLogic(); }

    /// <summary>The names of the classes that are here.</summary>
    public static IReadOnlyCollection<string> Names => Kinds.Keys;

    public AIElement? CreateNode(AIContext context, AINode data) => data.Flags.HasFlag(AINodeFlags.ModuleCaller) || !Kinds.TryGetValue(data.Name, out var make) ? null : make(context, data);
    public AIAttachmentElement? CreateAttachment(AIContext context, AIAttachment data) => null;

    private static void Values(string name, Runs runs, Func<ValueNode, Action?> bind) => Kinds.Add(name, (c, d) => new ValueNode(c, d, bind, runs));
    private static void Query(string name, Func<ValueNode, Action?> bind) => Values(name, Runs.Query, bind);
    private static void Plain(string name, Func<ValueNode, Action?> bind) => Values(name, Runs.Plain, bind);
    private static void OneShot(string name, Func<OneShotNode, Action> bind) => Kinds.Add(name, (c, d) => new OneShotNode(c, d, bind));
    private static void Selector(string name, Func<ChoiceNode, Func<bool, byte?>> bind) => Kinds.Add(name, (c, d) => new ChoiceNode(c, d, bind));
    /// <summary>One that begins a child anew if it is chosen again.</summary>
    private static void Again(string name, Func<ChoiceNode, Func<bool, byte?>> bind) => Kinds.Add(name, (c, d) => new ChoiceNode(c, d, bind, true));
}
