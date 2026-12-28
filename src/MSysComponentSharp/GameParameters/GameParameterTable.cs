using MSysEngineSharp.Actors;
using MSysROMSharp.Actor;
using MSysROMSharp.Param;

namespace MSysComponentSharp.GameParameters;

/// <summary>engine::component::GameParameterTableComponent: the parameter documents of an actor (<c>.game__*__*.bgyml</c> files), to find by the class they are of.</summary>
public class GameParameterTable(ActorBase actor, ActorComponent? data) : Component(actor, data)
{
    /// <summary>What the table names, in the order of the hash of the class (loadComponents, 0x7100e89018). A document that is missing or no game parameter is in there with the hash 0.</summary>
    public IReadOnlyList<ActorGameParameter> Entries => Data?.GameParameters ?? [];

    /// <summary>The first step asks for the table. In the second one (0x7100d5641c) and the last one (0x7100e88f58) there will be no actor if it is missing. Missing documents that it names do not matter.</summary>
    protected override bool Initialize(int? step) => step == 0 || Data?.Document != null;

    /// <summary>getGameParameter (0x7100ade144), by the MurmurHash3 of the name of the class. Null: the actor has none.</summary>
    public GeneralFormatDocument? Find(uint hash) => Find(Entries, hash);

    /// <summary>The same search, which decides which of two documents of one class is found.</summary>
    internal static GeneralFormatDocument? Find(IReadOnlyList<ActorGameParameter> entries, uint hash)
    {
        if (entries.Count == 0) return null;
        int from = 0, to = entries.Count - 1;
        while (from < to)
        {
            int at = (from + to) / 2; uint h = entries[at].Hash;
            if (h == hash) return entries[at].Document;
            if (h < hash) from = at + 1; else to = at - 1;
        }
        return entries[from].Hash == hash ? entries[from].Document : null;
    }
}
