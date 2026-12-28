# MSysComponentSharp

The parts that actors are made of, after the TotK 1.2.1 exe. .NET 10, no packages. It goes into [MSysEngineSharp](../MSysEngineSharp), which makes and runs the actors, and gets its files from
[MSysROMSharp](../MSysROMSharp). Both have to be in the folders next to this one. The plan with all stages is in [PLAN.md](PLAN.md).

**Stage 1 is built: the blackboard.** All others are still the stand-ins of MSysEngineSharp.

## Use

```csharp
var system = new ModuleSystem(new ZeldaGameSystem(), ResourceSystem.OpenRomfs(romfs), SystemRegion.America, SystemLanguage.English);
system.Prepare();
var actors = ((ActorModule)system.Modules[ActorModule.Slot].Module!).Actors;
var components = new ComponentLibrary(actors);          // before the first actor is made

var actor = actors.Create("Enemy_Bokoblin_Junior", out _)!;
var board = actor.Components.OfType<ActorBlackboard>().First().Values!;
board.Set(BlackboardType.Bool, "IsSoundNotice", true);  // false: it has no such value
int count = board.Get(BlackboardType.S32, "CurDamageCount", 0);
```

Values for one actor alone:

```csharp
var own = new OverwriteParams(4);
own.Add(BlackboardType.F32, "Physics_LinearSpeedY", 2f);
preActor.Overwrite = own;                               // for one that is asked for by name. What a map gives is in preActor.Dynamic
```

An AI of the actor sees the same values, at once:

```csharp
new AIControllerArg { Files = files, Random = random, Shared = new BlackboardAccessor(board, system.StandIns.Report).Find }
```

## The blackboard

- **20 kinds of values.** An actor has the tables of all its components in one blackboard. A name can come more than once: then the first one is read and written, and the others keep their start value.
- **Order of the start.** The tables, then "Dynamic" of the map, then `Overwrite`. An entry marked `IsInstanceParam` can only get another value there or when the actor is woken up. The setters say that they found it, but leave it alone.
- **Changes** counts each write, also if the value stays the same.
- **Texts** have room for 16 to 256 bytes and are cut to it, or are a reference to a text of any length.
- **Shared** (`IsSharedBlackboard`, 29 files of the game): `WriteShared` waits until the end of the frame, and the last value counts.

It also does what looks like mistakes of the exe:

- A start text that is too long reads "STRING COPY FAILED". Writing to it crashes the exe; here it is an exception.
- After 256 entries of a kind, the first place is used for all that follow.
- A 64-bit whole number of a map is also written into a U8 of the same name.
- A map can change 32 values of an actor. Those after that take the first place, one after the other, so the very first value and all but the last of them are lost.
- A color without a value is yellow.

## Stand-ins

The library reports these through `ModuleSystem.StandIns` when they are used.

| Name | What the exe has there |
|---|---|
| "blackboard: values of the class ..." | Values with a class of their own (`bb::CustomTypeBase`, 20 classes), such as `AttackIdCustomType` or `HorseHarnessInfo`. They belong to the parts of the game that use them, which can add theirs to `BlackboardResources.CustomTypes`. Until then the entry is there and holds nothing |
| "blackboard: game parameters of AIs" | `BlackboardAccessor::getGameParameter` (0x710093c19c), stage 2. The AI gets the value of its own file |

Not there and not reported: the recorder for the developers (`BlackboardMgr`). The game switches it off.

## Limits

- **What the exe does not set.** A Vec3f or Vec3i of a map that has too few numbers takes what is on the stack. A "Reference" text that is an instance parameter reads what is in the memory (`BlackboardEntry.IsUnset`). Here the numbers are 0, and the text reads what was written. No table of the game has such a text.
- **An actor with tables but without a blackboard of its own** gets one from the game, whose info file is not in the romfs. It is not shared.
- **Pointers** are objects here, and null at the start.

## Checked

Against the exe's own code in an emulator (`tools/BlackboardTables/blackboardreference.py`), without a difference:

| | |
|---|---|
| Tables of the game | All 847 different sets that its 13,643 actors with tables have |
| Made-up tables | 600: names that come twice, that are empty or too long, texts that do not fit, more than 256 entries of a kind, missing members |
| Compared | 150,416 values at the start with counters and flags, then 25,164 steps: set, get, write from a map, write from a list, reset, shared |

The writes into real tables are made up too. What a custom value does by itself is not compared, only when it is copied and reset.

Read in the exe, but not compared with a recording: that an actor is not made if a table is missing, and when the engine calls the component.

`--romactors` makes every actor of the romfs with this library, runs it for some frames and deletes it: 15,180 made, nothing wrong. This finds crashes, but there is nothing of the exe to compare with.

51 mistakes were planted in the library, one at a time. The made-up tables alone show 50 of them; the last one changes nothing in what the library does.

```
dotnet run --project tools/MSysComponentSharp.Verify -c Release -- --blackboard <romfs>
```

The recordings hold data of the game, so this folder is not for the public. `tools/BlackboardTables/blackboardreference.py` says how to make them again.
