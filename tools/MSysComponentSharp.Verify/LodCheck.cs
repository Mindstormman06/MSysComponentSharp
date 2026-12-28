using System.IO.Compression;
using System.Numerics;
using System.Text.Json;
using MSysROMSharp;
using MSysROMSharp.FileSystem;
using MSysROMSharp.Param;
using MSysComponentSharp.LevelOfDetail;
using MSysEngineSharp.Actors;
using MSysEngineSharp.Game.Actors;

/// <summary>How much of made-up actors is calculated, frame by frame, against what the exe itself decided for them (tools/LOD/lodreference.py).</summary>
static class LodCheck
{
    public static int Run(string[] args)
    {
        bool alone = args.Length > 1 && args[1].EndsWith(".gz"); string path = alone ? args[1] : args.Length > 2 ? args[2] : Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Lod-1.2.1.txt.gz"), romfs = alone || args.Length < 2 ? "" : args[1]; int documents = 0, points = 0, cases = 0, frames = 0, wrong = 0, shown = 0; var fields = new SortedDictionary<string, int>();
        using var reader = new StreamReader(new GZipStream(File.OpenRead(path), CompressionMode.Decompress));
        for (string? line; (line = reader.ReadLine()) != null; cases++)
        {
            using var doc = JsonDocument.Parse(line); var c = doc.RootElement; if (c.TryGetProperty("documents", out var files)) { cases--; foreach (var q in c.GetProperty("focus").EnumerateArray()) { var v = q.EnumerateArray().Select(x => BitConverter.UInt32BitsToSingle(x.GetUInt32())).ToArray(); points++; var m = LodView.Focus(new(v[0], v[1], v[2]), new(v[3], v[4], v[5])); for (int k = 0; k < 3; k++) if (!(float.IsNaN(m[k]) && float.IsNaN(v[6 + k])) && BitConverter.SingleToUInt32Bits(m[k]) != q[6 + k].GetUInt32()) { if (wrong++ < 10) Console.WriteLine($"  focus of {v[0]:g9} {v[1]:g9} {v[2]:g9} to {v[3]:g9} {v[4]:g9} {v[5]:g9}: {m}, exe {v[6]:g9} {v[7]:g9} {v[8]:g9}"); break; } } if (romfs.Length > 0) documents = Documents(files, romfs, ref wrong); continue; } var scene = new Scene(c); var bad = scene.CompareMade(c.GetProperty("made")); int at = -1;
            foreach (var f in c.GetProperty("frames").EnumerateArray()) { if (bad != null) break; at++; frames++; bad = scene.Play(f); }
            if (bad == null) continue; wrong++; string name = bad.Split(' ')[0]; fields[name] = fields.GetValueOrDefault(name) + 1; if (shown++ < 8) Console.WriteLine($"  case {cases}, frame {at}: {bad}");
        }
        foreach (var (k, n) in fields) Console.WriteLine($"  first difference in {k}: {n}");
        Console.WriteLine($"level of detail: {cases} scenes, {frames} frames, {points} points of cameras, {documents} parameter files of the game, {wrong} different"); return wrong == 0 && cases > 0 ? 0 : 1;
    }

    static float F(JsonElement e) => BitConverter.UInt32BitsToSingle(e.GetUInt32()); static float[] Fs(JsonElement e) => [.. e.EnumerateArray().Select(F)];
    static Vector3 V(JsonElement e, int i = 0) => new(F(e[i]), F(e[i + 1]), F(e[i + 2])); static bool None(JsonElement e) => e.ValueKind == JsonValueKind.Null; static bool B(JsonElement e) => e.GetInt32() != 0;
    static Transform T(JsonElement e) => new(F(e[0]), F(e[1]), F(e[2]), F(e[3]), F(e[4]), F(e[5]), F(e[6]), F(e[7]), F(e[8]), V(e, 9));

