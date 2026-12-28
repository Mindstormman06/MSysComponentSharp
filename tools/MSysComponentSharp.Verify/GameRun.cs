using System.Numerics;
using MSysROMSharp.FileSystem;
using MSysROMSharp.Hashing;
using MSysROMSharp.Messages;
using MSysEngineSharp.Actors;
using MSysEngineSharp.Game;
using MSysEngineSharp.Game.Actors;
using MSysEngineSharp.Game.Sequence;
using MSysEngineSharp.GameData;
using MSysEngineSharp.Modules;
using MSysEngineSharp.Processes;
using MSysEngineSharp.Scenes;
using MSysComponentSharp;
using MSysComponentSharp.LevelOfDetail;

/// <summary>--game: goes by the game's own main sequence to the main field, with the components of this library, and walks to places with areas that hide what is in them. This looks for errors; there is nothing of the exe to compare with.</summary>
static class GameRun
{
    public static int Run(string[] args)
    {
        const string leaves = "Dm_OP_0002"; var inputs = new SequenceInputs { HasSave = true, PressedButton = s => s switch { "Title_00" => "Pa_Button_00", "SystemLoadList_00" => "Pa_DataFileButton_01", "SystemSaveLoad_00" => "Pa_CheckButton_00", _ => null }, EventLength = _ => 30 };
        var sequence = new MainSequence(inputs); var game = new ZeldaGameSystem { MainSequence = sequence }; ComponentLibrary.Register(game.ModuleMgr); var system = new ModuleSystem(game, ResourceSystem.OpenRomfs(args[1]), SystemRegion.America, SystemLanguage.English); system.Prepare();
        var actors = ((ActorModule)system.Modules[ActorModule.Slot].Module!).Actors!; var library = new ComponentLibrary(actors); var data = ((GameDataModule)system.Modules[GameDataModule.Slot].Module!).Manager!;
        if (system.Modules[LODModuleBase.Slot].Module is LodModule lod) lod.Calculation.Modes = 0;
        if (data.TryGetStruct(Murmur3.Hash("CaptionData"), out var caption)) data.Set(GameDataType.Int, caption, Murmur3.Hash("SelectedSavePathIndex"), 0);
        inputs.LoadSaveData = (_, _) => data.Set(GameDataType.String64, Murmur3.Hash("Sequence_CurrentBanc"), "MainField"); inputs.EventEnded = e => { if (e == leaves) data.Set(GameDataType.String64, Murmur3.Hash("Sequence_ReservedNextBanc"), "MainField"); };
        bool main = false; int reached = -1; sequence.NodeEntered += n => main |= n.Context.File.Name == "MainUpdate.module";
        for (int k = 0; k < 3000 && (reached < 0 || k < reached + 60); k++) { main = false; system.RunFrame(0); if (reached < 0 && main && sequence.MapPath.Contains("/MainField.")) reached = k; }
        Console.WriteLine(reached < 0 ? "main field: not reached" : $"main field: in frame {reached}, {library.Culling.Areas?.CaveCount} caves with a distance"); if (reached < 0) return 1;

        // places: the first is where the most areas are near
        string World() { var all = actors.Processes.All.OfType<GameActor>().ToArray(); var c = library.Culling; int In(LodGameFlags f) => all.Count(a => a.Get<ActorLod>(ComponentSlots.LOD)?.State is { } s && (s.GameFlags & f) != 0);
            return $"{c.Areas?.Count} areas, {c.Areas?.Active.Count} shown, {all.Length} actors, {all.Count(a => a.AreaPlace != null)} have looked, {In(LodGameFlags.IsInHiddenArea)} in a hidden area, {all.Count(a => ((uint)a.Flags & 0x1000) != 0)} paused for it, bits {c.Places?.Bits}, state {c.Places?.State}"; }
        foreach (var at in args.Length > 2 ? args[2..].Select(P) : [new(-255, 125, 140), new(-255, 125, 400), new(-255, 125, 140), new(-1000, 200, 800)])
        {
            game.PresenceJudge!.SetPosition(0, at); var time = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 400; i++) system.RunFrame(0); Console.WriteLine($"{at}: {World()}; {time.ElapsedMilliseconds} ms");
        }
        foreach (string s in system.StandIns.Used.Keys.Where(k => k.StartsWith("culling", StringComparison.Ordinal) || k.Contains("brain") || k.Contains("ulling")).Order(StringComparer.Ordinal)) Console.WriteLine("  stand-in: " + s);
        return 0;
    }
    static Vector3 P(string s) { var v = s.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); return new(v[0], v[1], v[2]); }
}
