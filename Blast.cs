using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using Elin_AutoExplore;
using HarmonyLib;
using Explorer = Elin_AutoExplore.Plugin;

namespace AutoExploreExtended
{
    // A held tool that mines by blasting: walls and rocks in a square around the aim break when no harder than its
    // hardness. AE Extended registers flam and mega flam; other mods can register their own (see BlastTools).
    public sealed class BlastTool
    {
        public string Name;
        public Func<bool> Held;                    // this tool is in your hand now
        public Func<int> Radius;                   // the game's explosion radius: 2 covers 3x3, 3 covers 5x5
        public Func<int> Hardness;                 // breaks walls and rocks up to this hardness
        public Func<bool> NeedsRest;               // e.g. too little mana: AutoExplore rests, then the same blast
        public Func<Chara, Point, bool> CanFire;   // from where you stand, at that aim
        public Func<Chara, Point, bool> Fire;      // true when it went off
        public Func<int> StockHardness;            // optional: hardest the tool can reach by swapping (planning)
        public Func<int, bool> Arm;                // optional: put a variant that breaks this hardness in hand; false = none left
        public bool AimAtWalls = true;             // false: the aim must be open ground (thrown items can't target a wall)
        public bool TakesTurn;                     // Fire doesn't spend the turn itself (a throw): the job waits one after
    }

    // Registration for blast tools. Another mod can add one at runtime (soft dependency, e.g. by reflection):
    // AutoExploreExtended.BlastTools.Register(new BlastTool { ... }).
    public static class BlastTools
    {
        internal static readonly List<BlastTool> All = new List<BlastTool>();
        public static void Register(BlastTool tool) { if (tool != null && !All.Contains(tool)) All.Add(tool); }
    }

    // Blast mining: holding a blast tool in Mining or Combined mode, AutoExplore blasts walls instead of digging them.
    //  - The blast hits everyone in its square, you included: you stand outside it, and any non-hostile character in
    //    it (allies, neutrals, pets) calls it off.
    //  - It breaks every wall and object in the square, so never in towns (crime) or on your own land.
    //  - A tool that needs rest (mana): the job ends and AutoExplore rests or meditates as it always does.
    internal static class Blast
    {
        private static ConfigEntry<bool> on;
        internal enum FlamKinds { KindInHand, Both }
        internal static ConfigEntry<FlamKinds> kinds;
        internal enum FlamChoice { SoftestThatWorks, KeepInHand }
        internal static ConfigEntry<FlamChoice> choice;
        // Aims and scout spots that didn't work out, each set aside for a while (then retried from wherever you are).
        private sealed class FailSet
        {
            private const int Retry = 150; // turns
            private readonly Dictionary<int, int> until = new Dictionary<int, int>();
            public bool Contains(int k) => until.TryGetValue(k, out int u) && EClass.player.stats.turns < u;
            public void Add(int k) => until[k] = EClass.player.stats.turns + Retry;
            public void Clear() => until.Clear();
        }
        private static readonly FailSet failed = new FailSet();
        private static Zone failedZone;

        internal static void Bind(ConfigFile c)
        {
            on = c.Bind("Blast mining", "Enabled", true,
                "Holding flam or mega flam in Mining or Combined mode, blast walls from a safe distance instead of digging them. One item per blast; the next stack of the same kind is taken up when the held one runs out.");
            kinds = c.Bind("Blast mining", "FlamKinds", FlamKinds.KindInHand,
                "Which stacks blast mining may switch to: only the kind in your hand (flam stays flam, mega flam stays mega flam), or both. Mega flam blasts a 5x5 square, flam 3x3.");
            choice = c.Bind("Blast mining", "FlamChoice", FlamChoice.SoftestThatWorks,
                "Before each throw: take up the softest flam that breaks the walls there (saves hard flam for ore), or keep the one in hand while it is hard enough (fewer swaps).");
            BlastTools.Register(Flam.Tool);
        }

        internal static bool On => on != null && on.Value;
        internal static BlastTool Tool { get { foreach (var t in BlastTools.All) { try { if (t.Held()) return t; } catch { } } return null; } }
        internal static int Reach(BlastTool t) => t.Radius() - 1;           // tiles from the centre the blast covers
        internal static List<Point> Area(Point aim, BlastTool t) => EClass._map.ListPointsInCircle(aim, t.Radius(), false, false);
        internal static bool InArea(Point p, Point aim, BlastTool t) => Math.Max(Math.Abs(p.x - aim.x), Math.Abs(p.z - aim.z)) <= Reach(t);
        // Planning counts what you could swap to (every flam you carry), not just the one in hand.
        private static int Hardness { get { var t = Tool; if (t == null) return 0; try { return t.StockHardness?.Invoke() ?? t.Hardness(); } catch { return t.Hardness(); } } }

