using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using Elin_AutoExplore;
using HarmonyLib;

namespace AutoExploreExtended
{
    // Pickup filter by item kind (on top of AutoExplore's own pickup name list): Off, Blacklist (leave the listed
    // items) or Whitelist (pick up only them). Entries are item ids or names ("log", "cut stone"), or a category id
    // ("door"). Off and empty by default; the checklist offers the usual weight hogs first.
    internal static class PickupFilter
    {
        private static ConfigEntry<MaterialFilter> mode;
        private static ConfigEntry<string> black, white;
        private static HashSet<string> active = new HashSet<string>();
        private static System.Text.RegularExpressions.Regex patterns; // entries with * (AutoExplore's wildcard rules)

        // Offered first in the checklist (not selected): soil chunks, logs, ore, stone, cut stone, doors.
        private static readonly string[] Common = { "chunk", "log", "ore", "rock", "cutstone", "door" };

        internal static void Bind(ConfigFile c)
        {
            mode = c.Bind("Pickup filter", "Mode", MaterialFilter.Off, "Pickup by item kind: Off, Blacklist (leave the listed items on the ground) or Whitelist (pick up only them).");
            black = c.Bind("Pickup filter", "Blacklist", "", "Items AutoExplore leaves where they lie (Blacklist mode). Comma separated ids or names.");
            white = c.Bind("Pickup filter", "Whitelist", "", "The only items AutoExplore picks up (Whitelist mode). Comma separated ids or names.");
            Refresh();
        }

        private static void Refresh()
        {
            var src = mode.Value == MaterialFilter.Whitelist ? white.Value : mode.Value == MaterialFilter.Blacklist ? black.Value : "";
            var all = TextArea.Entries(src ?? "");
            active = new HashSet<string>(all.Where(n => !Restrictions.IsPattern(n)).Select(n => n.Trim().ToLowerInvariant()));
            patterns = Restrictions.Patterns(all);
        }

        // Names resolve to ids; ids and category ids stay as they are.
        private static Dictionary<string, string> byName;
        private static string Key(string s)
        {
            var k = s.Trim().ToLowerInvariant();
            if (byName == null && EClass.sources?.things != null)
            {
                byName = new Dictionary<string, string>();
                foreach (var r in EClass.sources.things.rows)
                { var n = r.GetName().Trim().ToLowerInvariant(); if (n.Length > 0 && !byName.ContainsKey(n)) byName[n] = r.id.ToLowerInvariant(); }
            }
            if (EClass.sources?.things?.map != null && EClass.sources.things.map.ContainsKey(k)) return k; // already an id
            return byName != null && byName.TryGetValue(k, out var id) ? id : k;
        }

        internal static bool Allowed(Thing t)
        {
            if (mode == null || mode.Value == MaterialFilter.Off || t == null) return true;
            // An entry matches the item's id, its plain name (several items share one: "log") or its category ("door").
            bool listed = active.Contains(t.id.ToLowerInvariant()) || active.Contains((t.source?.GetName() ?? "").Trim().ToLowerInvariant())
                || active.Contains((t.source?.name ?? "").Trim().ToLowerInvariant())
                || (t.category != null && active.Contains(t.category.id.ToLowerInvariant()))
                || (patterns != null && (patterns.IsMatch(IgnoreNames.Key(t.source?.GetName() ?? "")) || patterns.IsMatch(IgnoreNames.Key(t.Name ?? "")) || patterns.IsMatch(t.id.ToLowerInvariant())));
            return mode.Value == MaterialFilter.Blacklist ? !listed : listed;
        }

        [HarmonyPatch(typeof(AIActionFinder), nameof(AIActionFinder.CanPick))]
        private static class Patch
        {
            private static void Postfix(Thing thing, ref bool __result) { if (__result && !Allowed(thing)) __result = false; }
        }

        // The game's own walk-over pickup never asks AutoExplore. Only while AutoExplore is running, it obeys the
        // filter too; walking yourself picks up as the game always does.
        [HarmonyPatch(typeof(Chara), nameof(Chara.Pick))]
        private static class WalkOver
        {
            private static bool Prefix(Chara __instance, Thing t, ref Thing __result)
            {
                if (!__instance.IsPC || t == null || !(t.parent is Zone) || t.placeState != PlaceState.roaming) return true;
                if (Elin_AutoExplore.Plugin.Instance == null || !Elin_AutoExplore.Plugin.Instance.IsRunning || Allowed(t)) return true;
                __result = t; // left where it lies
                return false;
            }
        }

        // ---- Settings window -------------------------------------------------------------------------------------
        internal static bool Handles(ConfigEntryBase e) => e.Definition.Section == "Pickup filter";

        internal static IEnumerable<UiRow> Rows(Action refresh)
        {
            yield return new UiRow { Label = L.T("Leave heavy loot behind, or pick up only what you list."), Note = true, Info = true };
            yield return new UiRow
            {
                Label = L.T("Filter"), Cells = new[] { "", L.T(mode.Value.ToString()), "" },
                CellClick = new Action<UiRow, int>[] { null, (r, _) => UiTable.Choose(L.T("Pickup filter"),
                    Enum.GetValues(typeof(MaterialFilter)).Cast<MaterialFilter>().Select(m => (L.T(m.ToString()), (Action)(() => { mode.Value = m; Refresh(); refresh(); }))).ToList(),
                    (int)mode.Value), null },
            };
            yield return ListRow("Blacklist", black, refresh);
            yield return ListRow("Whitelist", white, refresh);
        }

        private static UiRow ListRow(string kind, ConfigEntry<string> e, Action refresh)
        {
            int n = TextArea.Entries(e.Value ?? "").Count;
            return new UiRow
            {
                Label = L.T(kind), Cells = new[] { "", n == 0 ? L.T("(empty)") : L.F("{0} items", n), "" },
                CellClick = new Action<UiRow, int>[] { null, (r, _) => TextArea.Open(L.T("Pickup") + " " + L.T(kind), e.Value ?? "",
                    text => { e.Value = string.Join(",", TextArea.Entries(text)); Refresh(); refresh(); },
                    L.T("Comma separated item ids or names (log, cut stone), or door for every door. * matches any text (e.g. *garbage* for burnable and unburnable garbage)."), Options(e)), null },
            };
        }

        private static TextAreaOptions Options(ConfigEntry<string> e) => new TextAreaOptions
        {
            Key = Key,
                Covers = Restrictions.Covering,
            Choices = () =>
            {
                var rows = EClass.sources.things.rows;
                string Name(string id) => id == "door" ? "door" : rows.FirstOrDefault(r => r.id == id)?.GetName() ?? id;
                return new List<(string, List<string>)>
                {
                    (L.T("In the list"), TextArea.Entries(e.Value ?? "")),
                    (L.T("Common"), Common.Select(Name).ToList()),
                    (L.T("Everything else"), rows.Select(r => r.GetName()).Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList()),
                };
            },
        };
    }
}
