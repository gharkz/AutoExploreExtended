using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using Elin_AutoExplore;
using HarmonyLib;
using Explorer = Elin_AutoExplore.Plugin;

namespace AutoExploreExtended
{
    // Psi-Blast mining (PSI User Class): holding Psi-Blast or Psi-Flare in Mining or Combined mode, AutoExplore blasts
    // walls instead of digging them. Found by element id; does nothing unless PSI User Class is installed.
    //  - The blast hits everyone in its radius, you included: you stand outside it, and any non-hostile character in
    //    it (allies, neutrals, pets) calls the cast off.
    //  - It breaks every wall and object in the radius, so never in towns (crime) or on your own land.
    //  - Too little mana: the job ends and AutoExplore rests or meditates as it always does.
    internal static class PsiBlast
    {
        internal const int Blast = 79414, Flare = 79415;
        private static ConfigEntry<bool> on;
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
            on = c.Bind("Psi-Blast", "Enabled", true,
                "Needs PSI User Class. Holding Psi-Blast or Psi-Flare in Mining or Combined mode, blast walls row by row from a safe distance.");
        }

        internal static bool On => on != null && on.Value;
        internal static HotItemAct Held => EClass.player?.currentHotItem is HotItemAct h && (h.id == Blast || h.id == Flare) ? h : null;
        // The game's explosion radius (flam 2, mega flam 3). Its circle is really a square: 3x3 and 5x5.
        internal static int Radius(int id) => id == Flare ? 3 : 2;
        internal static int Reach(int id) => Radius(id) - 1;                 // tiles from the centre the blast covers
        internal static List<Point> Area(Point aim, int id) => EClass._map.ListPointsInCircle(aim, Radius(id), false, false);
        internal static bool InArea(Point p, Point aim, int id) => System.Math.Max(System.Math.Abs(p.x - aim.x), System.Math.Abs(p.z - aim.z)) <= Reach(id);
        // Psi-Blast holds the shared level; hardness = level + 10.
        internal static int Hardness => (EClass.pc.elements.GetElement(Blast)?.Value ?? 0) + 10;

        private static bool Mine => Explorer.Instance.AutoExplorerConfig.HandleMineables.Value;
        // Only with PSI User Class installed (its Psi-Blast element exists).
        internal static bool PsiInstalled => EClass.sources?.elements?.map?.ContainsKey(Blast) ?? false;
        internal static bool Ready => On && PsiInstalled && !MultiTool.Active && Explorer.Instance != null && Explorer.Instance.IsRunning
            && EClass.pc != null && !EClass.pc.isDead && Held != null && !EClass._zone.IsRegion && Mine && ZoneOk;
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

