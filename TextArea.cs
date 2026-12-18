using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace AutoExploreExtended
{
    // Optional add-ons for a TextArea: validation and a checklist editor for comma-separated lists.
    internal sealed class TextAreaOptions
    {
        public Func<string, string> Validate;   // error text blocks saving (window stays open); null = fine
        public Func<string, string> Warn;       // shown but does not block
        public Func<List<(string section, List<string> names)>> Choices; // checklist sections; enables "Checklist"
        public Func<string, string> Key = n => n.Trim().ToLowerInvariant(); // when two names count as the same entry
        // Wildcard lists: given the entries, the first * pattern covering a name (null = none). Covered rows are highlighted.
        public Func<List<string>, Func<string, string>> Covers;
    }

    // A parchment window with a large wrapping text box, for long values (comma lists) the native one-line
    // name prompt cuts off. Enter or OK saves; Esc, Cancel or the close button leave the value unchanged.
    internal static class TextArea
    {
        internal static void Open(string title, string text, Action<string> onSave, string hint = null, TextAreaOptions opt = null)
        {
            opt = opt ?? new TextAreaOptions();
            if (opt.Covers != null && opt.Choices != null) hint = ((hint ?? "") + " " + L.T("Highlighted: covered by the * pattern shown after the name.")).Trim();
            UiTable.Window win = null;
            List<(UiRow row, string key)> checks = null;
            InputField field = null;
            bool done = false;
            var problem = new UiRow { Label = "", Note = true };
            Text problemLine = null;

            Func<bool> check = () =>
            {
                var err = opt.Validate?.Invoke(field.text);
                var warn = err == null ? opt.Warn?.Invoke(field.text) : null;
                UiTable.SetLabel(problem, err ?? warn ?? "");
                if (problemLine != null) problemLine.text = err ?? warn ?? "";
                return err == null;
            };
            Action save = () =>
            {
                if (done) return;
                var v = field.text.Replace("\r", "").Replace("\n", "");
                field.text = v;
                if (!check()) { field.ActivateInputField(); return; } // rejected: say why, stay open
                done = true; win.Layer.Close(); onSave(v);
            };
            Action cancel = () => { done = true; win.Layer.Close(); };

            bool merged = opt.Choices != null;
            var footer = new List<(string, Action)> { (L.T("Cancel"), cancel), (L.T("OK"), save) }; // primary action rightmost
            List<UiRow> rows;
            if (merged) rows = ChecklistRows(() => field, opt, c => checks = c);
            else
            {
                rows = new List<UiRow>();
                if (!string.IsNullOrEmpty(hint)) rows.Add(new UiRow { Label = hint, Note = true, Info = true });
                rows.Add(problem);
            }
            // Merged: one wide window, the text on the left and the checklist on the right.
            const float split = .46f;
            win = UiTable.Open(title, rows, new[] { 0f, 1f }, merged ? 1180 : 720, merged ? Fit(720) : 500, corner: footer, listFrom: merged ? split : 0f);
            win.Layer.SetOnKill(() => { done = true; });

            var parent = win.Layer.windows[0].transform;
            var font = win.Layer.GetComponentsInChildren<Text>(true).FirstOrDefault(x => x.font != null);
            Func<string, float, float, Color, Text> line = (name, top, h, color) =>
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(LayoutElement));
                go.GetComponent<LayoutElement>().ignoreLayout = true;
                var r = (RectTransform)go.transform; r.SetParent(parent, false);
                r.anchorMin = new Vector2(0, 1); r.anchorMax = new Vector2(split, 1); r.pivot = new Vector2(0, 1);
                r.offsetMin = new Vector2(34, -top - h); r.offsetMax = new Vector2(-10, -top);
                var x = go.GetComponent<Text>(); if (font != null) x.font = font.font;
                x.fontSize = 13; x.color = color; x.alignment = TextAnchor.UpperLeft; x.horizontalOverflow = HorizontalWrapMode.Wrap; x.raycastTarget = false;
                return x;
            };
            float boxTop = string.IsNullOrEmpty(hint) ? 112 : 156;
            if (merged)
            {
                float y = 96;
                if (!string.IsNullOrEmpty(hint)) { line("AEX hint", y, 60, UiTable.Ink).text = hint; y += 64; }
                problemLine = line("AEX problem", y, 22, UiTable.Warn); y += 26;
                var label = line("AEX box label", y, 40, UiTable.Ink); y += 44; // room to wrap in longer languages
                label.text = L.T("Raw list, as saved in the config file. Type here or select items on the right.");
                label.fontStyle = FontStyle.Bold;
                boxTop = y;
            }

            // Wildcard lists: below the text, every checklist name each * pattern covers (scrolls when long).
            Text covered = null;
            float boxBottom = 96;
            if (merged && opt.Covers != null)
            {
                const float panelH = 200;
                var head = line("AEX covered label", 0, 22, UiTable.Ink);
                var hr = (RectTransform)head.transform; hr.anchorMin = new Vector2(0, 0); hr.anchorMax = new Vector2(split, 0); hr.pivot = new Vector2(0, 0);
                hr.offsetMin = new Vector2(34, 96 + panelH + 4); hr.offsetMax = new Vector2(-10, 96 + panelH + 26);
                head.text = L.T("Items covered by * patterns"); head.fontStyle = FontStyle.Bold;
                covered = CoveredPanel(parent, win.Layer, font, split, 96, panelH);
                boxBottom = 96 + panelH + 32;
            }

            var box = new GameObject("AEX text area", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            box.GetComponent<LayoutElement>().ignoreLayout = true;
            var br = (RectTransform)box.transform; br.SetParent(parent, false);
            br.anchorMin = new Vector2(0, 0); br.anchorMax = new Vector2(merged ? split : 1, 1);
            br.offsetMin = new Vector2(34, boxBottom); br.offsetMax = new Vector2(merged ? -10 : -34, -boxTop);
            var bg = box.GetComponent<Image>(); bg.color = new Color(.38f, .28f, .16f, .12f);
            var outline = box.AddComponent<Outline>(); outline.effectColor = new Color(.38f, .28f, .16f, .45f); outline.effectDistance = new Vector2(1, -1);

            var tgo = new GameObject("AEX text", typeof(RectTransform), typeof(Text));
            var tr = (RectTransform)tgo.transform; tr.SetParent(box.transform, false);
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = new Vector2(10, 8); tr.offsetMax = new Vector2(-10, -8);
            var t = tgo.GetComponent<Text>();
            if (font != null) t.font = font.font;
            t.fontSize = 16; t.color = new Color(.20f, .14f, .08f);
            t.alignment = TextAnchor.UpperLeft; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = false;

            field = box.AddComponent<InputField>();
            field.textComponent = t;
            field.targetGraphic = bg;
            field.lineType = InputField.LineType.MultiLineSubmit; // wraps on screen; Enter submits
            field.caretColor = new Color(.20f, .14f, .08f);
            field.selectionColor = new Color(.38f, .28f, .16f, .35f);
            field.text = text ?? "";
            field.onEndEdit.AddListener(_ => { if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Ui.Guard(save); });
            // Typing keeps the checklist (when open) and the problem line in step.
            field.onValueChanged.AddListener(v => Ui.Guard(() =>
            {
                check();
                if (checks == null) return;
                Mark(checks, Entries(v), opt);
                if (covered) covered.text = CoveredText(checks, Entries(v), opt);
            }));
            check();
            if (checks != null) Mark(checks, Entries(field.text), opt);
            if (checks != null && covered) covered.text = CoveredText(checks, Entries(field.text), opt);
            field.ActivateInputField();
            field.Select();
            field.StartCoroutine(CaretToEnd(field));
        }

        // Cap a window height to the UI's own height (small laptop screens), keeping room around it.
        private static float Fit(float h)
        {
            var root = EClass.ui != null ? EClass.ui.transform.root as RectTransform : null; // the UI canvas
            float avail = root != null && root.rect.height > 0 ? root.rect.height * .88f : h;
            return Mathf.Max(420, Mathf.Min(h, avail));
        }

        // Unity selects everything on focus; put the caret at the end instead, so typing adds rather than replaces.
        private static System.Collections.IEnumerator CaretToEnd(InputField f)
        {
            yield return null;
            if (f == null) yield break;
            f.caretPosition = f.selectionAnchorPosition = f.selectionFocusPosition = f.text.Length;
            f.ForceLabelUpdate();
        }

        // Per * pattern: a bold "pattern (n)" header, then the names it covers one per line; capped so huge matches stay readable.
        private static string CoveredText(List<(UiRow row, string key)> checks, List<string> entries, TextAreaOptions opt)
        {
            var pats = entries.Where(e => e.IndexOf('*') >= 0).Distinct().ToList();
            if (pats.Count == 0) return L.T("(no * patterns in the list)");
            var names = checks.Select(c => c.row.Label ?? "").Where(n => n.Length > 0 && n.IndexOf('*') < 0).Distinct().ToList(); // a pattern doesn't cover itself
            var sb = new System.Text.StringBuilder();
            foreach (var p in pats)
            {
                var test = opt.Covers(new List<string> { p });
                var hit = test == null ? new List<string>() : names.Where(n => test(n) != null).ToList();
                sb.Append("<b>").Append(Safe(p)).Append("  (").Append(hit.Count).Append(")</b>\n");
                if (hit.Count == 0) sb.Append("    ").Append(L.T("nothing here")).Append("\n");
                foreach (var n in hit.Take(150)) sb.Append("    ").Append(Safe(n)).Append("\n");
                if (hit.Count > 150) sb.Append("    ").Append(L.F("… {0} more", hit.Count - 150)).Append("\n");
                sb.Append("\n");
            }
            return sb.ToString().TrimEnd();
        }
        private static string Safe(string s) => s.Replace("<", "‹").Replace(">", "›"); // rich text is on for the bold headers

        // A scrolling text panel at the bottom of the left column, its scrollbar copied from the checklist's.
        private static Text CoveredPanel(Transform parent, LayerList layer, Text font, float split, float bottom, float height)
        {
            var panel = new GameObject("AEX covered panel", typeof(RectTransform), typeof(Image), typeof(LayoutElement), typeof(ScrollRect));
            panel.GetComponent<LayoutElement>().ignoreLayout = true;
            var pr = (RectTransform)panel.transform; pr.SetParent(parent, false);
            pr.anchorMin = new Vector2(0, 0); pr.anchorMax = new Vector2(split, 0); pr.pivot = new Vector2(0, 0);
            pr.offsetMin = new Vector2(34, bottom); pr.offsetMax = new Vector2(-10, bottom + height);
            panel.GetComponent<Image>().color = new Color(.38f, .28f, .16f, .07f);
            var po = panel.AddComponent<Outline>(); po.effectColor = new Color(.38f, .28f, .16f, .45f); po.effectDistance = new Vector2(1, -1);

            var vp = new GameObject("viewport", typeof(RectTransform), typeof(RectMask2D));
            var vr = (RectTransform)vp.transform; vr.SetParent(pr, false);
            vr.anchorMin = Vector2.zero; vr.anchorMax = Vector2.one; vr.offsetMin = new Vector2(8, 6); vr.offsetMax = new Vector2(-24, -6);

            var tgo = new GameObject("text", typeof(RectTransform), typeof(Text), typeof(ContentSizeFitter));
            var tr = (RectTransform)tgo.transform; tr.SetParent(vr, false);
            tr.anchorMin = new Vector2(0, 1); tr.anchorMax = new Vector2(1, 1); tr.pivot = new Vector2(.5f, 1); tr.offsetMin = tr.offsetMax = Vector2.zero;
            tgo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var t = tgo.GetComponent<Text>(); if (font != null) t.font = font.font;
            t.fontSize = 14; t.color = new Color(.20f, .14f, .08f); t.alignment = TextAnchor.UpperLeft;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.supportRichText = true; t.raycastTarget = false;

            var sr = panel.GetComponent<ScrollRect>();
            sr.viewport = vr; sr.content = tr; sr.horizontal = false; sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 30;
            var src = layer.scroll != null ? layer.scroll.verticalScrollbar : null;
            if (src != null)
            {
                var bar = UnityEngine.Object.Instantiate(src.gameObject, pr, false).GetComponent<Scrollbar>();
                var bt = (RectTransform)bar.transform;
                bt.anchorMin = new Vector2(1, 0); bt.anchorMax = new Vector2(1, 1); bt.pivot = new Vector2(1, .5f);
                bt.offsetMin = new Vector2(-20, 6); bt.offsetMax = new Vector2(-4, -6);
                bar.onValueChanged.RemoveAllListeners();
                sr.verticalScrollbar = bar; sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            }
            return t;
        }

        // Tick the rows the text names exactly; shade the ones only a * pattern covers.
        private static void Mark(List<(UiRow row, string key)> checks, List<string> entries, TextAreaOptions opt)
        {
            var keys = new HashSet<string>(entries.Select(opt.Key));
            var covers = opt.Covers?.Invoke(entries);
            foreach (var (row, key) in checks)
            {
                bool on = keys.Contains(key);
                UiTable.SetChecked(row, on);
                UiTable.SetCovered(row, on || covers == null ? null : covers(row.Label ?? ""));
            }
        }

        internal static List<string> Entries(string text) =>
            (text ?? "").Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();

        // Checklist rows: every choice as a checkbox; ticking adds the name to the text, unticking removes it.
        private static List<UiRow> ChecklistRows(Func<InputField> field, TextAreaOptions opt, Action<List<(UiRow, string)>> bind)
        {
            var checks = new List<(UiRow, string)>();
            var seen = new HashSet<string>();
            var rows = new List<UiRow>();
            foreach (var (section, names) in opt.Choices())
            {
                var fresh = names.Where(n => !string.IsNullOrWhiteSpace(n) && seen.Add(opt.Key(n))).OrderBy(n => n).ToList();
                if (fresh.Count == 0) continue;
                rows.Add(new UiRow { Label = section, Heading = true, Section = true });
                foreach (var name in fresh)
                {
                    var key = opt.Key(name);
                    var row = new UiRow { Label = name, Checked = false };
                    row.Click = r =>
                    {
                        var entries = Entries(field().text);
                        if (entries.Any(e => opt.Key(e) == key)) entries.RemoveAll(e => opt.Key(e) == key);
                        else entries.Add(name);
                        field().text = string.Join(",", entries); // onValueChanged re-ticks every row
                    };
                    rows.Add(row); checks.Add((row, key));
                }
            }
            bind(checks);
            return rows;
        }
    }
}
