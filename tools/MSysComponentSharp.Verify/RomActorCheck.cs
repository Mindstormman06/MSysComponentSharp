using MSysComponentSharp.LevelOfDetail;
using System.Diagnostics;
using MSysROMSharp;
using MSysROMSharp.Actor;
using MSysROMSharp.FileSystem;
using MSysROMSharp.Messages;
using MSysEngineSharp.Actors;
using MSysEngineSharp.Game;
using MSysEngineSharp.Game.Actors;
using MSysEngineSharp.Modules;
using MSysEngineSharp.Processes;
using MSysComponentSharp;
using MSysComponentSharp.Blackboards;

/// <summary>Makes every actor of the romfs in the started game, lets it run and deletes it. This looks for errors in the library; there is nothing of the exe to compare with.</summary>
static class RomActorCheck
{
    public static int Run(string[] args)
    {
        var game = new ZeldaGameSystem(); ComponentLibrary.Register(game.ModuleMgr); var s = new ModuleSystem(game, ResourceSystem.OpenRomfs(args[1]), SystemRegion.America, SystemLanguage.English); s.Prepare(); var actors = ((ActorModule)s.Modules[ActorModule.Slot].Module!).Actors; _ = new ComponentLibrary(actors); var lod = ((LodModule)s.Modules[LODModuleBase.Slot].Module!).Calculation; const float h = 0.70710677f;       // a camera 100 units from the actors, which looks the other way
        lod.Views.Add(new("Main") { Position = new(0, 0, -105), Frustum = new([h, 0, h, 0, -h, 0, h, 0, 0, h, h, 0, 0, -h, h, 0], [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 100], 0.1f, 10000, 1) }); int boards = 0, entries = 0;
        int looked = 0, skipped = 0, autoPaused = 0; var why = new SortedDictionary<string, int>(); var areas = new SortedDictionary<string, int>(); int ends = 0, defaults = 0; var undefined = new SortedSet<string>(StringComparer.Ordinal); var inputs = new LogicInputs(s.Resources);
        var loader = new ActorLoader(s.Resources); var stops = new List<string>(); var not = new HashSet<string>(); var went = new HashSet<string>(); int missing = 0, refused = 0, bad = 0, no = 0, components = 0; var rates = new SortedDictionary<int, int>(); var results = new SortedDictionary<string, int>(); var all = actors.Infos!.Names.ToArray(); var clock = Stopwatch.StartNew(); void Wrong(string t) { if (bad++ < 20) Console.WriteLine($"WRONG: {t}"); }
        foreach (var part in all.Chunk(64))
        {
            var made = new List<ActorBase>(); var names = new Dictionary<ActorBase, string>(ReferenceEqualityComparer.Instance); int before = actors.Count, gone = refused + missing + stops.Count;
            foreach (string name in part)
            {
                bool sync = no++ % 2 == 0; ActorCreateResult r; ActorBase? a = null;
                try { if (sync) a = actors.Create(name, out r); else r = actors.RequestCreate(name, new() { OnCreated = x => { made.Add(x); names[x] = name; } }); } catch (Exception e) { Wrong($"{name}: {e.GetType().Name} {e.Message}"); continue; }
                string t = r.ToString(); results[t] = results.GetValueOrDefault(t) + 1; if (a != null) { made.Add(a); names[a] = name; } bool none = (actors.Infos.Find(name)!.Flags & MSysROMSharp.Actor.ActorInfoFlags.IsNotCreatePreActor) != 0; if (none) refused++; if (none && r != ActorCreateResult.NotInTable) Wrong($"{name}: {r}"); if (none) continue;
                // the exe makes nothing of these either: initializeActor_ gives up
                Actor? data = null; try { data = loader.Load(name); } catch (ResourceNotFoundException) { } if (data == null) { missing++; not.Add(name); if (a != null) Wrong($"{name}: made without files"); continue; }
                if (data.Refusals.Count > 0) { not.Add(name); stops.Add($"{name}: {string.Join("; ", data.Refusals)}"); if (a != null) Wrong($"{name}: made although {data.Refusals[0]}"); continue; }
                if (r != ActorCreateResult.Ok) Wrong($"{name}: {r}");
            }
            try
            {
                for (int i = 0; i < 6; i++) { lod.Modes = 0; s.RunFrame(); }
                foreach (var a in made.OfType<ActorBase>()) if (a.State == ProcessState.Calc && a.GetComponent(ComponentSlots.LOD) is ActorLod { State: { } l }) { looked++; string k = $"area {l.Area}"; areas[k] = areas.GetValueOrDefault(k) + 1; if ((l.Skips & LodSkips.Calc) != 0) skipped++; else { k = $"{l.Flags & (LodFlags.CanSkipCalc | LodFlags.CalcsNow | LodFlags.ChildNeedsCalc | LodFlags.Needed)} class {l.Class} demand {l.Demand:x} {l.HasCalculated}"; why[k] = why.GetValueOrDefault(k) + 1; } }
                foreach (var a in made)
                {
                    string name = names[a]; if (not.Contains(name)) { if (a.State != ProcessState.Deleted) Wrong($"{name}: {a.State}, and it should not be there"); continue; }
                    // some have an AI that deletes them soon
                    if (a.State == ProcessState.Deleted && loader.Load(name)!.Components.Any(c => c.Name == "AI" && c.Files.Any(f => f.AI?.Nodes.Any(n => n.Name.StartsWith("OneShotGenericDelete")) == true))) { went.Add(name); continue; }
                    bool pauses = a.GetComponent(ComponentSlots.LOD) is ActorLod { State.Parameters.IsAutoPause: true }; if (pauses) autoPaused++;       // the LOD component pauses these
                    bool alone = actors.Infos.HasTag(name, "CraftSignboard_Signboard");      // a signboard waits for its person, and here nobody holds it
                    if (a.State != (alone ? ProcessState.Ready : pauses ? ProcessState.Pause : ProcessState.Calc)) Wrong($"{name}: {a.State} after 6 frames"); components += a.Components.Count(); if (a.Components.OfType<ActorLogicNode>().FirstOrDefault() is { Data: { } d }) { ends++; if (inputs.Of(LogicInputs.NameOf(d.Reference)) is { } l) defaults += l.Count; else undefined.Add(LogicInputs.NameOf(d.Reference)); } var own = a.Components.OfType<ActorBlackboard>().FirstOrDefault(); if (own?.Values is { } v) { boards++; for (var t = BlackboardType.String; t <= BlackboardType.Custom; t++) entries += v[t].Count; } if (a.Data!.BlackboardTables.Count > 0 != (own?.Values != null)) Wrong($"{name}: blackboard"); if (a is GameActor g) rates[g.TimeRateTarget] = rates.GetValueOrDefault(g.TimeRateTarget) + 1; if (!a.RequestDelete(0)) Wrong($"{a.Name}: does not go");
                }
                for (int i = 0; i < 6; i++) s.RunFrame();
            }
            catch (Exception e) { Wrong($"{part[0]}...: {e}"); break; }
            if (made.Count(a => !not.Contains(names[a])) + refused + missing + stops.Count - gone != part.Length) Wrong($"{part[0]}...: {made.Count} of {part.Length} made"); if (actors.Count != before) Wrong($"{part[0]}...: {actors.Count - before} actors are left");
        }
        Console.WriteLine($"level of detail: {looked} actors looked at, {skipped} leave out their calculation, {autoPaused} pause by themselves; {string.Join(", ", areas.Select(a => $"{a.Key}: {a.Value}"))}");
        foreach (var (k, n) in why.OrderByDescending(w => w.Value).Take(8)) Console.WriteLine($"    {n}: {k}");
        Console.WriteLine($"{no} actors with {components} components, {boards} blackboards with {entries} values, {bad} wrong, {clock.Elapsed.TotalSeconds:0} s; {string.Join(", ", results.Select(r => $"{r.Key} {r.Value}"))}; time rates {string.Join(", ", rates.Select(r => $"{(TimeRateTarget)r.Key} {r.Value}"))}"); 
        Console.WriteLine($"{ends} with an end of the logic, {defaults} defaults; without a definition: {(undefined.Count == 0 ? "none" : string.Join(", ", undefined))}");
        Console.WriteLine($"deleted by their own AI: {string.Join(", ", went.Order(StringComparer.Ordinal))}");
        Console.WriteLine($"not to be made: {refused} by their info, {missing} without files, {stops.Count} that the exe refuses: {string.Join(" | ", stops)}");
        Console.WriteLine($"stand-ins used: {s.StandIns.Used.Count(u => !u.Key.StartsWith("actors: component"))}, and {s.StandIns.Used.Count(u => u.Key.StartsWith("actors: component"))} kinds of components");
        foreach (var (n, c) in s.StandIns.Used) if (n.StartsWith("blackboard") || n.StartsWith("GameActor") || n.StartsWith("actors:") && !n.StartsWith("actors: component")) Console.WriteLine($"  {n} ({c})");
        return bad == 0 ? 0 : 1;
    }
}
