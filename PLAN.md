# MSysComponentSharp: plan

`MSysComponentSharp` is a working name. All 7 stages are built and checked; see [README.md](README.md). Addresses are for the TotK 1.2.1 exe, base 0x7100000000.

## What it is

The parts that actors are made of (`engine::component::`, `game::component::`), as far as they need no physics, animation, drawing or sound. [MSysEngineSharp](../MSysEngineSharp) makes the actors and calls their components, but
has stand-ins for most of them. This library puts real ones in their place, one by one. Files are read by [MSysROMSharp](../MSysROMSharp).

## Rules

1. Every behaviour comes from the exe. Nothing is guessed, and there are no options the game lacks.
2. Something the exe does that is not built yet is a named stand-in. It is listed in the README, and the library reports it when it is used.
3. A component goes in through `ActorMgr.RegisterComponent`. What the engine asks of it are the methods it has there already. Where one is missing, it is added there.
4. Each stage is compared with recordings of the exe's own code before the next one starts, on the files of the game and on made-up ones. Then mistakes are planted to see whether the comparison notices them.

## Stages

### 1. The blackboard (done)

The values of an actor by name. It comes first because the others read and write it: AI, events, maps and other components.

- Made from the tables of all components of the actor, then the values of the map, then those of whoever asked for the actor.
- Reading and writing by name and by hash, with the counters of changes and the rules for instance parameters. Going back to the start values.
- Shared blackboards: what other actors write waits until the end of the frame.
- What the entries of an AI look at. The AI files have 21,391 entries, and 11,335 of them take their value from outside. For 3,051 that is the blackboard.

### 2. Game parameters (done)

The other 8,284 entries of the AI files: values of `.gdyml` files, of 255 classes. Without them most AIs run with the numbers of their own files, so this was the largest gap that was left.

- The `GameParameterTable` component: which parameters an actor has, and finding one by the hash of its class.
- The order in which `getGameParameter` (0x710093c19c) looks: some components of the actor that keep their own (0x7100b73ea0: movement, senses, miasma), its table, all else that the actor has loaded, and the defaults of the class.
- Names that lead into a structure (`TypedParam::getProp`), and the values that it converts: degrees to radians, and texts to their hash.
- The components of the first step are not built yet, but their files are read, and that is all this needs. So there is no stand-in.

### 3. AI and Logic (done)

- The AI component: makes the runner of MSysEngineSharp with the accessor of stages 1 and 2, and runs it in its places in the frame.
- The logic of maps (`ActorLogic`): 22 kinds of nodes that the game has only there, and the blackboard that the actors of a group share. The runner for it and the binders to the actors are in MSysEngineSharp. All 6,631 groups with logic run.
- `ActorLogicNode`: the actor's end of that logic, with the 11 kinds of AI nodes that go through it.
- The nodes that act on physics, animation and so on stay stand-ins. Nodes that only read and write blackboards can be built here.

It needs both stages before it. After it, actors decide things by themselves for the first time.

### 4. Level of detail (done)

- The LOD component (0x7100a2a604, 0x7100d39708) and the module that decides for all actors (`LODModule::calc`, 0x710077fa74): how far away an actor counts as simple, and in which frames its jobs run then.
- The rules of the game on top (`game::lod::LODCallback`), and the AI nodes that switch it.
- Physics, models, effects, cameras and the graphics chip answer through interfaces. The libraries that build them fill these in.

### 5. Areas that cull (done)

- Which actors an area hides (`AreaCullingMgr`), and the list of places where the game leaves things out (`SystemCullingMgr`).
- Neither asks the physics. Only which cave an actor is in comes from there, and is a stand-in.
- The connection to the actors, the maps, the scene and the level of detail.

### 6. Requests of events (done)

How the event manager ranks the requests of actors for an event, and what becomes of those that lose. It turned out that the manager runs the main sequence and the maps as well, and that none of it needs the blackboard. So it is in MSysEngineSharp (`EventMgr`, `EventMemberMgr`). This library asks it: areas that cull, level of detail, and the logic of maps.

What happens in an event is not part of this stage. Neither are the AI nodes with which an actor asks for one.

### 7. Signboards (done)

`CraftSignboardMgr`: only one person with a signboard is there at a time, and after them nobody else comes for a minute. `GameActor` and the main sequence ask it directly, so it is in MSysEngineSharp too.

### Later: the brain, and messages

Both came up while stage 3 was built, and are stages of their own.

- **The brain of characters** (`game::component::BSA`): 1,218 actors with 3,961 AI files. It chooses between actions, and the AI component only does what goes on beside it.
- **Messages between actors** (`engine::transceiver::TransceiverModule`, 0x71011d2858): a queue that is emptied once per frame (0x71012c1304). `GameActor` answers some messages itself (0x710127cbd8) and gives the others to its components, one after the other, until one takes it.

### Later: the pause for loading

`LoadingPauseMgr` stops the game while something important near the player is missing (update: 0x7100fcd874). Groups of actors tell it so (the ends of 0x7100c0f284 and 0x71013eee08, with rules about many single places), and so do the map loader, the equipment and the
arrows. It is a manager of the scene, so it fits MSysEngineSharp better than here. Until then the scene reports it as a stand-in, and the game never stops for loading.

## Not here

Physics, animation, models, effects, sound, the camera and the player's own movement. Each is a library of its own, and registers its components the same way.