    static int Documents(JsonElement files, string romfs, ref int wrong)
    {
        var layer = new BlackboardCheck.Layer(ResourceSystem.OpenRomfs(romfs).Device); int n = 0; var cache = new GeneralFormatCache();       // the files are in the archives of the actors
        foreach (var f in files.GetProperty("files").EnumerateObject()) layer.Files[f.Name] = f.Value.GetBytesFromBase64(); var sys = new ResourceSystem(layer);
        foreach (var f in files.GetProperty("values").EnumerateObject()) { n++; var mine = LodParameters.Of(sys.LoadGeneralFormat(f.Name, null, cache)); var exe = Parameters(f.Value) with { AlwaysForbidCalcOnSleepJob = B(f.Value.GetProperty("AlwaysForbidCalcOnSleepJob")), IsFixPostCalcJobInterval = B(f.Value.GetProperty("IsFixPostCalcJobInterval")) }; if (mine == exe) continue; wrong++; Console.WriteLine($"  {f.Name}: {mine}\n    exe {exe}"); }
        return n;
    }

    static LodParameters Parameters(JsonElement p)
    {
        int I(string n) => p.GetProperty(n).GetInt32(); bool On(string n) => I(n) != 0; float R(string n) => F(p.GetProperty(n)); byte Bits(string a) => (byte)(I(a + "PreCalc") | I(a + "PostCalc") << 1 | I(a + "PostSensor") << 2);
        return new()
        {
            IsAutoPause = On("IsAutoPause"), Jobs = Bits("ForbidPushJob"), DefaultJobs = Bits("DefaultForbidPushJob"), DefaultBlank = I("DefaultForbidPushJobBlank"), AlwaysForbidPushJob = On("AlwaysForbidPushJob"), ForbidPushJobDistance = R("ForbidPushJobDistance"),
            ForbidPushJobScale = (ApplyScaleType)I("ApplyScaleTypeToForbidPushJob"), ForbidPushJobBlank = I("ForbidPushJobBlank"), ForbidPushJobRadiusOutsideView = R("ForbidPushJobRadiusOutsideView"), UseAreaJudge = On("UseAreaJudge"), UseOcclusionQuery = I("UseOcclusionQuery"),
            UseOcclusionQuerySphere = On("UseOcclusionQuerySphere"), ActorRadiusScale = R("ActorRadiusScale"), ActorHeightScale = R("ActorHeightScale"), ActorPositionOffset = V(p.GetProperty("ActorPositionOffset")), AreaNearDistance = R("AreaNearDistance"),
            AreaMiddle0DistanceScale = I("AreaMiddle0DistanceScale"), EnableCalcSkip = I("EnableCalcSkip"), CalcIntervalOnCalcSkipForce = I("CalcIntervalOnCalcSkipForce"), EnableXLinkSkip = On("EnableXLinkSkip"), IsCheckKinematicRigidBodyMove = On("IsCheckKinematicRigidBodyMove"),
            ForbidCalcSkipInFrontViewDist = R("ForbidCalcSkipInFrontViewDist"), EnableClothSkip = I("EnableClothSkip"), IsAlwaysClothSkip = On("IsAlwaysClothSkip"), IsClothSkipForceIfDistant = I("IsClothSkipForceIfDistant"), EnableClothSkipRescue = I("EnableClothSkipRescue"),
            ClothSkipNearestPriority = I("ClothSkipNearestPriority"), IsClothSkipKeepAtInit = I("IsClothSkipKeepAtInit"), EnableDrawSkip = I("EnableDrawSkip"), CalcSkipRescuePriority = I("CalcSkipRescuePriority"), EnableRescueDistanceLimit = On("EnableRescueDistanceLimit"),
            CalcSkipRescueDistance = R("CalcSkipRescueDistance"), EnableRescueInOutsideViewFar = On("EnableRescueInOutsideViewFar"), IgnoreProhibitionByXLink = On("IgnoreProhibitionByXLink"), IsAlwaysDisableInEventMember = On("IsAlwaysDisableInEventMember"),
            IsCharacter = I("IsCharacter"), IsConstActor = I("IsConstActor"), UsePhysicsPause = I("UsePhysicsPause"), UseActiveAsMoving = On("UseActiveAsMoving"), CheckMainRigidBodyTrackingBone = On("CheckMainRigidBodyTrackingBone"), IsNoAutoParentOnModelBind = On("IsNoAutoParentOnModelBind"),
        };
    }

