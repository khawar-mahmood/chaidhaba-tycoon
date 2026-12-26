using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ChaiTycoon
{
    /// <summary>
    /// Top-left HUD card: the current level, its progress, and its tasks. Tasks tick off with a check;
    /// tapping a task points the guide arrow at it. Finishing a level plays a "Level Up!" banner.
    /// </summary>
    public class LevelCard : MonoBehaviour
    {
        RectTransform card, rowsRoot, banner;
        Text levelNum, titleText, levelLabel, bannerTitle, bannerSub;
        Image bar, badge, bannerBg, head;
        float bannerT = -1;
        // a task waiting on cash shows the player's cash against the price; while a buy task is on the card the
        // card refreshes as the cash changes
        bool cashRows;
        double lastCash = -1;
        float cashRefresh;
        // the active task's icon pulses for a few seconds when it appears and while the player stands idle,
        // so the row reads as tappable
        int pulseIndex = -1;
        float pulseAge;
        public bool BannerShowing => bannerT >= 0;

        class Row
        {
            public RectTransform rt;
            public Image bg, icon, check, barBg, bar, pill;
            public Text text, prog;
            public int index = -1;
        }
        readonly List<Row> rows = new List<Row>();
        // the mockup's level card and task rows (1920 px / 1.5)
        const float W = 311, HeadH = 83, RowTop = 93, RowH = 80, RowStep = 88;
        // the painted task bar's orange tile spans x 27-139 px of 979 (border shown at 1.2x density): its centre is 46
        // canvas units in and it ends at 78, so the text starts clear of it
        const float TileX = 46, TextX = 88;

        /// <summary>The card in <paramref name="parent"/>; the level-up banner goes on <paramref name="bannerParent"/>.</summary>
        public static LevelCard Create(RectTransform parent, RectTransform bannerParent = null)
        {
            var rt = UIKit.Rect(parent, "levelCard");
            UIKit.TopLeft(rt, 27, 105, W, 450);
            var lc = rt.gameObject.AddComponent<LevelCard>();
            lc.card = rt;
            lc.Build(bannerParent ? bannerParent : parent);
            return lc;
        }

        void Build(RectTransform parent)
        {
            // header: the painted level bar (number in the yellow circle, or the cup tile on level 1), level and title
            head = Skin.Img(card, "level_bar", SpriteGen.Panel(18, 3), Pal.Hex("#FFF0C8"));
            UIKit.TopLeft(head.rectTransform, 0, 0, W, HeadH);
            head.raycastTarget = true;
            // tapping the header points the guide at the current task (it used to fold the card away, which hid the
            // tasks from players who tapped it by accident)
            var hb = head.gameObject.AddComponent<Button>();
            hb.transition = Selectable.Transition.None;
            hb.onClick.AddListener(() =>
            {
                var p = Game.I?.Progression;
                int gi = p != null ? p.GuideIndex() : -1;
                Synth.Play("click");
                Tw.Punch(head.rectTransform, 0.06f, 0.2f, true);
                if (gi < 0) return;
                Game.I.Guide?.Focus(gi);
                var row = RowRect(gi);
                if (row) Tw.Punch(row, 0.08f, 0.2f, true);
            });

            badge = UIKit.Image(head.transform, Skin.On ? null : SpriteGen.Circle(64, 4), Skin.On ? Color.clear : Pal.Marigold, "badge");
            UIKit.Place(badge.rectTransform, new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(40, 0), new Vector2(60, 60));
            levelNum = UIKit.Text(badge.transform, "1", 40, Skin.Ink);    // dark on the yellow circle, no outline (as in the mockup)
            UIKit.Stretch(levelNum.rectTransform, 0);
            levelNum.rectTransform.offsetMin = new Vector2(0, 2);

            levelLabel = UIKit.Text(head.transform, "Level 1", 30, Skin.Ink, TextAnchor.MiddleLeft);
            UIKit.TopLeft(levelLabel.rectTransform, 100, 9, 200, 36);
            titleText = UIKit.Text(head.transform, "", 21, Skin.Orange, TextAnchor.MiddleLeft);
            UIKit.TopLeft(titleText.rectTransform, 100, 41, 200, 28);
            titleText.horizontalOverflow = HorizontalWrapMode.Wrap;
            titleText.verticalOverflow = VerticalWrapMode.Truncate;
            titleText.resizeTextForBestFit = true;
            titleText.resizeTextMinSize = 13;
            titleText.resizeTextMaxSize = 21;

            // level progress: a thin bar along the header's foot (the tasks show the detail)
            var barBg = UIKit.Image(head.transform, SpriteGen.Rounded(4), new Color(0.23f, 0.11f, 0.07f, 0.12f));
            UIKit.TopLeft(barBg.rectTransform, 100, 70, 190, 6);
            barBg.gameObject.SetActive(!Skin.On);   // the mockup card has no bar: the task rows show the progress
            bar = UIKit.Image(barBg.transform, SpriteGen.Rounded(4), Pal.Parrot);
            bar.type = Image.Type.Filled;
            bar.fillMethod = Image.FillMethod.Horizontal;
            UIKit.Stretch(bar.rectTransform, 0);

            rowsRoot = UIKit.Rect(card, "rows");
            UIKit.TopLeft(rowsRoot, 0, RowTop, W, 360);
            for (int i = 0; i < 4; i++) rows.Add(MakeRow(i));

            // level-up banner (top centre, non-blocking): the pink ribbon with its stars
            banner = UIKit.Rect(parent, "levelUp");
            UIKit.Place(banner, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -175), Skin.On ? new Vector2(368, 95) : new Vector2(560, 130));
            if (Skin.On)
            {
                bannerBg = Skin.Img(banner, "level_banner");
                UIKit.Stretch(bannerBg.rectTransform, 0);
                bannerTitle = Skin.ButtonLabel(banner, "LEVEL UP!", 32, 2.4f);
                UIKit.Place(bannerTitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 18), new Vector2(220, 42));
                bannerSub = UIKit.Text(banner, "", 17, Skin.Ink, TextAnchor.MiddleCenter);
                UIKit.Place(bannerSub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(2, -24), new Vector2(170, 24));
                bannerSub.resizeTextForBestFit = true; bannerSub.resizeTextMinSize = 11; bannerSub.resizeTextMaxSize = 17;
                bannerSub.horizontalOverflow = HorizontalWrapMode.Wrap;
            }
            else
            {
                bannerBg = UIKit.Image(banner, SpriteGen.Panel(24, 4), Pal.TruckPink);
                UIKit.Stretch(bannerBg.rectTransform, 0);
                var inner = UIKit.Image(banner, SpriteGen.Panel(18, 3), Pal.Marigold);
                UIKit.Stretch(inner.rectTransform, 10);
                for (int i = 0; i < 2; i++)
                {
                    var st = UIKit.Image(banner, SpriteGen.Icon("star"), Color.white);
                    UIKit.Place(st.rectTransform, new Vector2(i, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(i == 0 ? 52 : -52, 6), new Vector2(64, 64));
                }
                bannerTitle = UIKit.OutlinedText(banner, "LEVEL UP!", 46, Color.white, TextAnchor.MiddleCenter, 2.6f);
                UIKit.Place(bannerTitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 16), new Vector2(420, 60));
                bannerSub = UIKit.Text(banner, "", 22, Pal.Ink, TextAnchor.MiddleCenter);
                UIKit.Place(bannerSub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -30), new Vector2(420, 30));
            }
            banner.gameObject.SetActive(false);
        }

        Row MakeRow(int i)
        {
            // a task row: the painted task bar (icon in its orange tile), text, progress bar and a dark count pill
            var r = new Row();
            var bg = Skin.Img(rowsRoot, "hint_bar", SpriteGen.Panel(14, 3), Pal.Cream);
            bg.pixelsPerUnitMultiplier = 1.2f;
            r.bg = bg;
            r.rt = bg.rectTransform;
            UIKit.TopLeft(r.rt, 0, i * RowStep, W, RowH);
            bg.raycastTarget = true;
            var b = bg.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            var row = r;
            b.onClick.AddListener(() =>
            {
                if (row.index < 0) return;
                Synth.Play("click");
                Game.I.Guide?.Focus(row.index);
                Tw.Punch(row.rt, 0.08f, 0.2f, true);
            });
            r.icon = UIKit.Image(r.rt, SpriteGen.Icon("coin"), Color.white);
            UIKit.Place(r.icon.rectTransform, new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(Skin.On ? TileX : 38, Skin.On ? 2 : 0), new Vector2(46, 46));   // centred in the painted tile
            r.icon.preserveAspect = true;
            r.text = UIKit.Text(r.rt, "", 18, Skin.Ink, TextAnchor.MiddleLeft);
            UIKit.TopLeft(r.text.rectTransform, TextX, 9, W - TextX - 12, 26);
            r.text.horizontalOverflow = HorizontalWrapMode.Wrap;
            r.text.verticalOverflow = VerticalWrapMode.Truncate;
            // big enough to read on a phone: the whole top-left group is drawn at 66% (Hud.TopLeftScale), so 28 here is
            // ~18 px on a 720p screen. Task names are kept short (economy.json) so they fit at 18+
            r.text.resizeTextForBestFit = true;
            r.text.resizeTextMinSize = 18;
            r.text.resizeTextMaxSize = 28;
            r.text.lineSpacing = 0.85f;
            r.barBg = Skin.Img(r.rt, "bar_grey", SpriteGen.Rounded(5), new Color(0.17f, 0.12f, 0.18f, 0.16f));
            UIKit.TopLeft(r.barBg.rectTransform, TextX, 44, 222 - TextX, 19);
            r.bar = Skin.Img(r.barBg.transform, "bar_fill", SpriteGen.Rounded(5), Pal.Parrot);
            r.bar.rectTransform.anchorMin = Vector2.zero;
            r.bar.rectTransform.anchorMax = new Vector2(0, 1);
            r.bar.rectTransform.pivot = new Vector2(0, 0.5f);
            r.bar.rectTransform.offsetMin = Vector2.zero;
            r.bar.rectTransform.offsetMax = Vector2.zero;
            r.pill = UIKit.Image(r.rt, SpriteGen.Rounded(12), Skin.Ink, "pill");
            UIKit.TopLeft(r.pill.rectTransform, 228, 40, 70, 26);
            r.prog = UIKit.Text(r.pill.transform, "", 18, Color.white, TextAnchor.MiddleCenter);
            UIKit.Stretch(r.prog.rectTransform, 0);
            r.prog.rectTransform.offsetMin = new Vector2(0, 1);
            r.prog.resizeTextForBestFit = true; r.prog.resizeTextMinSize = 10; r.prog.resizeTextMaxSize = 18;
            r.prog.horizontalOverflow = HorizontalWrapMode.Wrap;
            r.check = UIKit.Image(r.rt, SpriteGen.Icon("check"), Color.white);
            UIKit.Place(r.check.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(40, 40));
            r.check.enabled = false;
            return r;
        }

        public static Sprite TaskIcon(TaskCfg t)
        {
            switch (t.type)
            {
                case "pick":
                case "serve":
                    if (!string.IsNullOrEmpty(t.target)) return IconBaker.Item(Items.Parse(t.target));
                    break;
                case "hire": return Game.I.Hud.StaffPortrait(t.target);
                case "build":
                {
                    var u = FindUnlock(t.target);
                    if (u != null && u.kind == "station") return IconBaker.Item(Items.Parse(u.arg));
                    if (u != null && u.kind == "staff") return Game.I.Hud.StaffPortrait(u.arg);
                    break;
                }
            }
            return Skin.Icon(string.IsNullOrEmpty(t.icon) ? "check" : t.icon);
        }

        /// <summary>
        /// A task whose next step is buying something the player can't afford yet (a tile to build or hire, a cook,
        /// an upgrade): what they have towards it (a tile counts what's already paid into it) and its price.
        /// </summary>
        static bool BuysSomething(TaskCfg t) =>
            t.type == "build" || t.type == "hire" || t.type == "expand" || (t.type == "upgrade" && t.count <= 1 && !string.IsNullOrEmpty(t.target));

        static bool CashGoal(TaskCfg t, out double have, out double need)
        {
            have = need = 0;
            var g = Game.I;
            var loc = g?.Loc;
            if (loc == null) return false;
            switch (t.type)
            {
                case "hire" when t.target == "cook":
                {
                    bool any = false;
                    foreach (var st in loc.Stations) if (loc.CanHireCook(st)) { any = true; break; }
                    if (!any) return false;
                    need = loc.CookCost;
                    have = g.S.cash;
                    break;
                }
                case "build":
                case "hire":
                case "expand":
                {
                    var id = t.type == "expand" ? "expand" : t.target;
                    if (!loc.Tiles.TryGetValue(id, out var tile) || !tile.Revealed || tile.Built) return false;
                    need = tile.Cfg.cost;
                    have = tile.Paid + g.S.cash;
                    break;
                }
                case "upgrade":
                {
                    var cfg = string.IsNullOrEmpty(t.target) ? null : g.Eco.Upgrade(t.target);
                    if (cfg == null || t.count > 1) return false;     // "buy N upgrades" keeps its N count
                    need = g.Up.NextCost(cfg);
                    have = g.S.cash;
                    break;
                }
                default: return false;
            }
            if (need <= 0 || have >= need) return false;
            have = System.Math.Max(0, have);
            return true;
        }

        public static UnlockCfg FindUnlock(string id)
        {
            foreach (var u in Game.I.LocCfg.unlocks) if (u.id == id) return u;
            return null;
        }

        public void Refresh()
        {
            var g = Game.I;
            var p = g?.Progression;
            if (p == null || !p.HasLevels || (g.Hud != null && g.Hud.Minimal)) { card.gameObject.SetActive(false); return; }
            if (!card.gameObject.activeSelf)
            {
                // first appearance after the first sale: the card springs in
                card.gameObject.SetActive(true);
                Tw.PopIn(card, 0.35f, true);
            }
            var cur = p.Current;
            levelNum.text = p.DisplayLevel.ToString();
            levelLabel.text = cur != null ? "Level " + p.DisplayLevel : "All done";
            // level 1 shows the painted cup tile instead of a number
            bool first = Skin.On && p.DisplayLevel <= 1;
            if (Skin.On) head.sprite = Skin.Get(first ? "level_bar_first" : "level_bar");
            levelNum.enabled = !first;
            titleText.text = cur != null ? cur.title : "Every task complete!";
            bar.fillAmount = cur != null && p.TaskCount > 0 ? (float)p.DoneCount / p.TaskCount : 1f;

            int shown = 0;
            cashRows = false;
            bool small = Screen.height < 380;
            if (cur != null && !small)
            {
                // more visible tasks than rows: drop the oldest finished ones so the active task stays on the card
                int skipDone = -rows.Count;
                for (int i = 0; i < p.TaskCount; i++) if (p.IsVisible(i)) skipDone++;
                for (int i = 0; i < p.TaskCount && shown < rows.Count; i++)
                {
                    if (!p.IsVisible(i)) continue;
                    if (skipDone > 0 && p.IsDone(i)) { skipDone--; continue; }
                    var r = rows[shown];
                    var t = cur.tasks[i];
                    bool done = p.IsDone(i);
                    r.index = i;
                    r.rt.gameObject.SetActive(true);
                    UIKit.TopLeft(r.rt, 0, shown * RowStep, W, RowH);
                    r.text.text = t.text;
                    r.icon.sprite = TaskIcon(t);
                    float prog = p.ProgressOf(i);
                    // a build / hire / upgrade the player can't afford yet: how close their cash is to the price
                    double have = 0, need = 1;
                    bool cashGoal = !done && p.IsActive(i) && CashGoal(t, out have, out need);
                    // watch the cash for any open buy task, not only one already short: cash dropping (spent on
                    // something else) can make it a cash goal too
                    if (!done && p.IsActive(i) && BuysSomething(t)) cashRows = true;
                    bool showBar = (t.count > 1 && !done) || cashGoal;
                    float frac = cashGoal ? (float)(have / need) : Mathf.Clamp01(prog / Mathf.Max(1, t.count));
                    r.barBg.gameObject.SetActive(showBar);
                    r.pill.gameObject.SetActive(showBar);
                    r.bar.enabled = frac > 0.01f;
                    r.bar.rectTransform.anchorMax = new Vector2(frac, 1);
                    r.prog.text = cashGoal ? $"{Fmt.Cash(System.Math.Floor(have))}/{Fmt.Cash(need)}"
                        : done || t.count <= 1 ? "" : t.type == "earn" ? $"{Fmt.Cash(prog)}/{Fmt.Cash(t.count)}" : $"{(int)prog}/{t.count}";
                    r.check.enabled = done;
                    var tint = done ? Pal.Hex("#E3FBD6") : p.GuideIndex() == i ? Pal.Hex("#FFF7E6") : Color.white;
                    r.bg.color = Skin.On ? tint : (tint == Color.white ? Pal.Cream : tint);
                    r.text.color = done ? Pal.Mul(Skin.Ink, 1.9f) : Skin.Ink;
                    // a counted task: one line over its progress bar; a single-step task has the whole row, up to two lines
                    float tw = W - TextX - (done ? 56 : 12);
                    if (showBar) UIKit.TopLeft(r.text.rectTransform, TextX, 3, tw, 42);   // a full line of 28 (Baloo's tall line height)
                    else UIKit.TopLeft(r.text.rectTransform, TextX, 8, tw, RowH - 16);
                    shown++;
                }
            }
            for (int i = shown; i < rows.Count; i++) { rows[i].rt.gameObject.SetActive(false); rows[i].index = -1; }
        }

        public void TaskCompleted(int i)
        {
            Refresh();
            foreach (var r in rows)
                if (r.index == i)
                {
                    Tw.PopIn(r.check.transform, 0.3f, true);
                    Tw.Punch(r.rt, 0.1f, 0.3f, true);
                }
            Game.I.Hud.Toast("Task complete!", "check");
        }

        public void LevelUp(int newLevel, LevelCfg finished, LevelCfg next)
        {
            Refresh();
            Tw.Punch(card, 0.12f, 0.35f, true);
            Tw.PopIn(badge.transform, 0.4f, true);
            bannerTitle.text = Skin.On ? "LEVEL " + newLevel : "LEVEL " + newLevel + "!";
            bannerSub.text = next != null ? next.title : "Stage complete!";
            banner.gameObject.SetActive(true);
            banner.SetAsLastSibling();
            banner.localScale = Vector3.zero;
            Tw.Run(0.4f, k => { if (banner) banner.localScale = Vector3.one * Tw.Pop(k); }, null, true);
            bannerT = 0;
            Synth.Play("tada");
            Synth.Play("cheer", 1.1f, 0.5f);
            var g = Game.I;
            g.Fx.Confetti(g.Player.transform.position + Vector3.up * 2.2f, 30);
        }

        void Update()
        {
            var g = Game.I;
            var p = g?.Progression;
            if (p != null && card.gameObject.activeSelf)
            {
                // cash-goal rows follow the cash (a few times a second, and only while one is on the card)
                cashRefresh -= Time.unscaledDeltaTime;
                if (cashRows && g.S.cash != lastCash && cashRefresh <= 0)
                {
                    lastCash = g.S.cash;
                    cashRefresh = 0.25f;
                    Refresh();
                }
                Pulse(p, g);
            }

            if (bannerT >= 0)
            {
                bannerT += Time.unscaledDeltaTime;
                banner.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(bannerT * 4f) * 2f);
                if (bannerT > 2.4f)
                {
                    bannerT = -1;
                    Tw.Run(0.2f, k => { if (banner) banner.localScale = Vector3.one * (1 - k); }, () => banner.gameObject.SetActive(false), true);
                }
            }
        }

        void Pulse(Progression p, Game g)
        {
            int gi = p.GuideIndex();
            if (gi != pulseIndex) { pulseIndex = gi; pulseAge = 0; }
            pulseAge += Time.unscaledDeltaTime;
            bool on = gi >= 0 && (pulseAge < 4f || (g.Player != null && g.Player.IdleTime > 6f));
            foreach (var r in rows)
            {
                bool me = on && r.index == gi && r.rt.gameObject.activeSelf;
                float s = me ? 1f + 0.14f * Mathf.Abs(Mathf.Sin(pulseAge * 5f)) : 1f;
                var tr = r.icon.rectTransform;
                if (Mathf.Abs(tr.localScale.x - s) > 0.001f) tr.localScale = new Vector3(s, s, 1);   // untouched rows don't dirty the canvas
            }
        }

        /// <summary>The on-screen rect of a task row, for the guide's pointing hand.</summary>
        public RectTransform RowRect(int taskIndex)
        {
            foreach (var r in rows) if (r.index == taskIndex && r.rt.gameObject.activeSelf) return r.rt;
            return null;
        }
    }
}
