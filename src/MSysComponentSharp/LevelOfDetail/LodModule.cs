using MSysEngineSharp.Actors;
using MSysEngineSharp.Modules;

namespace MSysComponentSharp.LevelOfDetail;

/// <summary>engine::lod::LODModule, module 36. Register it before the modules are made.</summary>
public sealed class LodModule(ModuleSystem system, ModuleInfo info) : LODModuleBase(system, info)
{
    private const uint CalcPause = 0x9f0b75e7;       // "Custom_ActorCalc"
    public LodCalculation Calculation { get; } = new();

    /// <summary>Whose processes count the frames. <see cref="ComponentLibrary"/> sets it.</summary>
    public ActorMgr? Actors { get; set; }

    public static void Register(ModuleMgr modules) => modules.Factories[Slot] = (s, i) => new LodModule(s, i);

    /// <summary>prepare_: nothing is left out until the sequence says so.</summary>
    public override void Prepare(PrepareArg arg) => Calculation.Modes |= LodModes.Off;
    public override void Calc(ModuleCalcArg arg) => Calculation.Calc((int)(Actors?.Processes.Frame ?? 0), arg.Pause.IsPaused(CalcPause));
    protected override void SetCalcSkip(bool enabled) => Calculation.Modes = enabled ? Calculation.Modes & ~LodModes.Off : Calculation.Modes | LodModes.Off;
}