    sealed class Scene
    {
        readonly Actor[] _actors; readonly LodCalculation _calc = new() { Modes = 0 };
        public Scene(JsonElement c)
        {
            var p = c.GetProperty("params").EnumerateArray().Select(Parameters).ToArray(); _actors = [.. c.GetProperty("actors").EnumerateArray().Select(a => new Actor(a, None(a.GetProperty("param")) ? null : p[a.GetProperty("param").GetInt32()]))];
            foreach (var a in _actors) { a.All = _actors; a.Prepare(); }
        }
        public string? CompareMade(JsonElement made)
        {
            for (int k = 0; k < _actors.Length; k++)
            {
                if ((ulong)_actors[k].Flags != made[k][0].GetUInt64()) return $"made-flags actor {k}: {_actors[k].Flags}, exe {(LodFlags)made[k][0].GetUInt64()}";
                if ((uint)_actors[k].GameFlags != made[k][1].GetUInt32()) return $"made-game actor {k}: {_actors[k].GameFlags}, exe {(LodGameFlags)made[k][1].GetUInt32()}";
            }
            return null;
        }
        public string? Play(JsonElement f)
        {
            foreach (var k in f.GetProperty("reset").EnumerateArray()) { var a = _actors[k.GetInt32()]; a.Reset(); _calc.Add(a); }
            int i = 0; foreach (var d in f.GetProperty("actors").EnumerateArray()) _actors[i++].Next(d, f.GetProperty("time"));
            _calc.Views.Clear();
            foreach (var v in f.GetProperty("views").EnumerateArray())
            {
                LodFrustum? Of(JsonElement e) => None(e) ? null : new(Fs(e[0]), Fs(e[1]), F(e[2]), F(e[3]), F(e[4]));
                _calc.Views.Add(new("Main") { Position = V(v.GetProperty("at")), Frustum = Of(v.GetProperty("frustum")), LayerPosition = V(v.GetProperty("layer at")), LayerFrustum = Of(v.GetProperty("layer")), IsLayerCamera = B(v.GetProperty("same")) });
            }
            var m = f.GetProperty("module"); _calc.ClothCount = m.GetProperty("cloth").GetInt32(); _calc.ClothTurns = m.GetProperty("turns").GetInt32(); _calc.NearScale = F(m.GetProperty("near"));
            _calc.Modes = _calc.Modes & LodModes.ForgetOcclusion | (LodModes)m.GetProperty("modes").GetInt32(); _calc.SetCrowded(B(m.GetProperty("crowd")[0]), B(m.GetProperty("crowd")[1])); _calc.SimpleTurns = m.GetProperty("simple").GetByte();
            _calc.Calc(f.GetProperty("frame").GetInt32(), B(m.GetProperty("paused")));

            var o = f.GetProperty("out"); string order = string.Join(',', _calc.States.Select(s => Array.IndexOf(_actors, s))), exe = string.Join(',', o[0].EnumerateArray());
            string? first = null; int which = 99;
            for (int k = 0; k < _actors.Length; k++) if (_actors[k].Compare(o[4][k]) is { } bad && bad.Rank < which) { which = bad.Rank; first = bad.Text + $" (actor {k})"; }
            if (first != null) return first;
            if (order != exe) return $"order {order}, exe {exe}"; string next = string.Join(',', _calc.Next); if (next != string.Join(',', o[1].EnumerateArray())) return $"next {next}, exe {o[1]}";
            return _calc.Frame != o[2].GetInt32() ? $"frame {_calc.Frame}, exe {o[2]}" : (int)_calc.Modes != o[3].GetInt32() ? $"modes {_calc.Modes}, exe {o[3]}" : null;
        }
    }