        // The hardest wall or rock a blast at this aim would break (what the tool in hand must reach).
        internal static int Needed(Point aim, BlastTool t)
        {
            int need = 0;
            foreach (var q in Area(aim, t))
            {
                if (!CanBreak(q)) continue;
                if (q.HasObj) need = Math.Max(need, q.cell.matObj.hardness);
                if (q.HasBlock) need = Math.Max(need, q.matBlock.hardness);
            }
            return need;
        }

        // Stop AutoExplore as its own stops do (its Stop only takes its own message keys): turn it off, say why.
        internal static void Halt(string message)
        {
            MultiTool.Log("blast: " + message);
            try { AccessTools.Field(typeof(Explorer), "isEnable").SetValue(Explorer.Instance, false); }
            catch (Exception e) { UnityEngine.Debug.LogException(e); }
            Msg.SayRaw(message);
        }

        private static bool Mine => Explorer.Instance.AutoExplorerConfig.HandleMineables.Value;
        internal static bool Ready => On && !MultiTool.Active && Explorer.Instance != null && Explorer.Instance.IsRunning
            && EClass.pc != null && !EClass.pc.isDead && !EClass._zone.IsRegion && Mine && ZoneOk && Tool != null;
        private static bool ZoneOk => !EClass._zone.IsPCFaction && !(EClass._zone.HasLaw && !(EClass._zone is Zone_Vernis));

        private static int Key(Point p) => p.x + p.z * EClass._map.Size;
        private static FailSet Failed
        {
            get { if (failedZone != EClass._zone) { failed.Clear(); failedZone = EClass._zone; } return failed; }
        }

        // A wall the blast may break. No visibility needed: the cast itself is the check.
        internal static bool Breakable(Point p) => p.IsInBounds && !Failed.Contains(Key(p)) && CanBreak(p);

        private static bool CanBreak(Point p)
        {
            if (!p.IsInBounds) return false;
            if (!p.HasBlock) // a rock standing on open ground (huge rock, ore rock, crystal): what a pickaxe mines
            {
                var req = p.HasObj ? p.sourceObj.reqHarvest : null;
                if (req == null || req.Length == 0 || req[0] != "mining" || p.cell.matObj.hardness > Hardness || !OwnLand.ObjOk(p)) return false;
                string rock = p.cell.GetObjName();
                return string.IsNullOrEmpty(rock) || !Explorer.Instance.IgnoreList.Mining.Contains(rock);
            }
            if (p.matBlock.hardness > Hardness) return false;
            // Ore veins and the like sit on the wall: the blast breaks them first (same hardness rule), then the wall.
            if (p.HasObj)
            {
                if (p.cell.matObj.hardness > Hardness || !OwnLand.ObjOk(p)) return false;
                string obj = p.cell.GetObjName();
                if (!string.IsNullOrEmpty(obj) && Explorer.Instance.IgnoreList.Mining.Contains(obj)) return false;
            }
            var ignore = Explorer.Instance.IgnoreList.Mining; string name = p.cell.GetBlockName();
            if (!string.IsNullOrEmpty(name) && ignore.Contains(name)) return false;
            return OwnLand.WallOk(p);
        }

        // Non-hostile characters other than you inside the blast (you walk out of it before firing).
        private static bool Others(Point aim, BlastTool id) =>
            EClass._map.charas.Any(c => !c.IsPC && c.IsAliveInCurrentZone && InArea(c.pos, aim, id) && !c.IsHostile(EClass.pc));

        // Non-hostile characters inside the blast (you count: stand outside it).
        internal static bool Safe(Point aim, BlastTool id) =>
            !EClass._map.charas.Any(c => c.IsAliveInCurrentZone && InArea(c.pos, aim, id) && (c.IsPC || !c.IsHostile(EClass.pc)));

        // ---- Chunk tracking: our own, no whole-map scans -------------------------------------------------------
        // The map is split into 8x8 chunks. A chunk where you have seen a wall you could break is pending; it drops off
        // once nothing breakable is left in it. The chunk being worked is finished first, then the pending chunk
        // nearest you. Only the chunks around you (for new sightings) and the chosen chunk are ever looked at.
        private const int C = 8, Around = 3; // chunk side; chunks each way from you checked for new sightings
        private static readonly HashSet<int> pending = new HashSet<int>();
        private static readonly Dictionary<int, int> stuck = new Dictionary<int, int>(); // chunk -> turn it may retry
        private static Zone pendingZone;
        private static int current = -1;

