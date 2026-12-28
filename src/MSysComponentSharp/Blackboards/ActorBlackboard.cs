using MSysEngineSharp.Actors;
using MSysROMSharp;
using MSysEngineSharp.AI;
using MSysROMSharp.Actor;
using MSysROMSharp.AI;
using MSysROMSharp.Byml;
using MSysROMSharp.FileSystem;
using MSysROMSharp.Param;

namespace MSysComponentSharp.Blackboards;

/// <summary>What the blackboards of all actors share.</summary>
public sealed class BlackboardResources(ResourceSystem resources)
{
    private readonly GeneralFormatCache _tables = new();
    /// <summary>The classes of custom values (GetCustomTypeList 0x7100e91d50), by the hash of their name in the exe. The library that has a class adds it here.</summary>
    public Dictionary<string, Func<IBlackboardCustomValue>> CustomTypes { get; } = [];
    /// <summary>Null: it is not there.</summary>
    internal GeneralFormatDocument? Table(string path, Actor actor)
    {
        try { lock (_tables) return resources.LoadGeneralFormat(RuntimePath.Format(path), actor.Pack, _tables) is { Type.Name: "engine__component__BlackboardParamTable" } d ? d : null; }
        catch (ResourceLoadException) { return null; }
    }
}

/// <summary>
/// engine::component::BlackboardComponent. Its blackboard has the tables of all components of the actor, not only its own. What it does not do: the recorder of the developers
/// (BlackboardMgr, +0x988 and +0x9a0 of the blackboard), which initialize switches off in the game.
/// </summary>
public class ActorBlackboard(ActorBase actor, ActorComponent? data, BlackboardResources resources) : BlackboardComponent(actor, data)
{
    /// <summary>+0x10. Null: the actor has no tables.</summary>
    public Blackboard? Values { get; private set; }

    /// <summary>initialize (0x710246ec10) asks for the files, postInitialize (0x71008874f0) makes the blackboard of them. If a table is missing, there will be no actor.</summary>
    protected override bool Initialize(int? step)
    {
        if (step != null || Actor.Data is not { BlackboardTables: { Count: > 0 } paths } files) return true;
        var tables = new List<GeneralFormatDocument>(); foreach (string p in paths) { if (resources.Table(p, files) is not { } t) return false; tables.Add(t); }
        bool shared = Data?.Document is { } info && (bool)info.MergedWithDefaults["IsSharedBlackboard"]!.Value!;
        Values = Make(tables, shared, name => { if (resources.CustomTypes.TryGetValue(name, out var make)) return make(); Actor.Actors.System.StandIns.Report($"blackboard: values of the class {name}"); return null; },
            Actor.PreActor?.Dynamic ?? default, Actor.PreActor?.Overwrite as OverwriteParams);
        return true;
    }

    /// <summary>The second half of postInitialize: the start values, then those of the map, then those of whoever asked for the actor. Only here may an instance parameter get another value.</summary>
    internal static Blackboard Make(IEnumerable<GeneralFormatDocument> tables, bool shared, Func<string, IBlackboardCustomValue?>? custom, ByamlIter dynamic, OverwriteParams? overwrite)
    {
        var b = new Blackboard(tables, shared, custom); b.ApplyDynamic(dynamic, direct: true); if (overwrite != null) b.Apply(overwrite, direct: true, references: false); return b;
    }

    /// <summary>updateSharedBlackboard (0x7102ae2fbc).</summary>
    protected override void PostCalc(float frames, ActorBase actor, in MSysEngineSharp.Actors.Transform transform) => Values?.Synchronize();
    protected override bool NeedsPostCalc => Values?.IsShared == true;
    protected override bool GetBool(string name) => Values?.GetBool(name) ?? false;
    /// <summary>onRequestCancelSleep (0x71011eb354).</summary>
    protected override void ResetValues(bool defaults, object? values)
    {
        if (defaults) Values?.ResetDefaults(); if (values is OverwriteParams o) Values?.Apply(o, direct: true);
    }
}

/// <summary>engine::actor::BlackboardAccessor: finds what the entries of an AI look at that have a file.</summary>
public class BlackboardAccessor(Blackboard? blackboard, Action<string>? report = null)
{
    /// <summary>For <see cref="AIControllerArg.Shared"/>. An entry with a <c>.gdyml</c> file is a game parameter. All others are the entry of the same name and kind in the blackboard of the actor.</summary>
    /// <returns>The memory itself, so the AI sees each change at once. Null: there is none, and the AI reads 0 or an empty text.</returns>
    public AICell? Find(AIBlackboardEntry entry) => IsGameParameter(entry) ? FindGameParameter(entry) : blackboard?.Find(TypeOf(entry.Type), entry.Name)?.Cell;

    /// <summary>getGameParameter (0x710093c19c): not built. The AI gets the value of its own file.</summary>
    protected virtual AICell? FindGameParameter(AIBlackboardEntry entry)
    {
        report?.Invoke("blackboard: game parameters of AIs"); var c = new AICell(entry.Type); if (entry.Default != null) c.Value = entry.Default; return c;
    }

    public static bool IsGameParameter(AIBlackboardEntry entry) => entry.FileName is { } f && f[(f.LastIndexOf('.') + 1)..] == "gdyml";
    public static BlackboardType TypeOf(AIType type) => type switch
    {
        AIType.String => BlackboardType.String, AIType.Int => BlackboardType.S32, AIType.Float => BlackboardType.F32, AIType.Bool => BlackboardType.Bool, AIType.Vector3 => BlackboardType.Vec3f, _ => BlackboardType.Pointer,
    };
}