    sealed class Body : ILodBody
    {
        int _bits; public bool IsFixed => (_bits & 1) != 0; public bool IsKeyframed => (_bits & 2) != 0; public bool IsActive => (_bits & 4) != 0;
        public Vector3 Velocity { get; private set; } public Vector3 AngularVelocity { get; private set; } public Transform Transform { get; private set; }
        public void Next(JsonElement b) { _bits = b[0].GetInt32(); Transform = T(b[1]); Velocity = V(b[2]); AngularVelocity = V(b[3]); }
    }

    sealed class Actor(JsonElement a, LodParameters? p) : LodState(p), ILodPhysics, ILodModel, ILodXLink, ILodEventMember, ILodCharacter
    {
        public Actor[] All = []; readonly JsonElement _a = a.Clone(); JsonElement _d; readonly byte?[] _jobs = [.. a.GetProperty("jobs").EnumerateArray().Select(j => None(j) ? (byte?)null : 1)]; bool _waits, _noEffects; int _physicsPauses, _requests; Vector3? _scale; float _time;
        JsonElement Set => _a.GetProperty("physics"); bool HasSet => !None(Set) && B(Set.GetProperty("set")); readonly List<Body[]> _bodies = []; readonly Body _own = new();
        public void Prepare()
        {
            _scale = V(_a.GetProperty("scale")); if (HasSet) foreach (var g in Set.GetProperty("groups").EnumerateArray()) _bodies.Add([.. g.EnumerateArray().Select(_ => new Body())]);
            var row = _a.GetProperty("row"); int[] slots = [.. _a.GetProperty("slots").EnumerateArray().Select(s => s.GetInt32())]; var game = _a.GetProperty("game"); var held = _a.GetProperty("held"); var attention = _a.GetProperty("attention"); int G(string n) => game.GetProperty(n).GetInt32();
            var g2 = None(game) ? new GameLodParameters() : new() { CalcSkipInFrontEnable = G("CalcSkipInFrontEnable"), AlwaysCalcSkipInFront = G("AlwaysCalcSkipInFront"), UseCalcSkipInFrontInterval = G("UseCalcSkipInFrontInterval") != 0, IsEnemyForCalcSkipInFront = G("IsEnemyForCalcSkipInFront"),
                IsNoBgUpdateEntityWorld = G("IsNoBgUpdateEntityWorld") != 0, IgnoreLODDisableOnAreaCulling = G("IgnoreLODDisableOnAreaCulling") != 0 };
            Initialize(None(row) ? -1 : F(row[0]), None(row) ? ApplyScaleType.ScaleMax : (ApplyScaleType)row[1].GetInt32(), _a.GetProperty("group").GetInt32() != -1, new(g2, slots.Contains(9), slots.Contains(31), slots.Contains(43), slots.Contains(60), slots.Contains(117),
                !None(held) && held.GetInt32() != 0, !None(attention) && (attention.GetInt64() & ~(1L << 52)) != 0, _a.GetProperty("links").EnumerateArray().Any(l => l.GetString() == "ForSale")));
        }
        public void Next(JsonElement d, JsonElement time)
        {
            _d = d.Clone(); _waits = _noEffects = false; _physicsPauses = _requests = 0; _scale = null; Flags = (LodFlags)(((ulong)Flags | D("on").GetUInt64()) & ~D("off").GetUInt64()); GameFlags |= (LodGameFlags)D("game on").GetUInt32();
            if (B(D("later"))) { Flags |= LodFlags.LaterJobsAreOff; if (_jobs[1] != null) _jobs[1] = 0; }
            foreach (var r in D("reasons").EnumerateArray()) KeepCalculating(r.GetInt32()); if (B(D("now"))) CalculateNow();
            if (!None(D("bodies"))) for (int g = 0; g < _bodies.Count; g++) for (int i = 0; i < _bodies[g].Length; i++) _bodies[g][i].Next(D("bodies")[g][i]);
            if (!None(D("character"))) _own.Next(D("character").GetProperty("body")); int rate = D("rate").GetInt32(); _time = F(time[0]) * F(time[2][rate > 15 ? 0 : rate]) * F(time[1]); if (Occlusion is Query q) { q.Answer = None(D("answer")) ? null : B(D("answer")); q.Submitted = null; }
        }
        JsonElement D(string n) => _d.GetProperty(n); int State => D("state").GetInt32();
        public override int Id => _a.GetProperty("id").GetInt32(); public override bool IsCalculating => State == 4; public override bool IsPaused => State == 5; public override Transform Transform => T(D("transform")); public override Vector3 Scale => _scale ?? V(D("scale"));
        public override BoundingBox Bounds => new(V(D("box")), V(D("box"), 3)); public override bool IsDrawable => B(D("drawable")); public override bool HasCalculated => (D("calculated").GetInt32() & 15) == 15; public override uint PauseMask => D("pause").GetUInt32() << 5;
        public override bool PauseMaskChanged => B(D("changed")); public override void WaitForPauseMask() => _waits = true; public override void SetSkipsEffects(bool on) => _noEffects = on; public override void RequestPause() => _requests++;
        public override byte? GetInterval(int job) => _jobs[job]; public override void SetInterval(int job, byte interval) { if (_jobs[job] != null) _jobs[job] = interval; } public override byte GetOffset(int job) => _a.GetProperty("jobs")[job].GetByte();
        public override float FrameTime => _time; public override IEnumerable<LodState?> Dependents => _a.GetProperty("needs").EnumerateArray().Select(n => All[n.GetInt32()]);
        LodLink? To(JsonElement e) { if (None(e)) return null; var t = All[e.GetInt32()]; return t.State is >= 7 and <= 11 ? null : new(t, t.State is 4 or 5); }
        public override LodLink? Own => To(D("own")); public override LodLink? Bound => _a.GetProperty("bound").ValueKind != JsonValueKind.Null || B(_a.GetProperty("bind")) ? To(D("bound")) : null;
        public override int? SimpleMode => None(_a.GetProperty("mode")) ? null : _a.GetProperty("mode").GetInt32();
        public override ILodPhysics? Physics => None(Set) ? null : this; public override ILodModel? Model => None(_a.GetProperty("model")) ? null : this; public override ILodXLink? XLink => B(_a.GetProperty("effects")) ? this : null; public override ILodEventMember? Event => B(_a.GetProperty("event")) ? this : null;