        internal static void Reset() { current = -1; }

        private static int ChunkOf(int x, int z) => (x / C) + (z / C) * 1000;
        private static IEnumerable<Point> Cells(int chunk)
        {
            int cx = chunk % 1000 * C, cz = chunk / 1000 * C;
            for (int z = cz; z < cz + C; z++) for (int x = cx; x < cx + C; x++) { var p = new Point(x, z); if (p.IsInBounds) yield return p; }
        }
        private static Point Centre(int chunk) => new Point(chunk % 1000 * C + C / 2, chunk / 1000 * C + C / 2);

        private static void Track()
        {
            if (pendingZone != EClass._zone) { pending.Clear(); stuck.Clear(); backlog.Clear(); pendingZone = EClass._zone; current = -1; }
            var pc = EClass.pc.pos; int px = pc.x / C, pz = pc.z / C;
            for (int z = pz - Around; z <= pz + Around; z++)
                for (int x = px - Around; x <= px + Around; x++)
                {
                    if (x < 0 || z < 0) continue;
                    int k = x + z * 1000;
                    if (pending.Contains(k)) continue;
                    foreach (var p in Cells(k)) if ((p.cell.isSeen && Breakable(p)) || Unseen(p)) { pending.Add(k); break; }
                }
        }

        // Open ground not yet seen: walking there reveals the walls around it.
        private static bool Unseen(Point p) => !p.cell.isSeen && !p.IsBlocked && !p.IsWater && !Failed.Contains(Key(p));

        private static bool Stuck(int k) => stuck.TryGetValue(k, out int until) && EClass.player.stats.turns < until;

        // The next blast, or null when no pending chunk has one (AutoExplore's own search takes back over).
        internal static AIAct Next()
        {
            var id = Tool;
            Track();
            var pc = EClass.pc.pos;
            for (int guard = 0; guard < 64; guard++)
            {
                if (current < 0 || !pending.Contains(current) || Stuck(current))
                {
                    current = -1; int bestD = int.MaxValue;
                    foreach (var k in pending) { if (Stuck(k)) continue; int d = Centre(k).Distance(pc); if (d < bestD) { bestD = d; current = k; } }
                    if (current < 0) return FromBacklog(id); // every chunk done: final cleanup
                }
                var aim = BestAim(current, id, out bool anyLeft);
                if (aim != null) return new BlastJob(id, aim);
                // Nothing to aim at yet: walk through the chunk to its nearest unseen open ground, then look again.
                Point look = null; int lookD = int.MaxValue;
                foreach (var c in Cells(current)) if (Unseen(c)) { int d = c.Distance(pc); if (d < lookD) { lookD = d; look = c; } }
                if (look != null) return new BlastScoutJob(look);
                if (!anyLeft) pending.Remove(current);                   // seen through and cleared: drop it
                else stuck[current] = EClass.player.stats.turns + 200;    // walls left but no way to aim yet: later
                MultiTool.Log("blast chunk " + current + (anyLeft ? " set aside for now" : " cleared"));
                current = -1;
            }
            return null;
        }

        // Fewer blasts and less walking: aims are open tiles or wall faces (walls beside open ground, so they can be
        // seen) whose square breaks at least one wall of this chunk. Score: walls broken (anywhere, not just this
        // chunk), with a bonus when it can be cast from where you stand, less the walk otherwise. So it works from
        // whichever side it is already on rather than heading for a set side.
        private const int CastRange = 8;
        private static Point BestAim(int chunk, BlastTool id, out bool anyLeft)
        {
            anyLeft = false;
            var pc = EClass.pc.pos; int e = Reach(id);
            Point best = null; int bestScore = int.MinValue;
            int cx = chunk % 1000 * C, cz = chunk / 1000 * C;
            for (int z = cz - e; z < cz + C + e; z++)
                for (int x = cx - e; x < cx + C + e; x++)
                {
                    var p = new Point(x, z);
                    if (!p.IsInBounds || Failed.Contains(Key(p))) continue;
                    bool inChunk = x >= cx && x < cx + C && z >= cz && z < cz + C;
                    if (inChunk && !anyLeft && Breakable(p)) anyLeft = true;
                    if (p.IsBlocked && !(id.AimAtWalls && Breakable(p) && Face(p))) continue;
                    if (Others(p, id)) continue; // a pet or neutral standing there now: pick another aim, not a skip later
                    int n = 0, mine = 0;
                    foreach (var q in Area(p, id))
                        if (Breakable(q)) { n++; if (q.x >= cx && q.x < cx + C && q.z >= cz && q.z < cz + C) mine++; }
                    if (mine == 0) continue;
                    int d = p.Distance(pc);
                    bool fromHere = d <= CastRange && !InArea(pc, p, id) && Los.IsVisible(pc, p);
                    int score = n * 3 + (fromHere ? 6 : -d);
                    if (score > bestScore) { best = p; bestScore = score; }
                }
            return best;
        }

