// Compares MSysComponentSharp with what the TotK 1.2.1 exe did.
// usage: MSysComponentSharp.Verify --blackboard <romfs> [Blackboard-1.2.1.txt.gz]   every blackboard of tools/BlackboardTables/blackboardreference.py; exit code 1 if one differs
//        MSysComponentSharp.Verify --romactors <romfs>                              makes, runs and deletes every actor of the romfs with the components of this library
//        MSysComponentSharp.Verify --sets <romfs> <file>                            writes which tables the actors of the game have, for tools/BlackboardTables/blackboardreference.py
//        MSysComponentSharp.Verify --parameters <romfs> [Parameters-1.2.1.txt.gz]     every lookup of tools/GameParameters/parameterreference.py; exit code 1 if one differs
//        MSysComponentSharp.Verify --parametersets <romfs> <file>                   writes which parameters the actors of the game have and what their AIs ask for, for tools/GameParameters/parameterreference.py

//        MSysComponentSharp.Verify --nodes [Nodes-1.2.1.txt.gz] [case out]           the nodes of AIs in made-up files (tools/Nodes/nodereference.py) and in files of the game (gamenodes.py); exit code 1 if one differs
//        MSysComponentSharp.Verify --nodekinds <file>                               writes the names of the nodes that the library has, for tools/Nodes/nodereference.py

//        MSysComponentSharp.Verify --logic <romfs> [Logic-1.2.1.txt.gz] [case out]    the logic of maps (tools/Nodes/logicreference.py), in files of the game and in made-up ones; exit code 1 if one differs
//        MSysComponentSharp.Verify --maplogic <romfs>                               makes the logic of all groups in the maps with the nodes of this library and lets it run
//        MSysComponentSharp.Verify --logickinds <romfs> <kinds.txt> <tags.json>       writes the names of the logic nodes that the library has, and the tags of all, for tools/Nodes/logicreference.py
//        MSysComponentSharp.Verify --lod [romfs] [Lod-1.2.1.txt.gz]                 the level of detail (tools/LOD/lodreference.py); with the romfs also its parameter files; exit code 1 if anything differs
//        MSysComponentSharp.Verify --cull [Cull-1.2.1.txt.gz]                       what is hidden (tools/Culling/cullreference.py); exit code 1 if anything differs
//        MSysComponentSharp.Verify --game <romfs> [x,y,z ...]                       plays the main sequence up to the main field and walks to these places with the components of this library
//        MSysComponentSharp.Verify --cullareas <romfs> <file>                       writes the areas of the maps, for tools/Culling/cullreference.py

if (args.Length > 1 && args[0] == "--game") return GameRun.Run(args);
if (args.Length > 0 && args[0] == "--cull") return CullCheck.Run(args);
if (args.Length > 2 && args[0] == "--cullareas") return CullCheck.WriteAreas(args);
if (args.Length > 0 && args[0] == "--nodes") return NodeCheck.Run(args);
if (args.Length > 0 && args[0] == "--lod") return LodCheck.Run(args);
if (args.Length > 1 && args[0] == "--nodekinds") { File.WriteAllLines(args[1], MSysComponentSharp.AI.BasicNodes.Names.Order(StringComparer.Ordinal)); return 0; }
if (args.Length > 3 && args[0] == "--logickinds") return LogicCheck.WriteKinds(args);
if (args.Length > 1 && args[0] == "--logic") return LogicCheck.Run(args[1..]);
if (args.Length > 1 && args[0] == "--blackboard") return BlackboardCheck.Run(args);
if (args.Length > 1 && args[0] == "--maplogic") return MapLogicCheck.Run(args);
if (args.Length > 1 && args[0] == "--romactors") return RomActorCheck.Run(args);
if (args.Length > 2 && args[0] == "--sets") return BlackboardCheck.WriteSets(args);
if (args.Length > 1 && args[0] == "--parameters") return ParameterCheck.Run(args);
if (args.Length > 2 && args[0] == "--parametersets") return ParameterCheck.WriteSets(args);
Console.WriteLine("usage: --blackboard <romfs> [reference file] | --romactors <romfs> | --sets <romfs> <file> | --parameters <romfs> [reference file] | --parametersets <romfs> <file> | --nodes [reference file] | --nodekinds <file>"); return 2;
