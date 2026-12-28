using MSysComponentSharp.Blackboards;
using MSysEngineSharp.Actors;
using MSysEngineSharp.AI;
using MSysEngineSharp.Processes;
using MSysEngineSharp.Systems;
using MSysROMSharp.AI;
using MSysROMSharp.Hashing;
using MSysROMSharp.Actor;

namespace MSysComponentSharp.AI;

// Values that come from the actor, from blackboards, or from other values.
public sealed partial class BasicNodes
{
    private static void AddValues()
    {
        // ---- one of two values, and values as they are
        Query("QuerySelectF32ByBool", n => { var c = n.B("Bool"); var a = n.F("A"); var b = n.F("B"); var o = n.OF("F32"); return () => o.Set((c.Bool ? a : b).F); });
        Query("QuerySelectVector3fByBool", n => { var c = n.B("Bool"); var a = n.V("A"); var b = n.V("B"); var o = n.OV("Vector"); return () => o.Set((c.Bool ? a : b).V); });
        Query("QuerySelectBoolByBool", n => { var c = n.B("Bool"); var a = n.B("A"); var b = n.B("B"); var o = n.OB("Bool"); return () => o.Set((c.Bool ? a : b).Bool); });
        Query("QuerySelectS32ByBool", n => { var c = n.B("Bool"); var a = n.I("TrueValue"); var b = n.I("FalseValue"); var o = n.OI("S32"); return () => o.Set((c.Bool ? a : b).Int); });
        Query("QuerySelectTargetSlotsByBool", n => { var c = n.B("Bool"); var a = n.I("True"); var b = n.I("False"); var o = n.OI("Result"); return () => o.Set((c.Bool ? a : b).Int); });
        Query("QuerySelectStringByBool", n => { var c = n.B("Bool"); var a = n.S("A"); var b = n.S("B"); var o = n.OS("String"); return () => o.Set((c.Bool ? a : b).String); });
        Query("QuerySelectMatrix33fByBool", n => { var c = n.B("Bool"); var a = n.P("A"); var b = n.P("B"); var o = n.OP("Mat33F"); return () => o.Point((c.Bool ? a : b).Pointer); });
        Query("QueryGetBoolSimple", n => { var a = n.B("Bool"); var o = n.OB("Bool"); return () => o.Set(a.Bool); });
        Plain("QueryF32OutputBoundValue", n => { var a = n.PF("BoundValue"); var o = n.OF("Output"); return () => o.Set(a.F); });
        Query("QueryGenericOutputS32", n => { var a = n.PI("Output"); var o = n.OI("S32"); return () => o.Set(a.Int); });
        // it writes its value when it is entered, and only then
        Values("QueryGenericOutputString", Runs.Plain, n => { var a = n.PS("Output"); var o = n.OS("String"); return () => { if (!n.IsEntered) o.Set(a.String); }; });

        // ---- true and false
        Query("QueryInvertBool", n => { var a = n.B("Bool"); var o = n.OB("Bool"); return () => o.Set(!a.Bool); });
        Query("QueryLogicalConjunction", n => { var a = n.B("ValueA"); var b = n.B("ValueB"); var o = n.OB("Result"); return () => o.Set(a.Bool && b.Bool); });
        Query("QueryLogicalDisjunction", n => { var a = n.B("ValueA"); var b = n.B("ValueB"); var o = n.OB("Result"); return () => o.Set(a.Bool || b.Bool); });
        Query("QueryExclusiveDisjunction", n => { var a = n.B("ValueA"); var b = n.B("ValueB"); var o = n.OB("Result"); return () => o.Set(a.Bool != b.Bool); });
        Query("QueryGenericMultiBool", n => { var mode = n.PI("Mode"); var a = n.Inputs(AIType.Bool, "MultiBool"); var o = n.OB("Bool"); return () => o.Set(Together(a, mode.Int)); });
        Query("QueryGenericBooleanOperation", n => { var mode = n.PI("Mode"); var a = n.Inputs(AIType.Bool, "MultiBool"); var o = n.OB("Result"); return () => o.Set(Together(a, mode.Int)); });
        Query("QueryF32InRange", n => { var a = n.F("A"); var b = n.F("B"); var v = n.F("Input"); var o = n.OB("Bool"); return () => o.Set(a.F <= v.F && v.F <= b.F); });

        // ---- other kinds of numbers
        Query("QueryInvertF32", n => { var a = n.F("F32"); var o = n.OF("F32"); return () => o.Set(-a.F); });
        Query("QueryInvertF32WithBool", n => { var a = n.F("F32"); var c = n.B("IsReverse"); var o = n.OF("F32"); return () => o.Set(c.Bool ? -a.F : a.F); });
        Query("QueryInvertVector3fWithBool", n => { var c = n.B("Bool"); var a = n.V("Vector"); var o = n.OV("Vector"); return () => o.Set(c.Bool ? -a.V : a.V); });
        Plain("QueryGenericCastS32ToF32", n => { var a = n.I("Input"); var o = n.OF("Output"); return () => o.Set((Real)a.Int); });
        Plain("QueryGenericCastF32ToS32", n => { var a = n.F("Input"); var o = n.OI("Output"); return () => o.Set((int)(float)a.F); });
        Plain("QueryGenericCastU32ToS32", n => { var a = n.P("Input"); var o = n.OI("Output"); return () => { if (a.Pointer is AIValue<uint> v) o.Set((int)v.Value); }; });
        Plain("QueryGenericCastS32ToU32", n => { var own = new AIValue<uint>(0); var a = n.I("Input"); var o = n.OP("Output"); return () => { own.Value = (uint)a.Int; o.PointAlways(own); }; });

        // ---- texts
        Query("QueryGenericStringIsEmpty", n => { var a = n.S("String"); var o = n.OB("Result"); return () => o.Set(a.String.Length == 0); });
        Query("QueryStringIsEqual", n => { var a = n.S("StringA"); var b = n.S("StringB"); var o = n.OB("IsEqual"); return () => o.Set(a.String == b.String); });
        Query("QueryGenericConcatString", n =>
        {
            var a = n.S("Input0"); var b = n.S("Input1"); var c = n.S("Input2"); var o = n.OS("Output"); return () => o.Set(BlackboardEntry.Cut(a.String + b.String + c.String, 0x100));
        });
        Query("QueryCalcStringHashMurMur3", n =>
        {
            // only the name of the file counts, without folders and endings
            // a text that the file itself gives is worked out when the node is set up, and only then
            var own = new AIValue<uint>(0); var a = n.S("String"); var o = n.OP("MurMur3Hash"); void Work() => own.Value = Murmur3.Hash(BlackboardEntry.Cut(RuntimePath.BaseName(a.String), 0x40));
            bool ready = n.IsFixed(AIType.String, "String"); if (ready) { Work(); n.WorksOnce(); } o.Point(own); return () => { o.Point(own); if (!ready) Work(); };
        });

        // ---- time
        Values("QueryGenericGetTotalStepRate", Runs.Always | Runs.Succeeds | Runs.WhenLeft, n => { var o = n.OF("TotalStepRate"); return () => o.Set(n.Frames); });
        Query("QueryGenericGetCurrentSpStepRate", n => { var o = n.OF("F32"); return () => o.Set(n.Frames); });
        Query("QueryGenericgetTotalDeltaTime", n => { var o = n.OF("TotalDeltaTime"); return () => { o.Set(n.Seconds); n.Succeed(); }; });
        Counting("QueryVFRCounterF32Input", (n, name) => { var v = n.F(name); return () => v.F; });
        Counting("QueryVFRCounterS32Input", (n, name) => { var v = n.I(name); return () => (Real)v.Int; });
        static void Counting(string kind, Func<ValueNode, string, Func<Real>> number)
        {
            Kinds.Add(kind, (c, d) =>
            {
                Real total = 0f, left = 0f;
                return new ValueNode(c, d, n =>
                {
                    var lod = n.PB("IsConsiderLOD"); var progress = n.OF("Progress"); var rest = n.OF("Rest"); var end = n.OB("isEnd"); var all = number(n, "Num"); var start = number(n, "Start");
                    return () =>
                    {
                        if (!n.IsEntered) { total = all(); left = total - start(); } else { if (lod.Bool && n.Actor is ActorBase) n.Context.Controller.Report("AI: the frames that the level of detail left out"); if (0f < left) left += n.Frames * -1f; }
                        if (total <= 0f) { progress.Set(1f); rest.Set(0f); end.Set(true); } else { progress.Set(1f - left / total); rest.Set(left); end.Set(left <= 0f); }
                    };
                }, Runs.Query);
            });
        }

        // ---- chance, and what was
        Query("QueryBoolTrigger", n =>
        {
            var a = n.B("Input"); var reset = n.B("Reset"); var o = n.OB("Output"); var now = n.Output(AIType.Bool, "Output"); return () => { if (!n.IsEntered || reset.Bool) o.Set(false); if (now?.Bool != true) o.Set(a.Bool); };
        });
        Kinds.Add("QueryAvoidDuplicationRandomChoice", (c, d) =>
        {
            // up to eight choices, one after the other in a new order each time. The game takes the clock to mix them, and one place too many, so a choice may be missing and 0 come twice
            var order = new byte[9]; uint used = 0;
            return new ValueNode(c, d, n =>
            {
                var number = n.PI("ChoiceNum"); var o = n.OI("ChoiceNo");
                return () =>
                {
                    uint all = (uint)number.Int, k = used;
                    if (used == 0 || all <= used)
                    {
                        if (all > 8) { o.Set(0); return; } for (uint i = 0; i < all; i++) order[i] = (byte)i;
                        if (all is > 0 and < 8) { var random = new SeadRandom((uint)System.Diagnostics.Stopwatch.GetTimestamp()); for (uint i = all; i >= 1; i--) { uint j = random.GetU32(i + 1); (order[i], order[j]) = (order[j], order[i]); } }
                        k = used = 0;
                    }
                    else if (used > 7) k = 0;
                    o.Set((int)order[k]); used++;
                };
            }, Runs.Query);
        });

        // ---- the actor
        Query("QueryActorGetPosition", n => { var o = n.OV("Position"); return () => o.Set(n.Place.Position); });
        Query("QueryActorGetHomePosition", n => { var o = n.OV("HomePosition"); return () => o.Set(n.Home.Position); });
        Query("QueryActorGetForwardDir", n => { var o = n.OV("Forward"); return () => o.Set(Front(n.Place)); });
        Query("QueryActorGetUpDir", n => { var o = n.OV("UpDir"); return () => o.Set(Up(n.Place)); });
        Query("QueryActorGetUpwardDir", n => { var o = n.OV("Upward"); return () => o.Set(Up(n.Place)); });
        Query("QueryActorGetSideDir", n => { var o = n.OV("SideDir"); return () => o.Set(Side(n.Place)); });
        static void Logic(string name, Func<ValueNode, Action<ActorLogicLink, uint>> what) => Query("QueryLogicGet" + name, n => { var key = n.S("PlugName"); uint hash = 0; n.Start = () => hash = MSysROMSharp.Hashing.Murmur3.Hash(key.String); var set = what(n); return () => { if (n.Link is { } l) set(l, hash); }; });
        Logic("Bool", n => { var o = n.OB("Bool"); return (l, h) => o.Set(l.GetBool(h)); }); Logic("S32", n => { var o = n.OI("S32"); return (l, h) => o.Set(l.GetInt(h)); }); Logic("F32", n => { var o = n.OF("F32"); return (l, h) => o.Set(l.GetFloat(h)); });
        Logic("String", n => { var o = n.OS("String"); return (l, h) => o.Set(l.GetString(h)); }); Logic("VoidPtr", n => { var o = n.OP("VoidPtr"); return (l, h) => o.Point(l.GetPointer(h)); });
        Query("QueryActorHasActorLogicBinder", n => { var o = n.OB("Bool"); return () => o.Set(n.Actor switch { ActorBase a => a.PreActor?.Presence != null, ILogicHolder h => h.HasBinder, _ => false }); });
        Query("QueryActorGetScale", n => { var o = n.OV("Scale"); return () => { o.Set(n.Actor switch { ActorBase a => a.Scale, IBlackboardHolder h => h.Scale, _ => System.Numerics.Vector3.One }); }; });
        Values("QueryActorGetMat33F", Runs.Always | Runs.Succeeds, n => { var own = new AIMatrix33(); var o = n.OP("Mat33F"); return () => { own.Set(new(k => Number(n.Place, k))); o.Point(own); }; });
        Query("QueryActorGetPostionAndRotation", n => { var own = new AIMatrix34(); var o = n.OP("Mat34F"); return () => { own.Set(Matrix(n.Place)); o.Point(own); }; });
        Query("QueryActorGetMat34fRTMtx", n => { var own = new AIMatrix34(); var o = n.OP("Result"); return () => { own.Set(Matrix(n.Place)); o.Point(own); }; });
        Query("QueryActorGetHomeRotation", n => { var live = new AIMatrix33(k => Number(n.Home, k)); var o = n.OP("HomeRotation"); return () => o.Point(live); });
        Query("QueryActorMakeTargetPosFromRot", n => { var p = n.P("TargetRot"); var l = n.F("DistanceFromSelf"); var o = n.OV("TargetPos"); return () => { if (p.M33 is { } m) o.Set((Vec)n.Place.Position + m.Column(2) * l.F); }; });
        Query("QueryActorIsRotYTiltOverAngle", n => { var a = n.F("Angle"); var o = n.OB("IsAngleOver"); return () => o.Set(a.F < Vec.Angle(Up(n.Place), Vec.AxisY)); });
        Query("QueryActorGetDotForwardAndDirToTarget", n =>
        {
            var flat = n.PB("CalcOnXZPlane"); var to = n.V("TargetPos"); var dot = n.OF("Dot"); var dist = n.OF("DistanceToTarget");
            return () => { Vec d = to.V - (Vec)n.Place.Position; if (flat.Bool) d = d.Flat; (d, var l) = d.Normalized(); Real c = Vec.Dot(Front(n.Place), d); dot.Set(Real.Between(-1f, c, 1f)); dist.Set(l); };
        });
        Query("QueryGenericIsSleepOrReady", n => { var o = n.OB("IsSleepOrReady"); return () => { o.Set(false); if (n.Actor is ActorBase a) o.Set(a.State is ProcessState.Sleep or ProcessState.Ready); }; });

        // ---- directions
        Query("QueryCalcTargetAngleSubs", n =>
        {
            var flat = n.PB("IsXZ"); var to = n.V("TargetPos"); var rad = n.OF("AngleRad"); var deg = n.OF("AngleDeg");
            return () =>
            {
                Vec d = to.V - (Vec)n.Place.Position, f = Front(n.Place); if (flat.Bool) { d = d.Flat; f = f.Flat; } (d, var l) = d.Normalized(); if (l != 0f) (f, l) = f.Normalized();
                if (l == 0f) { rad.Set(0f); deg.Set(0f); return; } Real a = Vec.Angle(d, f); rad.Set(a); deg.Set(a * Real.ToDegrees);
            };
        });
        Query("QueryCalcTargetAngleSubsWithY", n =>
        {
            var to = n.V("TargetPos"); var rad = n.OF("AngleRad"); var deg = n.OF("AngleDeg");
            return () =>
            {
                Vec f = Front(n.Place), u = Up(n.Place); var (d, l) = (to.V - (Vec)n.Place.Position).Normalized(); if (l != 0f) (f, l) = f.Normalized(); if (l == 0f) { rad.Set(0f); deg.Set(0f); return; }
                Real h = Vec.Dot(u, d); d = new Vec(-(u.X * h - d.X), -(u.Y * h - d.Y), -(u.Z * h - d.Z)).Normalized().Direction; Real a = Vec.Angle(d, f); rad.Set(a); deg.Set(a * Real.ToDegrees);
            };
        });
        Query("QueryCalcVertivalVector", n => { var a = n.V("StartPos"); var b = n.V("TargetPos"); var o = n.OV("Dir"); return () => o.Set((b.V - a.V).Normalized().Direction); });
        Query("QueryCalcSubsTwoVecAngleXZ", n =>
        {
            var a = n.V("FromVector"); var b = n.V("ToVector"); var angle = n.OF("SubsAngle"); var dir = n.OI("Dir"); var signed = n.OF("SubsAngleSigned");
            return () => { Vec p = a.V.Flat, q = b.V.Flat; Real d = Vec.Angle(p, q); int s = 0f < p.Z * q.X - q.Z * p.X ? 1 : -1; dir.Set(s); angle.Set(d); signed.Set(dir.Is ? d * (Real)s : Zero); };
        });
        Query("QueryCalcSubsTrans", n =>
        {
            var timed = n.PB("dtUse"); var flat = n.PB("XZDist"); var a = n.V("OldPos"); var b = n.V("NewPos"); var o = n.OF("Dist");
            return () => { Vec d = b.V - a.V; if (flat.Bool) d = d.Flat; Real l = Real.Sqrt(d.Z * d.Z + (d.X * d.X + d.Y * d.Y)); o.Set(timed.Bool ? l / n.Frames : l); };
        });
        Query("QueryCalcSubsAngleRotAxisZ", n =>
        {
            var flat = n.PB("CalcXZ"); var at = n.V("Pos"); var p = n.P("Rot"); var to = n.V("TargetPos"); var o = n.OV("SubsAngle"); var len = n.OF("Len"); var axis = n.OV("Axis");
            return () =>
            {
                if (p.M33 is not { } m) return; Vec f = m.Column(2), d = (to.V - at.V).Normalized().Direction; if (flat.Bool) { f = f.Flat; d = d.Flat; }
                Vec c = new(f.Y * d.Z - f.Z * d.Y, f.Z * d.X - f.X * d.Z, f.X * d.Y - f.Y * d.X), shown; Real a;
                if (c.X == 0f && c.Y == 0f && c.Z == 0f) { c = shown = Vec.AxisY; a = 0f <= f.Z * d.Z + d.Y * f.Y + f.X * d.X ? Zero : Real.Pi; }
                else { (c, var l) = c.Normalized(); shown = c; a = Real.Abs(Real.Wrap(Real.Atan2(l, f.X * d.X + f.Y * d.Y + f.Z * d.Z))); }
                o.Set(shown * a); len.Set(a); axis.Set(c);
            };
        });

        // ---- other actors
        Query("QueryGenericGetOwnActorLink", n => { var o = n.OP("Actor"); return () => o.Point(n.Actor); });
        Query("QueryGenericGetActorPosFromInput", n => { var p = n.P("Actor"); var o = n.OV("Pos"); return () => { if (BasicNode.Linked(p) is { } a) { o.Set(a.Transform.Position); n.Succeed(); } else { o.Set(Vec.Zero); n.Fail(); } }; });
        Query("QueryGenericGetActorRotFromInput", n => { var own = new AIMatrix33(); own.Set(AIMatrix33.Identity); var p = n.P("Actor"); var o = n.OP("Rot"); return () => { if (BasicNode.Linked(p) is { } a) own.Set(new(k => Number(a.Transform, k))); o.Point(own); }; });
        Query("QueryActorGetPosFromGameActorLink", n => { var p = n.P("ActorLink"); var o = n.OV("Position"); return () => o.Set(BasicNode.Linked(p) is { } a ? a.Transform.Position : Vec.Zero); });
        Query("QueryActorGetHomePositionFromActorLink", n => { var p = n.P("GameActorLink"); var o = n.OV("Position"); return () => { if (BasicNode.Linked(p) is { } a) { o.Set(a.HomeNow.Position); n.Succeed(); } else { o.Set(Vec.Zero); n.Fail(); } }; });
        Query("QueryMathGetActorForwardVec", n => { var p = n.P("Actor"); var o = n.OV("Vector"); return () => o.Set(p.Pointer == null ? Vec.Zero : BasicNode.Linked(p) is { } a ? Front(a.Transform) : Vec.AxisZ); });
        Query("QueryMathCalcActorDistance", n =>
        {
            var square = n.PB("IsCalcSquareDistance"); var flat = n.PB("IsCalcXZDistance"); var p = n.P("ActorA"); var q = n.P("ActorB"); var o = n.OF("Distance");
            return () =>
            {
                if (p.Pointer == null || q.Pointer == null) { n.Fail(); return; } if (BasicNode.Linked(p) is not { } a || BasicNode.Linked(q) is not { } b) { o.Set(0f); return; }
                Vec d = (Vec)a.Transform.Position - (Vec)b.Transform.Position; Real s = (flat.Bool ? d.X * d.X : d.X * d.X + d.Y * d.Y) + d.Z * d.Z; o.Set(square.Bool ? s : Real.Sqrt(s));
            };
        });

        // ---- blackboards. What is not there is 0
        Query("QueryBlackboardGetBool", n => { var key = n.PS("BlackboardKey"); var from = n.PI("BlackboardType"); var o = n.OB("Bool"); return () => o.Set(n.Look(from.Int, BlackboardType.Bool, key.String) is true); });
        Query("QueryBlackboardGetBoolNoError", n => { var key = n.PS("BlackboardKey"); var from = n.PI("BlackboardType"); var o = n.OB("Bool"); return () => o.Set(n.Look(from.Int, BlackboardType.Bool, key.String) is true); });
        Query("QueryBlackboardGetString", n => { var key = n.PS("BlackboardKey"); var from = n.PI("BlackboardType"); var o = n.OS("String"); return () => o.Set(n.Look(from.Int, BlackboardType.String, key.String) as string ?? ""); });
        Plain("QueryBlackboardGetS32", n => { var key = n.PS("BlackboardKey"); var from = n.PI("BlackboardType"); var o = n.OI("S32"); return () => o.Set(n.Look(from.Int, BlackboardType.S32, key.String) is int v ? v : 0); });
        Plain("QueryBlackboardGetF32", n => { var key = n.PS("BlackboardKey"); var from = n.PI("BlackboardType"); var o = n.OF("F32"); return () => o.Set(n.Look(from.Int, BlackboardType.F32, key.String) is float v ? v : Zero); });
        Plain("QueryBlackboardGetVec3f", n => { var key = n.PS("BlackboardKey"); var from = n.PI("BlackboardType"); var o = n.OV("Vector"); return () => o.Set(n.Look(from.Int, BlackboardType.Vec3f, key.String) is System.Numerics.Vector3 v ? v : Vec.Zero); });
        Plain("QueryBlackboardGetU8", n =>
        {
            var own = new AIValue<byte>(0); var key = n.PS("BlackboardKey"); var from = n.PI("BlackboardType"); var o = n.OP("Output");
            return () => { o.Point(own); if (from.Int is not (0 or 3)) own.Value = n.Look(from.Int, BlackboardType.U8, key.String) is byte v ? v : (byte)0; };
        });
        Plain("QueryBlackboardGetU32", n =>
        {
            var own = new AIValue<uint>(0); var key = n.PS("BlackboardKey"); var from = n.PI("BlackboardType"); var o = n.OP("U32");
            return () => { if (from.Int is 0 or 3) return; if (n.Look(from.Int, BlackboardType.U32, key.String) is uint v) { own.Value = v; o.Point(own); } else o.Point(null); };
        });
        Plain("QueryBlackboardGetActor", n => { var key = n.PS("BlackboardKey"); var from = n.PI("BlackboardType"); var o = n.OP("Actor"); return () => o.Point(from.Int is 0 or 3 ? n.Look(from.Int, BlackboardType.Pointer, key.String) : null); });
        // both read the blackboard of the actor, whatever their file says
        foreach (string s in (ReadOnlySpan<string>)["QueryBlackboardGetF32FromActor", "QueryBlackboardGetF32FromShared"])
            Plain(s, n => { var key = n.PS("BlackboardKey"); var o = n.OF("F32"); return () => { if (n.Own is { } b) o.Set(b.Find(BlackboardType.F32, key.String)?.Value is float v ? v : Zero); }; });

        // ---- values for the blackboard of an actor that is asked for
        Query("QueryGenericMakeOverwriteParam", n => { var own = new OverwriteParams(OverwriteParams.DynamicCapacity); var o = n.OP("OverwriteParam"); return () => { if (!n.IsEntered) { own.Clear(); o.PointAlways(own); } }; });
        Adding("Bool", BlackboardType.Bool, n => { var v = n.B("Bool"); return () => v.Bool; }); Adding("F32", BlackboardType.F32, n => { var v = n.F("F32"); return () => v.Float; });
        Adding("S32", BlackboardType.S32, n => { var v = n.I("S32"); return () => v.Int; }); Adding("Vec3f", BlackboardType.Vec3f, n => { var v = n.V("Vector"); return () => v.Vector; });
        Adding("String", BlackboardType.String, n => { var v = n.S("String"); return () => v.String; }); Adding("U32", BlackboardType.U32, n => { var v = n.P("U32"); return () => ((AIValue<uint>)v.Pointer!).Value; });
        Adding("StringIfBBKeyExists", BlackboardType.String, n => { var v = n.S("BBKey"); return () => n.Own?.Find(BlackboardType.String, v.String)?.Value as string is { Length: > 0 } s ? s : null; });
        static void Adding(string kind, BlackboardType type, Func<ValueNode, Func<object?>> value) => Values("QueryBlackboardOverwriteParamAdd" + kind, Runs.Plain, n =>
        {
            var key = n.PS("Key"); var to = n.P("OverwriteParam"); var o = n.OP("OverwriteParam"); var get = value(n); return () => { if (n.IsEntered || to.Pointer is not OverwriteParams p) return; if (get() is { } v) p.Add(type, key.String, v); o.Point(p); };
        });
    }

    // getMultiInput...: 1 all have to be true, else one is enough. Without any it is false
    private static bool Together(IReadOnlyList<AIRef> values, int mode)
    {
        bool any = false; foreach (var v in values) if (v.Bool) any = true; else if (mode == 1) return false; return any;
    }
}