        private static bool Face(Point p)
        {
            foreach (var d in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var n = new Point(p.x + d.Item1, p.z + d.Item2);
                if (n.IsInBounds && !n.IsBlocked) return true;
            }
            return false;
        }

        internal static void ScoutFailed(Point p) { Failed.Add(Key(p)); MultiTool.Log("blast scout to " + p + " failed"); }

        // A blast that couldn't go off marks its aim, so the next pick differs.
        // ---- Backlog: walls a skipped blast would have broken, for a final cleanup with fresh aims -----------------
        private static readonly HashSet<int> backlog = new HashSet<int>();
        private static Point FromKey(int k) => new Point(k % EClass._map.Size, k / EClass._map.Size);

        // Nearest backlogged wall first; aim from any tile whose blast covers it, with nobody non-hostile in that
        // blast right now and you outside it, best coverage first. Walls already gone drop out.
        private static AIAct FromBacklog(BlastTool id)
        {
            backlog.RemoveWhere(k => !CanBreak(FromKey(k)));
            var pc = EClass.pc.pos; int e = Reach(id);
            foreach (var k in backlog.OrderBy(k => FromKey(k).Distance(pc)).Take(12).ToList())
            {
                var wall = FromKey(k);
                Point best = null; int bestScore = int.MinValue;
                for (int dz = -e; dz <= e; dz++)
                    for (int dx = -e; dx <= e; dx++)
                    {
                        var a = new Point(wall.x + dx, wall.z + dz);
                        if (!a.IsInBounds || Failed.Contains(Key(a))) continue;
                        if (a.IsBlocked && !(id.AimAtWalls && CanBreak(a) && Face(a))) continue;
                        if (!Safe(a, id)) continue;
                        int n = 0; foreach (var q in Area(a, id)) if (CanBreak(q)) n++;
                        int score = n * 3 - a.Distance(pc);
                        if (score > bestScore) { best = a; bestScore = score; }
                    }
                if (best != null) { MultiTool.Log("blast cleanup of " + wall + " from " + best); return new BlastJob(id, best); }
            }
            return null;
        }

        internal static void Done(bool blasted, Point aim, string why = null)
        {
            if (blasted) return;
            MultiTool.Log("blast at " + aim + " skipped: " + why);
            Failed.Add(Key(aim));
            foreach (var q in Area(aim, Tool ?? Flam.Tool)) if (CanBreak(q)) backlog.Add(Key(q)); // for the final cleanup
        }

        internal static bool NeedsRest() { var t = Tool; try { return t?.NeedsRest != null && t.NeedsRest(); } catch { return false; } }

        [HarmonyPatch(typeof(Explorer), "NeedsRest")]
        private static class RestFirst
        {
            private static void Postfix(ref bool __result) { if (!__result && Ready && NeedsRest()) __result = true; }
        }

        // Bare-handed mining is not what you asked for.
        [HarmonyPatch(typeof(AIActionFinder), "ClassifyApproach"), HarmonyPriority(Priority.Low)]
        private static class EarlySearch
        {
            private static void Postfix(ref AIAct __result) { if (Ready && __result is TaskMine) __result = null; }
        }

        [HarmonyPatch(typeof(AIActionFinder), nameof(AIActionFinder.FindMineables)), HarmonyPriority(Priority.Low)]
        private static class MineSearch
        {
            private static void Postfix(List<AIAct> __result) { if (Ready) __result.RemoveAll(a => a is TaskMine); }
        }

        // While the sweep has a next blast, it is the only thing to do; when it ends, AutoExplore carries on.
        [HarmonyPatch(typeof(AIActionFinder), nameof(AIActionFinder.FindPotentialActions)), HarmonyPriority(Priority.Low)]
        private static class SweepFirst
        {
            private static void Postfix(ref List<AIAct> __result)
            {
                if (!Ready) { Reset(); return; }
                var next = NeedsRest() ? null : Next();
                if (next != null) __result = new List<AIAct> { next };
                else __result?.RemoveAll(a => a is TaskMine);
            }
        }
    }