        // Non-hostile characters inside the blast (you count: stand outside it).
        internal static bool Safe(Point aim, int id) =>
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
            int id = Held.id;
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
                if (aim != null) return new PsiBlastJob(id, aim);
                // Nothing to aim at yet: walk through the chunk to its nearest unseen open ground, then look again.
                Point look = null; int lookD = int.MaxValue;
                foreach (var c in Cells(current)) if (Unseen(c)) { int d = c.Distance(pc); if (d < lookD) { lookD = d; look = c; } }
                if (look != null) return new PsiScoutJob(look);
                if (!anyLeft) pending.Remove(current);                   // seen through and cleared: drop it
                else stuck[current] = EClass.player.stats.turns + 200;    // walls left but no way to aim yet: later
                MultiTool.Log("psi-blast chunk " + current + (anyLeft ? " set aside for now" : " cleared"));
                current = -1;
            }
            return null;
        }

        // Fewer blasts and less walking: aims are open tiles or wall faces (walls beside open ground, so they can be
        // seen) whose square breaks at least one wall of this chunk. Score: walls broken (anywhere, not just this
        // chunk), with a bonus when it can be cast from where you stand, less the walk otherwise. So it works from
        // whichever side it is already on rather than heading for a set side.
        private const int CastRange = 8;
        private static Point BestAim(int chunk, int id, out bool anyLeft)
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
                    if (p.IsBlocked && !(Breakable(p) && Face(p))) continue;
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

        internal static void ScoutFailed(Point p) { Failed.Add(Key(p)); MultiTool.Log("psi-blast scout to " + p + " failed"); }

        // A blast that couldn't go off marks its aim, so the next pick differs.
        // ---- Backlog: walls a skipped blast would have broken, for a final cleanup with fresh aims -----------------
        private static readonly HashSet<int> backlog = new HashSet<int>();
        private static Point FromKey(int k) => new Point(k % EClass._map.Size, k / EClass._map.Size);

        // Nearest backlogged wall first; aim from any tile whose blast covers it, with nobody non-hostile in that
        // blast right now and you outside it, best coverage first. Walls already gone drop out.
        private static AIAct FromBacklog(int id)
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
                        if (a.IsBlocked && !(CanBreak(a) && Face(a))) continue;
                        if (!Safe(a, id)) continue;
                        int n = 0; foreach (var q in Area(a, id)) if (CanBreak(q)) n++;
                        int score = n * 3 - a.Distance(pc);
                        if (score > bestScore) { best = a; bestScore = score; }
                    }
                if (best != null) { MultiTool.Log("psi-blast cleanup of " + wall + " from " + best); return new PsiBlastJob(id, best); }
            }
            return null;
        }

        internal static void Done(bool blasted, Point aim, string why = null)
        {
            if (blasted) return;
            MultiTool.Log("psi-blast at " + aim + " skipped: " + why);
            Failed.Add(Key(aim));
            foreach (var q in Area(aim, Held?.id ?? Blast)) if (CanBreak(q)) backlog.Add(Key(q)); // for the final cleanup
        }

        internal static bool ShortOfMana()
        {
            var h = Held; if (h == null) return false;
            return EClass.pc.mana.value < System.Math.Max(1, ((EClass.pc.elements.GetElement(h.id) as Act) ?? h.act).GetCost(EClass.pc).cost);
        }

        [HarmonyPatch(typeof(Explorer), "NeedsRest")]
        private static class RestForMana
        {
            private static void Postfix(ref bool __result) { if (!__result && Ready && ShortOfMana()) __result = true; }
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
                var next = ShortOfMana() ? null : Next();
                if (next != null) __result = new List<AIAct> { next };
                else __result?.RemoveAll(a => a is TaskMine);
            }
        }
    }

    // Walk to a spot outside the blast with a clear view of the aim tile, then cast there.
    public sealed class PsiBlastJob : AIAct
    {
        private readonly int id;
        private readonly Point aim;
        internal PsiBlastJob(int id, Point aim) { this.id = id; this.aim = aim.Copy(); }

        public override Point GetDestination() => aim;
        public override string Name => EClass.sources.elements.map.TryGetValue(id)?.GetName() ?? "Psi-Blast";
        public override bool CanManualCancel() => true;

        public override IEnumerable<Status> Run()
        {
            var held = PsiBlast.Held;
            if (held == null || held.id != id) yield break;
            int e = PsiBlast.Reach(id);
            // Your own learned ability: the hotbar's copy has level 0 (a lower cast chance, fizzles).
            var act = owner.elements.GetElement(id) as Act ?? held.act;
            foreach (var st in FightAny()) yield return st;
            // Stand just outside the blast, nearest to you, with a clear view of the aim.
            var spots = EClass._map.ListPointsInCircle(aim, e + 5, false, false)
                .Where(s => !PsiBlast.InArea(s, aim, id) && !s.IsBlocked && (!s.HasChara || s.Equals(owner.pos)) && Los.IsVisible(s, aim))
                .OrderBy(s => s.Distance(owner.pos)).Take(4).ToList();
            var why = new List<string>();
            foreach (var spot in spots)
            {
                if (!owner.pos.Equals(spot)) yield return DoGoto(spot, 0, false, () => Status.Running);
                if (Combat.Enemy() != null) { foreach (var st in FightAny()) yield return st; yield break; } // the same blast is planned again after
                if (!owner.pos.Equals(spot)) { why.Add("unreachable " + spot); continue; }
                if (!aim.IsSync) yield return Status.Running; // sight refreshes after the step
                if (!aim.IsSync || !Los.IsVisible(owner.pos, aim)) { why.Add("no view from " + spot + (aim.IsSync ? "" : " (not in sight)")); continue; }
                if (owner.mana.value < System.Math.Max(1, act.GetCost(owner).cost)) yield break; // AutoExplore rests; same blast after
                for (int wait = 0; wait < 5 && !PsiBlast.Safe(aim, id); wait++) yield return Status.Running; // let them move off
                if (!PsiBlast.Safe(aim, id)) { PsiBlast.Done(false, aim, "someone non-hostile in the blast"); yield break; }
                if (!act.CanPerform(owner, null, aim)) { why.Add("cast refused from " + spot); continue; }
                owner.UseAbility(act, null, aim);
                PsiBlast.Done(true, aim);
                yield break;
            }
            PsiBlast.Done(false, aim, spots.Count == 0 ? "nowhere to stand with a view" : string.Join("; ", why)); // treat it as a wall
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
    public sealed class PsiScoutJob : AIAct
    {
        private readonly Point to;
        internal PsiScoutJob(Point to) { this.to = to.Copy(); }
        public override Point GetDestination() => to;
        public override string Name => "Psi-Blast scouting";
        public override bool CanManualCancel() => true;
        public override IEnumerable<Status> Run()
        {
            bool failed = false;
            yield return DoGoto(to, 0, false, () => { failed = true; return Status.Running; });
            if (failed || !to.cell.isSeen) PsiBlast.ScoutFailed(to);
        }
    }
}