        public bool HasBodies => HasSet; public ILodCharacter? Character => HasSet && !None(Set.GetProperty("character")) ? this : null; public ILodBody? MainBody => HasSet && Set.GetProperty("main") is var m && !None(m) ? _bodies[m[0].GetInt32()][m[1].GetInt32()] : null;
        public IReadOnlyList<IReadOnlyList<ILodBody>> Bodies => _bodies; public bool IsFixed => HasSet && B(Set.GetProperty("fixed")); JsonElement Cloth => Set.GetProperty("cloth"); public bool HasCloth => HasSet && !None(Cloth) && Cloth[0].GetInt32() > 0 && B(Cloth[1]);
        public bool FollowsBone(int g, int b) => g < _bodies.Count - Set.GetProperty("cloth groups").GetInt32() && b % 2 == 0 && !B(Set.GetProperty("groups")[g][b]);
        public bool HasSupportBones => HasSet && !None(Cloth) && B(Cloth[2]); public bool HasBit6 => B(D("bit6")); public bool IsTied => HasSet && !None(Set.GetProperty("tie")) && Set.GetProperty("tie").GetInt32() is 1 or 2; public void PauseForLod() => _physicsPauses++;
        JsonElement Mover => D("character"); public ILodBody? Body => Set.GetProperty("character").GetInt32() != 0 ? _own : null; public bool IsPlainBody => B(Mover.GetProperty("plain")); public float Speed => F(Mover.GetProperty("speed")); public Vector3 Velocity => V(Mover.GetProperty("push"));
        public bool IsInFirstState { get { var s = Mover.GetProperty("state"); int i = s[0].GetInt32(); return s[1][i > 2 ? 0 : i].GetInt32() == 1; } } public void Stop() { }
        public int? Bones => _a.GetProperty("model")[0] is var b && None(b) ? null : b.GetInt32(); public bool IsDrawn => B(_a.GetProperty("model")[1]); protected override ILodOcclusion MakeOcclusion() => new Query();
        JsonElement Effects => D("effects"); public bool IsIgnored => B(D("no effects")) || B(Effects[2]); public bool IsBusy => new[] { Effects[0], Effects[1] }.Any(e => !None(e) && (e[0].GetInt32() > 0 || (e[1].GetInt32() & 4) != 0));
        JsonElement[] Requests => None(D("event")[0]) ? [] : [.. D("event")[0].EnumerateArray().Where(e => !None(e))]; public bool IsInEvent => Requests.Length > 0; public bool NeedsAll => Requests.Any(r => (r.GetInt32() & 3) != 0); public bool CannotSkip => (D("event")[1].GetInt32() & 3) == 3;