    // Walk to a spot outside the blast with a clear view of the aim tile, then fire there.
    public sealed class BlastJob : AIAct
    {
        private readonly BlastTool tool;
        private readonly Point aim;
        internal BlastJob(BlastTool tool, Point aim) { this.tool = tool; this.aim = aim.Copy(); }

        public override Point GetDestination() => aim;
        public override string Name => L.T(tool.Name);
        public override bool CanManualCancel() => true;

        public override IEnumerable<Status> Run()
        {
            if (Blast.Tool != tool) yield break;
            int e = Blast.Reach(tool);
            foreach (var st in FightAny()) yield return st;
            // Stand just outside the blast, near you and near the aim, with a clear view of it.
            var spots = EClass._map.ListPointsInCircle(aim, e + 5, false, false)
                .Where(s => !Blast.InArea(s, aim, tool) && !s.IsBlocked && (!s.HasChara || s.Equals(owner.pos)) && Los.IsVisible(s, aim))
                .OrderBy(s => s.Distance(owner.pos) + 2 * s.Distance(aim)).Take(4).ToList(); // near the aim too: dark caves show little
            var why = new List<string>();
            foreach (var spot in spots)
            {
                if (!owner.pos.Equals(spot)) yield return DoGoto(spot, 0, false, () => Status.Running);
                if (Combat.Enemy() != null) { foreach (var st in FightAny()) yield return st; yield break; } // the same blast is planned again after
                if (!owner.pos.Equals(spot)) { why.Add("unreachable " + spot); continue; }
                if (!aim.IsSync) yield return Status.Running; // sight refreshes after the step
                if (!aim.IsSync || !Los.IsVisible(owner.pos, aim)) { why.Add("no view from " + spot + (aim.IsSync ? "" : " (not in sight)")); continue; }
                if (tool.NeedsRest != null && tool.NeedsRest()) yield break; // AutoExplore rests; same blast after
                for (int wait = 0; wait < 5 && !Blast.Safe(aim, tool); wait++) yield return Status.Running; // let them move off
                if (!Blast.Safe(aim, tool)) { Blast.Done(false, aim, "someone non-hostile in the blast"); yield break; }
                if (tool.Arm != null && !tool.Arm(Blast.Needed(aim, tool))) yield break; // it stopped AutoExplore, saying why
                if (!tool.CanFire(owner, aim)) { why.Add("refused from " + spot); continue; }
                bool fired = tool.Fire(owner, aim);
                Blast.Done(fired, aim, fired ? null : "did not go off");
                if (fired && tool.TakesTurn) yield return Status.Running;
                yield break;
            }
            Blast.Done(false, aim, spots.Count == 0 ? "nowhere to stand with a view" : string.Join("; ", why)); // treat it as a wall
        }

        // An enemy in sight: auto-combat it (in place with Fight in Place on), then carry on with the sweep.
        private IEnumerable<Status> FightAny()
        {
            for (int round = 0; round < 8; round++)
            {
                var enemy = Combat.Enemy();
                if (enemy == null) yield break;
                yield return Do(Combat.On ? new HoldCombat(enemy) : new GoalAutoCombat(enemy), () => Status.Running);
                Combat.Release();
            }
        }
    }
    // Walk into a chunk's unseen open ground, so its walls come into view. Unreachable: marked, not retried.
    public sealed class BlastScoutJob : AIAct
    {
        private readonly Point to;
        internal BlastScoutJob(Point to) { this.to = to.Copy(); }
        public override Point GetDestination() => to;
        public override string Name => L.T("Blast mining: scouting");
        public override bool CanManualCancel() => true;
        public override IEnumerable<Status> Run()
        {
            bool failed = false;
            yield return DoGoto(to, 0, false, () => { failed = true; return Status.Running; });
            if (failed || !to.cell.isSeen) Blast.ScoutFailed(to);
        }
    }

