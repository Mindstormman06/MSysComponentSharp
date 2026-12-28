using System.Diagnostics;
using MSysROMSharp.FileSystem;
using MSysROMSharp.Messages;
using MSysEngineSharp.Game;
using MSysEngineSharp.Game.Actors;
using MSysEngineSharp.Maps;
using MSysEngineSharp.Modules;
using MSysComponentSharp;

/// <summary>Makes the logic of every group in the maps with the nodes and blackboards of this library and lets it run for some frames. This looks for errors; there is nothing of the exe to compare with.</summary>
static class MapLogicCheck
{
    public static int Run(string[] args)
    {
        var s = new ModuleSystem(new ZeldaGameSystem(), ResourceSystem.OpenRomfs(args[1]), SystemRegion.America, SystemLanguage.English); s.Prepare(); var actors = ((ActorModule)s.Modules[ActorModule.Slot].Module!).Actors; _ = new ComponentLibrary(actors);
        var filler = ((ZeldaGameSystem)s.Game).MapFiller!; var map = ((BancModule)s.Modules[BancModule.Slot].Module!).Maps![0]; int maps = 0, groups = 0, logics = 0, nodes = 0, boards = 0, bad = 0, waits = 0; string root = args[1]; var time = Stopwatch.StartNew();
        foreach (string file in Directory.EnumerateFiles(Path.Combine(root, "Banc"), "*.bcett.byml.zs", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            string at = Path.GetRelativePath(root, file).Replace('\\', '/')[..^3]; var banc = s.Resources.LoadBanc(at); maps++; int n = 0;
            foreach (var g in banc.AIGroups)
            {
                try
                {
                    groups++; var made = (GameAIGroup)filler.CreateGroup(map, g, n++); if (made.Shared != null) boards++; if (made.Logic is not { } l) continue; logics++; nodes += l.Parts.Sum(p => p.Controller?.Contexts.Sum(c => c.Elements.Count) ?? 0);
                    l.Enter(1, 1 / 30f); for (int i = 0; i < 20; i++) { l.Update(1, 1 / 30f); made.Shared?.Synchronize(); } if (l.Waits != 0) waits++; l.Leave();
                }
                catch (Exception e) { if (bad++ < 8) Console.WriteLine($"{at} {g.Hash:x}: {e.GetType().Name} {e.Message} {e.StackTrace?.Split('\n').FirstOrDefault()}"); }
            }
        }
        Console.WriteLine($"{maps} maps, {groups} groups, {boards} with a blackboard, {logics} with logic of {nodes} nodes, {waits} of them wait, {bad} errors, {time.Elapsed.TotalSeconds:f0} s"); foreach (var (what, count) in s.StandIns.Used.OrderByDescending(x => x.Value).Take(30)) Console.WriteLine($"  {what} ({count})"); return bad == 0 ? 0 : 1;
    }
}
