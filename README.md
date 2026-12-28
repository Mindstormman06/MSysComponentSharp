# MSysComponentSharp

The parts that actors are made of, after the TotK 1.2.1 exe. .NET 10, no packages. It goes into [MSysEngineSharp](../MSysEngineSharp), which makes and runs the actors, and gets its files from
[MSysROMSharp](../MSysROMSharp). Both have to be in the folders next to this one. The plan with all stages is in [PLAN.md](PLAN.md).

**Built: the blackboard, the game parameters, the AI of actors with the logic of maps, the level of detail, and what is hidden by area and place** (stages 1 to 5). Which events begin and which signboards are there (stages 6 and 7) turned out to belong to the engine, and are in MSysEngineSharp. All other components are still the stand-ins of MSysEngineSharp.

## Use

```csharp
var game = new ZeldaGameSystem(); ComponentLibrary.Register(game.ModuleMgr);          // the modules of this library, before the engine makes them
var system = new ModuleSystem(game, ResourceSystem.OpenRomfs(romfs), SystemRegion.America, SystemLanguage.English);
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

## AI

`ActorAI` is the component "AI", which 1,677 actors have: up to four AI files, each in its own part of the frame. MSysEngineSharp runs them, and this library gives them their nodes, the blackboard and the game parameters. The brain of characters (`BSA`) is
another component and not built yet, so characters do only what they do beside it.

- **330 kinds of nodes** (`BasicNodes`), 22 of them only for the logic of maps. They are the ones that need nothing but numbers, places, blackboards and random numbers. The files of the game have 5,740 kinds, but these make up 31 of 100 nodes in them.
- **All other nodes** are stand-ins. They do nothing, and each kind is reported. A library that builds more of them puts its own `IAINodeFactory` into `ComponentLibrary.AI.Factories`.
- **It counts like the exe**: 32-bit numbers in the same order, very small ones become 0, and what is not a number takes the same branches.
- `IAIResetListener` and `IAIMessageListener` are for nodes that want to know when the actor starts over, or that take messages. What brings messages from one actor to another (`TransceiverModule`) is not built.

`ActorLogicNode` is the actor's end of the logic of its map: through its `Link`, AI nodes and other components read the inputs of the node that stands for the actor and write its outputs. Until the actor calculates, and once the map has taken its PreActor
back, the inputs have the defaults of the node's definition (`Logic/NodeDefinition`). Messages (0x7a200000 to 0x7a200009) can put other values in their place. The node `ExecuteLogicSetHoldingActor` needs the component that holds actors, and stays a stand-in.

One mistake of the exe is not copied to the bit: the file has the defaults of the four float inputs as text ("5"), the exe wants numbers, and so it takes what is left in memory, the upper half of an address. As a float that is less than 1e-42. Here it is 0.

Three actors of the game delete themselves right away now, because their AI says so: `SmokeBomb_Smoke` and two eye bolts that nothing is tied to.

It also does what looks like mistakes of the exe. Example: the input of a node with several sources and expressions gives each source its own copy of the expression.

## Level of detail

`LodModule` is module 36 of the game. Once per frame it looks at every actor and decides how much of it is calculated. `ActorLod` is its component in the actor.

- **What it looks at**: how far the actor is from the point five units in front of the camera, whether it is in the picture, whether something hides it, what it stands on or is tied to, and whether it moves.
- **What comes out**: an area (5 near to 1 far), a class (near, visible, hidden, far, out of the picture), and from these what is left out: the calculation, the cloth, the helper bones, the effects, the drawing. It also says how often the jobs of the actor run.
- **Turns.** So that nothing stands still forever, a few of the actors that wait get their turn in each frame: 5 for the calculation, and as many as the game sets for the cloth.
- **Links.** An actor that is carried does what the one that carries it does, up to the last one in the chain.
- **The rules of the game** (`LodRules`) go on top: enemies, characters with a brain, what is for sale, and the switch for crowded places.

What it needs from others:

- **Cameras** come from outside: put a `LodView` with place and `LodFrustum` into `LodModule.Calculation.Views`. Without one, nothing is ever left out, as in the exe.
- **Physics, models and effects** answer through the interfaces in `LodData.cs`, for which their components have to be made. Until then such a component counts as one that is there and has nothing to say, and that is reported.
- **The graphics chip** says whether something hides an actor (`MakeOcclusion`). Without it no answer ever comes, and then nothing counts as hidden.
- **The sequence of the game** switches it on (`SeqOneShotInitializeLODModule`). Before that, nothing is left out.

Nine kinds of AI nodes belong to it: six that hold their actor in full detail or allow less, a counter that does the same while it runs, and the two counters `QueryVFRCounter...`, which can take off the time that the actor was left out.

## What is hidden

Two managers of the scene leave out what the player can't see anyway.

**By area** (`AreaCulling`, `AreaCullingMgr` in the exe). The maps have 566 boxes with the name "AreaCulling", mostly houses, caves and ruins.

- An actor inside a box is hidden while the player is in none, or in one that is not joined to it. What stands outside is hidden while the player is deep inside a cave.
- Actors with a level of detail are not drawn then, and those with the parameter for it stop. All others stop at once, and go on when the area is shown.
- Where an actor belongs is looked up again only when it moved by more than a meter, and only in every tenth frame.
- During an event nothing stops, unless a step of the game asks for it (`RunsInEvents`, `StopsInEvents`).

**By place** (`SystemCulling`, `SystemCullingMgr`). A list in the exe of places, times, story flags and events, in which the forest, the sky, caves, cloth, dragons, the swarms of the miasma and single actors of the map are left out. The judge of the maps asks it before an
actor is made, and the level of detail gets from it how much cloth moves.

`ComponentLibrary.Culling` has both. What they need from others comes in through `Culling.World` (`ICullingWorld`): where the player and the camera are, and in which cave. Without it, the position is that of the search for actors, and that is reported. Which event runs comes from the event manager of MSysEngineSharp.

## Stand-ins

The library reports these through `ModuleSystem.StandIns` when they are used.

| Name | What the exe has there |
|---|---|
| "blackboard: values of the class ..." | Values with a class of their own (`bb::CustomTypeBase`, 20 classes), such as `AttackIdCustomType` or `HorseHarnessInfo`. They belong to the parts of the game that use them, which can add theirs to `BlackboardResources.CustomTypes`. Until then the entry is there and holds nothing |

| "AI: the node ...", "AI: the attachment ..." | A kind of node that is not built |
| "AI: the module ..., which is compiled into the exe" | 369 modules of the game are classes in the exe, and it does not look at their files |
| "AI: the blackboard of the animations" | Nodes can also write there. It belongs to the animations |
| "AI: the range of the weapon" | One setting of the distances |
| "level of detail: ILod... of ..." | A component of the actor that is not built and could say more about it |

| "culling: where the player is (PlayingInfoMgr), and the caves there" | Nobody supplied `Culling.World` |
| "culling: which cave an actor is in (WorldInfo)", "culling: the search for the cave that an actor is in" | The component `WorldInfo` and the shapes of caves, which physics looks up. The actor counts as one that is in no cave |
| "culling: the swarms of the miasma" | How many there are |
| "culling: what the maps say is not to be seen from a place (CullingModule)" | Tables in the files of the maps, which belong to the drawing |

Not there and not reported: the recorder for the developers (`BlackboardMgr`). The game switches it off.

## Limits

- **What the exe does not set.** A Vec3f or Vec3i of a map that has too few numbers takes what is on the stack. A "Reference" text that is an instance parameter reads what is in the memory (`BlackboardEntry.IsUnset`). Here the numbers are 0, and the text reads what was written. No table of the game has such a text.
- **An actor with tables but without a blackboard of its own** gets one from the game, whose info file is not in the romfs. It is not shared.
- **Pointers** are objects here, and null at the start.
- **ExecuteBlackboardSetString** lets the entry point to the text of its node. Here the entry gets the text itself. It would only make a difference if the node changed it later.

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

`--romactors` makes every actor of the romfs with this library, runs it for some frames and deletes it: 15,001 come, 368 have no files or files that the exe refuses, nothing wrong. 28 of them are signboards, which only wait, because nobody holds them here. This finds crashes, but there is nothing of the exe to compare with.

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

### AI

Against the exe's own nodes in the same emulator (`tools/Nodes`), without a difference:

| | |
|---|---|
| Single nodes | 289 kinds, each in small made-up files. In the end 209,000 cases with 20 million lines, some of them with values that are not numbers |
| The actor's end of the logic | 11 kinds of nodes with the exe's whole component: defaults from made-up files, messages, the start and the hand-over. 5,500 cases, 786,000 lines |
| Files of the game | All 3,840 whole AI files that have one of these kinds and that the emulator can run, with the exe's own nodes next to each other. The other nodes were stand-ins on both sides, which answer by chance |
| The same after stage 4 | 1,171 of these files, picked by chance, with the kinds of the level of detail as well. One file showed a mistake: a node may give any number of a blackboard as its result, and the exe asks about it with `1 << (result & 31)`, so that 34 counts as "success" |

The folder has a smaller recording of both. Eight kinds are only read, not compared, because they need more of the running game than the emulator has: `QueryAvoidDuplicationRandomChoice` (the clock), `QueryGenericGetCurrentSpStepRate`, `QueryGenericIsSleepOrReady`, and those
that delete or reset the actor or change its pause. The component around the nodes is only read too.

Two rounds of mistakes were planted. In the first, the small recordings in the folder noticed 43 of 60. One of the other 17 showed a gap: no case had a target right where the actor stands. That is tested now. The rest of what was not noticed, in both rounds, changes nothing (`<` instead of
`<=` where both sides give the same number), sits in the seven kinds that are not compared, or is so rare that only the large recordings notice it: two distances that apply while the target moves back into range.

`--romactors` runs every actor of the game with its AI.

### Level of detail

Against the exe's own code in the same emulator (`tools/LOD/lodreference.py`), without a difference:

| | |
|---|---|
| Made-up scenes | 25,500 with 113,000 frames: up to 14 actors with bodies, bones, cloth, links and events, up to 3 cameras, limits hit exactly, values that are not numbers. 29 values of each actor after each frame, and in which order they get their turn |
| Files of the game | All 178 files with parameters for it, read by the exe |
| The point in front of the camera | 4,000 |
| AI nodes | 9 kinds, 3,600 cases |

The folder has 700 of the scenes and all of the files and points.

45 mistakes were planted, and 36 were noticed. Two of the other nine change nothing. Two need more actors waiting for a turn than the values of the game allow. The last five are limits hit exactly and one deep chain of links; these were only compared by reading.

Only read, not compared: how `ActorLod` gets its values from the actor. That is where the one mistake was that the comparison could not show: a field of the PreActor was taken for its place in the renderer, but it says what the actor stands on. `--romactors` runs all actors with a camera that looks away: 13,116 of 14,186
leave out their calculation, and 125 pause because their file says so.

### How to run them

```
dotnet run --project tools/MSysComponentSharp.Verify -c Release -- --blackboard <romfs>
dotnet run --project tools/MSysComponentSharp.Verify -c Release -- --parameters <romfs>
dotnet run --project tools/MSysComponentSharp.Verify -c Release -- --nodes
dotnet run --project tools/MSysComponentSharp.Verify -c Release -- --logic <romfs>
dotnet run --project tools/MSysComponentSharp.Verify -c Release -- --maplogic <romfs>
dotnet run --project tools/MSysComponentSharp.Verify -c Release -- --lod <romfs>
```

The recordings hold data of the game, so this folder is not for the public. `blackboardreference.py`, `parameterreference.py`, `nodereference.py`, `gamenodes.py` and `lodreference.py` in `tools` say how to make them again.

### What is hidden

Against the exe's own code in the same emulator (`tools/Culling`), without a difference:

| | |
|---|---|
| Areas | 4,000 cases: the 566 areas of the game and made-up ones, maps that come and go, up to 640 areas at once, the player on the way in and out, caves |
| Places | 20,000 cases: positions at all limits in the list, times, story flags, 60 events |
| The decision for one actor | 2,500 cases with 450,000 answers: held by another, tied to a body, in an event, with and without a level of detail, already paused for another reason |

The folder has a smaller recording of each. 46 mistakes were planted, and all were noticed. The search for the cave and the neighbours of an area were given by chance on both sides.

`--game` goes from boot to the main field by the game's own sequence, with all components of this library, and walks to places with many areas. It showed no error. There is nothing of the exe to compare it with.
