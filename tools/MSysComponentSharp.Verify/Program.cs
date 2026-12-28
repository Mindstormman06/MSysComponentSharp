// Compares MSysComponentSharp with what the TotK 1.2.1 exe did.
// usage: MSysComponentSharp.Verify --blackboard <romfs> [Blackboard-1.2.1.txt.gz]   every blackboard of tools/BlackboardTables/blackboardreference.py; exit code 1 if one differs
//        MSysComponentSharp.Verify --romactors <romfs>                              makes, runs and deletes every actor of the romfs with the components of this library
//        MSysComponentSharp.Verify --sets <romfs> <file>                            writes which tables the actors of the game have, for tools/BlackboardTables/blackboardreference.py

if (args.Length > 1 && args[0] == "--blackboard") return BlackboardCheck.Run(args);
if (args.Length > 1 && args[0] == "--romactors") return RomActorCheck.Run(args);
if (args.Length > 2 && args[0] == "--sets") return BlackboardCheck.WriteSets(args);
Console.WriteLine("usage: --blackboard <romfs> [reference file] | --romactors <romfs> | --sets <romfs> <file>"); return 2;
