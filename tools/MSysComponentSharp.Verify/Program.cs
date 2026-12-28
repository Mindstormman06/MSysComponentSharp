// Compares MSysComponentSharp with what the TotK 1.2.1 exe did.
// usage: MSysComponentSharp.Verify --blackboard <romfs> [Blackboard-1.2.1.txt.gz]   every blackboard of tools/BlackboardTables/blackboardreference.py; exit code 1 if one differs
//        MSysComponentSharp.Verify --romactors <romfs>                              makes, runs and deletes every actor of the romfs with the components of this library
//        MSysComponentSharp.Verify --sets <romfs> <file>                            writes which tables the actors of the game have, for tools/BlackboardTables/blackboardreference.py
//        MSysComponentSharp.Verify --parameters <romfs> [Parameters-1.2.1.txt.gz]     every lookup of tools/GameParameters/parameterreference.py; exit code 1 if one differs
//        MSysComponentSharp.Verify --parametersets <romfs> <file>                   writes which parameters the actors of the game have and what their AIs ask for, for tools/GameParameters/parameterreference.py

if (args.Length > 1 && args[0] == "--blackboard") return BlackboardCheck.Run(args);
if (args.Length > 1 && args[0] == "--romactors") return RomActorCheck.Run(args);
if (args.Length > 2 && args[0] == "--sets") return BlackboardCheck.WriteSets(args);
if (args.Length > 1 && args[0] == "--parameters") return ParameterCheck.Run(args);
if (args.Length > 2 && args[0] == "--parametersets") return ParameterCheck.WriteSets(args);
Console.WriteLine("usage: --blackboard <romfs> [reference file] | --romactors <romfs> | --sets <romfs> <file> | --parameters <romfs> [reference file] | --parametersets <romfs> <file>"); return 2;
