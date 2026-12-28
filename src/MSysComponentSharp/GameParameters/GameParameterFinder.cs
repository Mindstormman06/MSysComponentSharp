using System.Collections.Concurrent;
using System.Text;
using MSysROMSharp.Actor;
using MSysROMSharp.AI;
using MSysROMSharp.Hashing;
using MSysROMSharp.Param;

namespace MSysComponentSharp.GameParameters;

/// <summary>
/// engine::actor::BlackboardAccessor::getGameParameter (0x710093c19c): what a name in a class of parameters stands for on one actor. It is looked for in
/// <list type="number">
/// <item>the components that have parameters of this class themselves (<see cref="OfComponents"/>)</item>
/// <item>the actor's <see cref="GameParameterTable"/></item>
/// <item>the documents that the actor has loaded for anything else, if one of its AIs names the class (<see cref="LoadFor"/>)</item>
/// <item>the defaults of the class</item>
/// </list>
/// From the second place on, the first one that has the class decides, also if it has no such value.
/// </summary>
public sealed class GameParameterFinder(Actor? actor)
{
    private const int GameParameterTableSlot = 21, BSA = 43, MiasmaConversion = 103, PerceptionReceiver = 112;
    private const int MaxClasses = 0x100, MaxDocuments = 0x200, MaxPathBytes = 0x6000;

    private static readonly ParamType Base = Class("engine__actor__GameParameterBase"), Perception = Class("game__component__PerceptionReceiverParam");
    private static readonly uint Movement = Murmur3.Hash("game__bsa__MovementControlSequnceParameters"), Miasma = Murmur3.Hash("game__component__MiasmaConversionParam"), Receiver = Murmur3.Hash(Perception.Name);
    private static readonly Dictionary<uint, string> Senses = new()
    {
        [Murmur3.Hash("game__perception__SightParam")] = "SightParam", [Murmur3.Hash("game__perception__HearingParam")] = "HearingParam", [Murmur3.Hash("game__perception__TerrorParam")] = "TerrorParam",
        [Murmur3.Hash("game__perception__IntuitionParam")] = "IntuitionParam", [Murmur3.Hash("game__perception__SensorParam")] = "SensorParam",
    };
    private static ParamType Class(string name) => ParamSchema.Default.Find(name)!;

    // DummyGeneralFormatParamMgr: all actors share them
    private static readonly ConcurrentDictionary<string, ParamObject?> DefaultsByClass = new(StringComparer.Ordinal);

    private Dictionary<uint, GeneralFormatDocument> _loaded = [];

    /// <summary>What <see cref="LoadFor"/> found, by the hash of the class.</summary>
    public IReadOnlyDictionary<uint, GeneralFormatDocument> Loaded => _loaded;

    /// <summary>
    /// loadAIBlackboardDocuments (0x7100d2c75c), once the components of the actor are ready: remembers, for each class that the entries of <paramref name="files"/> name, the first
    /// document of it that the actor has loaded.
    /// </summary>
    /// <param name="files">The files of all AIs that the actor has by then, with their modules (getAIControllers, 0x7100c75c44). See <see cref="AIFiles"/>.</param>
    public void LoadFor(IEnumerable<AIFile> files)
    {
        var classes = files.SelectMany(f => f.Blackboard).Where(IsGameParameter).Select(e => Murmur3.Hash(ClassOf(e.FileName!) ?? "")).Distinct().Take(MaxClasses).ToHashSet();
        var found = new Dictionary<uint, GeneralFormatDocument>();
        if (actor != null && classes.Count > 0)
            foreach (var d in Documents(actor)) { if (found.Count == classes.Count) break; if (Murmur3.Hash(d.Type.Name) is var h && classes.Contains(h)) found.TryAdd(h, d); }
        _loaded = found;
    }

    /// <summary>The files of the AIs of the components AI, EventPerformer and BSA, for <see cref="LoadFor"/>.</summary>
    public static IEnumerable<AIFile> AIFiles(Actor actor) => new[] { 9, 18, BSA }.Select(i => actor.Slots[i]).OfType<ActorComponent>().SelectMany(c => c.Files).Select(f => f.AI).OfType<AIFile>();