    // Flam and mega flam (thrown explosives): radius 2 + the item's blast size, breaks up to its material's hardness.
    // Each blast throws one; when the held stack runs out, the next stack of the same kind goes into your hand.
    internal static class Flam
    {
        // Refill order: the same item and material; then the same item at least as hard; then any other thrown
        // explosive at least as hard (softest first, saving the harder ones); then the hardest one left.
        // What may be swapped to: every thrown explosive you carry, or only the kind in hand (setting).
        private static List<Thing> Stock()
        {
            bool both = Blast.kinds == null || Blast.kinds.Value == Blast.FlamKinds.Both;
            return EClass.pc.things.List(x => x.trait is TraitThrownExplosive && !x.isDestroyed && x.Num > 0 && (both || kind == null || x.id == kind), onlyAccessible: true);
        }
        // Swapping puts the held stack back in your pack. A full pack is fine (the held stack keeps its slot); only an
        // overflowing one (more items than slots) makes the game drop it, the same rule as changing hands yourself.
        private static bool RoomToSwap()
        {
            if (HeldNow == null || !EClass.pc.things.IsOverflowing()) return true;
            Blast.Halt(L.T("AutoExplore stopped: your pack is overflowing, so the flam stacks can't be swapped.")); return false;
        }
        private static Thing Next(Chara c, string id, SourceMaterial.Row mat, int hard)
        {
            var all = Stock();
            return all.Where(x => x.id == id && x.material == mat).FirstOrDefault()
                ?? all.Where(x => x.id == id && (x.material?.hardness ?? 0) >= hard).OrderBy(x => x.material?.hardness ?? 0).FirstOrDefault()
                ?? all.Where(x => (x.material?.hardness ?? 0) >= hard).OrderBy(x => x.material?.hardness ?? 0).FirstOrDefault()
                ?? all.OrderByDescending(x => x.material?.hardness ?? 0).FirstOrDefault(); // softer ones still break the softer walls
        }

        private static Thing HeldNow => EClass.pc?.Tool is Thing t && t.trait is TraitThrownExplosive && !t.isDestroyed && t.Num > 0 ? t : null;
        private static string kind; // the kind last held (flam or mega flam), kept after the hand empties
        private static Thing Held { get { var t = HeldNow; if (t != null) kind = t.id; return t; } }
        internal static readonly BlastTool Tool = new BlastTool
        {
            Name = "Blast mining",
            Held = () => Held != null,
            Radius = () => 2 + (Held?.Evalue(666) ?? 0),
            Hardness = () => Held?.material?.hardness ?? 0,
            NeedsRest = () => false,
            StockHardness = () => Math.Max(Held?.material?.hardness ?? 0, Stock().Select(x => x.material?.hardness ?? 0).DefaultIfEmpty(0).Max()),
            AimAtWalls = false,
            TakesTurn = true,
            Arm = need =>
            {
                var h = Held;
                bool keep = Blast.choice != null && Blast.choice.Value == Blast.FlamChoice.KeepInHand;
                int heldHard = h?.material?.hardness ?? 0;
                if (h != null && heldHard >= need && (keep || !Stock().Any(x => x != h && (x.material?.hardness ?? 0) >= need && (x.material?.hardness ?? 0) < heldHard)))
                    return true; // in hand already does it (and, choosing softest, nothing softer would)
                // Softest stack that breaks it: the same item first (keeps the blast size), then any.
                var pick = Stock().Where(x => (x.material?.hardness ?? 0) >= need).OrderBy(x => h != null && x.id == h.id ? 0 : 1).ThenBy(x => x.material?.hardness ?? 0).FirstOrDefault();
                if (pick == null) { Blast.Halt(L.T("AutoExplore stopped: no flam left hard enough for the walls here.")); return false; }
                if (!RoomToSwap()) return false;
                EClass.player.SetCurrentHotItem(new HotItemHeld(pick)); MultiTool.Log("blast: swapped to " + pick.Name + " for hardness " + need);
                return true;
            },
            CanFire = (c, aim) => Held is Thing t && ActThrow.CanThrow(c, t, null, aim) && c.CanSeeLos(aim),
            Fire = (c, aim) =>
            {
                var t = Held; if (t == null) return false;
                string id = t.id; var mat = t.material; int hard = mat?.hardness ?? 0;
                ActThrow.Throw(c, aim, t.Split(1)); // as the game's own AI throws: one from the stack, explodes where it lands
                bool ok = true;
                if (Held == null) // that was the last of the stack: take up the next, as the lockpicks do
                {
                    var next = Next(c, id, mat, hard);
                    if (next != null && RoomToSwap()) { EClass.player.SetCurrentHotItem(new HotItemHeld(next)); MultiTool.Log("blast: took up " + next.Name); }
                    else if (Stock().Count == 0) Blast.Halt(L.T("AutoExplore stopped: out of flam."));
                }
                return ok;
            },
        };
    }
}
