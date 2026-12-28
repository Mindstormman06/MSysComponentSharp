# MSysComponentSharp

The parts that actors are made of, after the TotK 1.2.1 exe. .NET 10, no packages. It goes into [MSysEngineSharp](../MSysEngineSharp), which makes and runs the actors, and gets its files from
[MSysROMSharp](../MSysROMSharp). Both have to be in the folders next to this one. The plan with all stages is in [PLAN.md](PLAN.md).

**Stages 1 and 2 are built: the blackboard and the game parameters.** All others are still the stand-ins of MSysEngineSharp.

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

An AI of the actor sees the same values, at once, and the game parameters of the actor:

```csharp
new AIControllerArg { Files = files, Random = random, Shared = new BlackboardAccessor(board, parameters).Find }
```

A game parameter by the name and file that an AI has for it:

```csharp
var parameters = new GameParameterFinder(actor);        // null: no actor, only the defaults of the classes
parameters.LoadFor(GameParameterFinder.AIFiles(actor)); // before the first question
var life = parameters.Find("DistanceRun", "Work/Gdyml/game__bsa__ActionSeq_MoveToDefault.gdyml");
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

## Game parameters

Values of an actor's files that its AIs ask for by class and name. `GameParameterFinder` looks in this order, and the first file that it finds is the one that counts, also if it lacks the name:

1. **The components that keep theirs.** The movement and its control, the senses and the miasma. If they have no such value, it goes on.
2. **The table of the actor** (`GameParameterTable`). An entry whose file is missing or of a wrong class does not count.
3. **What the actor has loaded otherwise**: the files that its components are made from come first, then those of each step, each before its own parents.
4. **The defaults of the class**, which are in the exe.

A name can lead into a structure: `A/B`, `A.B`, `List[2]`, `Map{Key}`.

- **Angles are in radians.** 48 values are in degrees in the files, and the game hands them out in radians. 7 texts come as a number, their MurmurHash3. Both are done in MSysROMSharp (`ParamObject.GetProperty`), and only there: `MergedWithDefaults` has what is in the files.
- **A crash of the exe is an exception here**: the movement of an actor whose AI has none.
- **A name with `/` that leads into a list or map** crashes the exe. Here nothing is found.

## Stand-ins

The library reports these through `ModuleSystem.StandIns` when they are used.

| Name | What the exe has there |
|---|---|
| "blackboard: values of the class ..." | Values with a class of their own (`bb::CustomTypeBase`, 20 classes), such as `AttackIdCustomType` or `HorseHarnessInfo`. They belong to the parts of the game that use them, which can add theirs to `BlackboardResources.CustomTypes`. Until then the entry is there and holds nothing |

Not there and not reported: the recorder for the developers (`BlackboardMgr`). The game switches it off.

## Limits

- **What the exe does not set.** A Vec3f or Vec3i of a map that has too few numbers takes what is on the stack. A "Reference" text that is an instance parameter reads what is in the memory (`BlackboardEntry.IsUnset`). Here the numbers are 0, and the text reads what was written. No table of the game has such a text.
- **An actor with tables but without a blackboard of its own** gets one from the game, whose info file is not in the romfs. It is not shared.
- **Pointers** are objects here, and null at the start.

## Checked

### The blackboard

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

### Game parameters

Against the exe's own code in the same emulator (`tools/GameParameters/parameterreference.py`), without a difference:

| | |
|---|---|
| Actors of the game | All 1,476 different sets of parameters that its actors have, with all that their AIs ask for |
| Made-up actors | 700: tables with other files in them, with parents, with missing files, with several files of one class; made-up senses |
| Names | 2,400 documents asked by themselves: right names, spoiled names, and the made-up documents of MSysROMSharp with values that the game refuses |
| Compared | 260,182 answers, 131,705 of them values; 163,724 were read the way an AI reads them |

In 18 cases the exe crashes, and what this library answers there is not compared. In a movement without a brain it throws an exception instead.

50 mistakes were planted, and 48 of them were noticed in the end. One was in code that could never run, which is gone now. The last one leaves the parents out of the documents that an actor has loaded. No case shows it: a parent has the class of its child and comes after it, so it is never the
one that is found. What is left of it are the limits of that list (512 documents, 0x6000 bytes), which are read in the exe but not compared. No actor of the game reaches them.

### How to run them

```
dotnet run --project tools/MSysComponentSharp.Verify -c Release -- --blackboard <romfs>
dotnet run --project tools/MSysComponentSharp.Verify -c Release -- --parameters <romfs>
```

The recordings hold data of the game, so this folder is not for the public. `tools/BlackboardTables/blackboardreference.py` and `tools/GameParameters/parameterreference.py` say how to make them again.