    /// <summary>
    /// The documents that the actor has loaded, each once and before its own parents (resource::LoadCache, 0x71007e9fc8 and 0x71007e95f8). First come those that the components are made from, as
    /// all of them are waited for before the first step (GameComponentBase::getBlackboardTables, 0x7101586f90), then what each step loads. The components of the engine itself wait for theirs in
    /// a step, but no AI asks for a class of those.
    /// The game notes no more than 512, with 0x6000 bytes of paths (without the class and ".bgyml"). No actor of the game has that many, and none has two documents of a class that its AIs name and
    /// its table lacks.
    /// </summary>
    internal static IEnumerable<GeneralFormatDocument> Documents(Actor actor)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal); int bytes = 0;
        return All().Where(d =>
        {
            if (seen.Count == MaxDocuments || seen.Contains(d.ResourcePath)) return false;
            int size = Encoding.UTF8.GetByteCount(d.ResourcePath) - d.Type.Name.Length - "..bgyml".Length; if (bytes + size >= MaxPathBytes) return false;
            bytes += size + 1; return seen.Add(d.ResourcePath);
        });

        IEnumerable<GeneralFormatDocument> All()
        {
            foreach (var c in actor.Slots) if (c?.Document != null) foreach (var d in Family(c.Document)) yield return d;
            foreach (var (c, step) in actor.InitializeSteps)
            {
                foreach (var f in c.Files) if (f.Step == step && f.Document != null) foreach (var d in Family(f.Document)) yield return d;
                if (step == null) foreach (var g in c.GameParameters) if (g.Loaded != null) foreach (var d in Family(g.Loaded)) yield return d;
            }
        }
        static IEnumerable<GeneralFormatDocument> Family(GeneralFormatDocument d) => new[] { d }.Concat(d.NestedParents.Values.Append(d.ParentDocument).OfType<GeneralFormatDocument>().SelectMany(Family));
    }

    /// <summary>getGameParameter.</summary>
    /// <param name="name">See <see cref="ParamObject.GetProperty"/>.</param>
    /// <param name="file">A path whose last part is the name of the class with an extension: "GameParameters/game__bsa__MovementParam.gdyml".</param>
    /// <returns>Null: there is no such value.</returns>
    public ParamProperty? Find(string name, string file)
    {
        string? type = ClassOf(file); uint hash = Murmur3.Hash(type ?? "");
        if (OfComponents(hash)?.GetProperty(name) is { } own) return own;
        var document = actor?.Slots[GameParameterTableSlot] is { } table ? GameParameterTable.Find(table.GameParameters, hash) : null;
        return ((document ?? _loaded.GetValueOrDefault(hash))?.Param ?? (type == null ? null : Defaults(type)))?.GetProperty(name);
    }

    /// <summary>
    /// game::actor::BlackboardAccessor::getParamCustom (0x7100b73ea0): the parameters of the component BSA for its movement, those of the component PerceptionReceiver and each of its five senses, and
    /// those of the component MiasmaConversion. Null: this class is none of them, or the actor lacks the component.
    /// </summary>
    /// <exception cref="InvalidOperationException">The component BSA has no parameters for its movement. The game crashes when an AI asks for them.</exception>
    public ParamObject? OfComponents(uint hash)
    {
        if (actor == null) return null;
        if (hash == Movement && actor.Slots[BSA] is { } bsa)
            return bsa.Files.FirstOrDefault(f => f.Member.EndsWith("> MovementControlSeqParam", StringComparison.Ordinal))?.Document?.Param ?? throw new InvalidOperationException($"the actor {actor.Name} has no MovementControlSeqParam, which crashes the game");
        if ((hash == Receiver || Senses.ContainsKey(hash)) && actor.Slots[PerceptionReceiver]?.Document is { } d && d.Type.IsDerivedFrom(Perception))
            return hash == Receiver ? d.Param : d.Param.GetStruct(Senses[hash]);
        return hash == Miasma ? actor.Slots[MiasmaConversion]?.Document?.Param : null;
    }

    /// <summary>resource::LoadDummyGameParameter (0x71007b5b70): the class with nothing set. Null: the game has no such class of game parameters.</summary>
    public static ParamObject? Defaults(string type) => DefaultsByClass.GetOrAdd(type, n => ParamSchema.Default.Find(n) is { } t && t.IsDerivedFrom(Base) ? ParamObject.Defaults(t) : null);

    /// <summary>The name of the class in a path: between the last '/' and the last '.'. Null: there is none.</summary>
    public static string? ClassOf(string file)
    {
        if (Encoding.UTF8.GetByteCount(file) > 255) file = Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(file), 0, 255);
        int dot = file.LastIndexOf('.');
        return dot < 1 ? null : file[(file.LastIndexOf('/', dot) + 1)..dot];
    }

    /// <summary>An entry of an AI that takes its value from here, by the extension of its file.</summary>
    public static bool IsGameParameter(AIBlackboardEntry entry) => entry.FileName is { } f && f[(f.LastIndexOf('.') + 1)..] == "gdyml";
}