        public (int Rank, string Text)? Compare(JsonElement e)
        {
            static string N(float f) => float.IsNaN(f) ? "NaN" : $"{f:R}"; uint pause = GetPauseMask(out bool stops); var q = Occlusion as Query; string Num(JsonElement x) => N(F(x));
            string Jobs2() => string.Join(',', _jobs.Select(j => j?.ToString() ?? "-")); string Sent(JsonElement x) => None(x) ? "-" : string.Join(' ', x.EnumerateArray().Select(Num));
            (string Name, object Mine, object Exe)[] all =
            [
                ("parent", Parent == null ? -1 : Array.IndexOf(All, Parent), e[19].GetInt32()), ("demand", Demand, e[13].GetUInt32()), ("distance", N(Distance), Num(e[7])), ("area", Area, e[5].GetByte()), ("query", q != null, B(e[26])), ("submitted", q?.Submitted ?? "-", Sent(e[25])),
                ("seen-frame", OcclusionFrame, e[18].GetInt32()), ("side", N(OcclusionSide), Num(e[16])), ("top", N(OcclusionTop), Num(e[17])), ("view", View, e[6].GetByte()), ("flags", Flags, (LodFlags)e[0].GetUInt64()), ("game", GameFlags, (LodGameFlags)e[1].GetUInt32()),
                ("interval", Interval, e[9].GetByte()), ("jobs", Jobs2(), string.Join(',', e[20].EnumerateArray().Select(j => None(j) ? "-" : j.ToString()))), ("skips", Skips, (LodSkips)e[2].GetUInt16()), ("had", HadTurn, e[3].GetByte()), ("waits", WaitsForTurn, e[4].GetByte()),
                ("display", N(DisplayDistance), Num(e[8])), ("mostly", DefaultInterval, e[10].GetByte()), ("job-bits", Jobs, e[11].GetByte()), ("mostly-bits", DefaultJobs, e[12].GetByte()), ("time", N(Time), Num(e[14])), ("calc-time", N(CalcTime), Num(e[15])),
                ("physics", _physicsPauses, e[21].GetInt32()), ("requests", _requests, e[22].GetInt32()), ("mask-waits", _waits, B(e[23])), ("no-effects", _noEffects, B(e[24])), ("pause", pause, e[27].GetUInt32()), ("stops", stops, e[28].GetInt32() != 0),
            ];
            PushedPause = pause;
            for (int i = 0; i < all.Length; i++) if (!all[i].Mine.Equals(all[i].Exe)) return (i, $"{all[i].Name} {all[i].Mine}, exe {all[i].Exe}{(all[i].Exe is LodFlags x ? $", different: {x ^ Flags}" : "")}");
            return null;
        }
    }
    sealed class Query : ILodOcclusion
    {
        public bool? Answer; public string? Submitted; static string N(float f) => float.IsNaN(f) ? "NaN" : $"{f:R}";
        public void SubmitBox(Vector3 c, float w, float h) => Submitted = $"{N(c.X)} {N(c.Y)} {N(c.Z)} {N(w)} {N(h)}"; public void SubmitBall(Vector3 c, float r) => SubmitBox(c, r, r + r); public bool? Calc() => Answer;
    }
}
