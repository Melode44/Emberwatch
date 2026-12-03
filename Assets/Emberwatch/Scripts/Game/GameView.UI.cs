using System;
using System.Collections.Generic;
using Emberwatch.Sim;
using UnityEngine;
using static Emberwatch.Game.Ui;

namespace Emberwatch.Game
{
    /// <summary>
    /// Menü (Hub), Anzeige im Lauf, Pause und Ergebnis – Aufbau, Farben und Schriften 1:1 wie im Browser-Prototyp.
    /// Gezeichnet mit OnGUI und den Hilfen aus Ui. Alle Maße sind CSS-Pixel des Prototyps (S(px) rechnet sie um).
    /// </summary>
    public partial class GameView
    {
        enum Tab { None, Modes, Play, Hero, Inv, Mis, Pass, Shop }
        Tab tab = Tab.None;
        bool segUps, sndOpen, bundlePick, paused;
        string viewHero = "waechterin";
        float scrollY, contentH;
        readonly int[] huntSel = new int[11];
        readonly List<Rect> uiRects = new List<Rect>(); // Knöpfe im Lauf: dort startet kein Joystick

        static readonly Dictionary<Tab, string> TabTitles = new Dictionary<Tab, string>
        {
            [Tab.Modes] = "Modus wählen", [Tab.Play] = "Übersicht", [Tab.Hero] = "Held", [Tab.Inv] = "Inventar",
            [Tab.Mis] = "Missionen", [Tab.Pass] = "Saison-Pass", [Tab.Shop] = "Shop",
        };

        float W => UnityEngine.Screen.width;
        float H => UnityEngine.Screen.height;
        bool Wide => W / u >= 720;
        static Rect Off => new Rect(0, 0, 0, 0);
        static readonly Rect All = new Rect(-1e6f, -1e6f, 2e6f, 2e6f);

        bool PointerOnUi(Vector2 screenPos)
        {
            var p = new Vector2(screenPos.x, H - screenPos.y);
            foreach (var r in uiRects) if (r.Contains(p)) return true;
            return false;
        }

        void OnGUI()
        {
            if (profile == null) return;
            u = Mathf.Clamp(Mathf.Min(H / 860f, W / 400f), .7f, 3f);
            Init();
            BeginFrame();
            if (Event.current.type == EventType.Layout) uiRects.Clear();
            clip = All; viewH = 1e6f;
            switch (screen)
            {
                case Screen.Menu: MenuGui(); break;
                case Screen.Run: RunGui(); if (paused) PauseGui(); break;
                case Screen.RunEnd: RunGui(); EndGui(); break;
            }
            clip = All;
        }

        // ================= Bausteine =================
        void Shadow(Rect r, float radius, float alpha, float spread = 10, float dy = 4)
        {
            for (int i = 3; i >= 1; i--)
            {
                float g = S(spread) * i / 3f;
                Box(new Rect(r.x - g, r.y - g + S(dy), r.width + 2 * g, r.height + 2 * g), new Color(0, 0, 0, alpha / 3f), Clear, radius + spread * i / 3f, 0);
            }
        }

        /// <summary>.big aus dem Prototyp: Glut-Fläche oder (alt) nur Rand.</summary>
        bool BigBtn(Rect r, string text, bool alt = false, bool enabled = true, float size = 17)
        {
            var old = GUI.color; if (!enabled) GUI.color = A(old, old.a * .5f);
            bool hov = enabled && Hover(r);
            if (alt) Box(r, hov ? new Color(1, 1, 1, .04f) : Clear, Line, 12);
            else Box(r, hov ? Hex(0xff9a55) : EmberC, Clear, 12, 0);
            Text(r, text, Bold, size, alt ? Ink : Dark, TextAnchor.MiddleCenter);
            GUI.color = old;
            return Click(r, enabled);
        }

        /// <summary>.small aus dem Prototyp (Pause, 2x, Ton).</summary>
        bool SmallBtn(Rect r, string text, bool pressed = false, bool enabled = true)
        {
            var old = GUI.color; if (!enabled) GUI.color = A(old, old.a * .5f);
            Box(r, new Color(18 / 255f, 22 / 255f, 26 / 255f, .85f), pressed ? EmberC : Line, 10);
            Text(r, text, Semi, 13, pressed ? EmberC : Ink, TextAnchor.MiddleCenter);
            GUI.color = old;
            return Click(r, enabled);
        }

        float SmallW(string t) => TextW(t, Semi, 13) + S(20) + S(2);

        /// <summary>Knopf in Listen (.up button, .row button, .item button): Glut oder grau, wenn gesperrt.</summary>
        bool ListBtn(Rect r, string text, bool enabled, float size = 13, float radius = 9)
        {
            Box(r, enabled ? (Hover(r) ? Hex(0xff9a55) : EmberC) : Line, Clear, radius, 0);
            Text(r, text, Bold, size, enabled ? Dark : Muted, TextAnchor.MiddleCenter);
            return Click(r, enabled);
        }

        bool AltBtn(Rect r, string text, float size = 12, float radius = 8)
        {
            Box(r, Hover(r) ? new Color(1, 1, 1, .04f) : Clear, Line, radius);
            Text(r, text, Bold, size, Muted, TextAnchor.MiddleCenter);
            return Click(r);
        }

        void RedDot(Vector2 c)
        {
            if (Event.current.type != EventType.Repaint) return;
            float d = S(11);
            GUI.DrawTexture(new Rect(c.x - d / 2, c.y - d / 2, d, d), Disc(Night));
            float d2 = S(7);
            GUI.DrawTexture(new Rect(c.x - d2 / 2, c.y - d2 / 2, d2, d2), Disc(Danger));
        }

        static Color Gray(Color c, float k = .6f) { float l = (c.r * .3f + c.g * .59f + c.b * .11f) * k; return new Color(l, l, l, c.a); }

        // Text mit gemessener Höhe, Cursor wandert weiter
        float Para(float x, ref float y, float w, string s, Font f, float size, Color c, TextAnchor a = TextAnchor.UpperCenter, float gapAfter = 0)
        {
            float h = TextH(s, f, size, w);
            Text(new Rect(x, y, w, h), s, f, size, c, a, true);
            y += h + S(gapAfter);
            return h;
        }

        void Note(float x, ref float y, float w, string s, TextAnchor a = TextAnchor.UpperCenter) => Para(x, ref y, w, s, Semi, 13, Muted, a, 14);

        void Sec(float x, ref float y, float w, string s, string extra = "")
        {
            y += S(6);
            Text(new Rect(x, y, w, S(16)), s.ToUpperInvariant() + (extra.Length > 0 ? "  <color=#9aa3ad>" + extra + "</color>" : ""), Bold, 12, Muted);
            y += S(16) + S(14);
        }

        // ================= Menü =================
        void MenuGui()
        {
            if (Event.current.type == EventType.Repaint) GUI.DrawTexture(new Rect(0, 0, W, H), Vignette());
            clip = tab != Tab.None ? Off : All; // offenes Blatt verdeckt das Menü
            Plate();
            Wallet();
            HelpAndSound();
            Arrows();
            Nameplate();
            BottomBar();
            clip = All;
            if (tab != Tab.None) Sheet();
            if (bannerT > 0 && !string.IsNullOrEmpty(banner) && tab == Tab.None) BannerGui();
        }

        void Plate()
        {
            string t = "Emberwatch";
            float tw = TextW(t, Display, 26);
            var r = new Rect(S(14), S(12), tw + S(44), S(10 + 28 + 2 + 12 + 10));
            Shadow(r, 6, .35f, 12, 4);
            BoxGrad(r, Hex(0x3a2a1e), new Color(34 / 255f, 24 / 255f, 18 / 255f, .25f), Hex(0x6b4a2e), 6);
            Diamond(new Vector2(r.x - S(1), r.center.y), S(10), Hex(0x6b4a2e));
            Diamond(new Vector2(r.xMax + S(1), r.center.y), S(10), Hex(0x6b4a2e));
            var tr = new Rect(r.x + S(22), r.y + S(9), tw + S(4), S(30));
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI / 2;
                Text(new Rect(tr.x + Mathf.Cos(a) * S(2), tr.y + Mathf.Sin(a) * S(2), tr.width, tr.height), t, Display, 26, A(EmberC, .18f));
            }
            Text(tr, t, Display, 26, EmberC);
            Text(new Rect(r.x + S(22), r.y + S(41), r.width, S(12)), "P R O T O T Y P", Semi, 9, Muted);
        }

        void Wallet()
        {
            float right = W - S(14), y = S(12);
            var rows = new (string label, int val, Color a, Color b, Color c, bool plus)[]
            {
                ("Embers", profile.embers, Hex(0xffd08a), Hex(0xff8a3d), Hex(0xa8401a), false),
                ("Skillpunkte", profile.sp, Hex(0xc8fff6), Hex(0x6fe0d0), Hex(0x2a8a7e), false),
                ("Glimmer", profile.glimmer, Hex(0xf1e6ff), Hex(0xc9a7ff), Hex(0x6b4aa8), true),
            };
            float lw = 0, vw = 0;
            foreach (var rw in rows) { lw = Mathf.Max(lw, TextW(rw.label, Bold, 14)); vw = Mathf.Max(vw, TextW(rw.val.ToString(), Bold, 14)); }
            foreach (var rw in rows)
            {
                float h = rw.plus ? S(32) : S(25);
                float w = Mathf.Max(S(118), S(12 + 16 + 8 + 2) + TextW(rw.label, Bold, 14) + S(8) + TextW(rw.val.ToString(), Bold, 14) + (rw.plus ? S(8 + 24) : 0) + S(6));
                var r = new Rect(right - w, y, w, h);
                Box(r, new Color(14 / 255f, 17 / 255f, 21 / 255f, .82f), Line, 999);
                var orb = new Rect(r.x + S(12), r.center.y - S(8), S(16), S(16));
                Orb(orb, new[] { (0f, rw.a), (.6f, rw.b), (1f, rw.c) }, Clear, 0, .35f, .35f);
                Text(new Rect(orb.xMax + S(10), r.y, w, h), rw.label, Bold, 14, Ink);
                float vr = r.xMax - S(6) - (rw.plus ? S(24 + 8) : 0);
                Text(new Rect(vr - S(80), r.y, S(80), h), rw.val.ToString(), Bold, 14, Ink, TextAnchor.MiddleRight);
                if (rw.plus)
                {
                    var pb = new Rect(r.xMax - S(6 + 24), r.center.y - S(12), S(24), S(24));
                    if (Event.current.type == EventType.Repaint) GUI.DrawTexture(pb, Disc(Violet));
                    Text(pb, "+", Bold, 16, Hex(0x1a1225), TextAnchor.MiddleCenter);
                    if (Click(pb)) OpenTab(Tab.Shop);
                }
                y += h + S(6);
            }
        }

        void RoundIcon(Rect r, string glyph, Font f, float size)
        {
            Box(r, new Color(14 / 255f, 17 / 255f, 21 / 255f, .8f), Line, 999);
            Text(r, glyph, f, size, Ink, TextAnchor.MiddleCenter);
        }

        void HelpAndSound()
        {
            var help = new Rect(S(14), S(74), S(34), S(34));
            RoundIcon(help, "?", Bold, 16);
            if (Click(help)) OpenTab(Tab.Play);
            var snd = new Rect(S(14), S(116), S(34), S(34));
            RoundIcon(snd, "♪", Sym, 16);
            if (Click(snd)) sndOpen = !sndOpen;
            if (sndOpen && Synth.I != null)
            {
                string m = "Musik: " + (Synth.I.musicOn ? "an" : "aus"), e = "Effekte: " + (Synth.I.sfxOn ? "an" : "aus");
                float bw = Mathf.Max(SmallW("Effekte: aus"), SmallW("Musik: aus"));
                var pr = new Rect(S(14 + 44), S(112), bw + S(16), S(8 + 30 + 6 + 30 + 8));
                Box(pr, new Color(14 / 255f, 17 / 255f, 21 / 255f, .92f), Line, 12);
                if (SmallBtn(new Rect(pr.x + S(8), pr.y + S(8), bw, S(30)), m, Synth.I.musicOn)) Synth.I.SetMusic(!Synth.I.musicOn);
                if (SmallBtn(new Rect(pr.x + S(8), pr.y + S(44), bw, S(30)), e, Synth.I.sfxOn)) Synth.I.SetSfx(!Synth.I.sfxOn);
            }
        }

        void Arrows()
        {
            float y = H * .4f, d = S(46);
            var l = new Rect(S(12), y, d, d); var r = new Rect(W - S(12) - d, y, d, d);
            foreach (var (rr, g, dir) in new[] { (l, "‹", -1), (r, "›", 1) })
            {
                Box(rr, new Color(20 / 255f, 16 / 255f, 12 / 255f, .75f), Hex(0x6b4a2e), 999);
                Text(new Rect(rr.x, rr.y - S(2), rr.width, rr.height), g, Sym, 26, Gold, TextAnchor.MiddleCenter);
                if (Click(rr)) StepHero(dir);
            }
        }

        void StepHero(int d)
        {
            var hs = Content.Heroes;
            int i = Array.FindIndex(hs, h => h.id == viewHero);
            viewHero = hs[(i + d + hs.Length) % hs.Length].id;
            if (profile.HeroUnlocked(viewHero)) { profile.hero = viewHero; SaveSystem.Save(profile); }
            ShowStageHero(viewHero);
        }

        void Nameplate()
        {
            var hd = Content.Hero(viewHero);
            bool locked = !profile.HeroUnlocked(viewHero);
            float w = Mathf.Min(W * .86f, S(420)), x = (W - w) / 2;
            float total = S(34 + 4 + 17) + (locked ? S(6 + 24) : 0) + S(8 + 7);
            float y = H - S(Wide ? 150 : 196) - total;
            Text(new Rect(x, y, w, S(34)), hd.name, Display, 32, Ink, TextAnchor.MiddleCenter, false, .85f);
            y += S(38);
            Text(new Rect(x, y, w, S(17)), hd.role, Semi, 13, Gold, TextAnchor.MiddleCenter, false, .8f);
            y += S(17);
            if (locked)
            {
                y += S(6);
                string lt = profile.embers >= hd.price ? $"Für {hd.price} Embers kaufen" : $"Gesperrt · {hd.price} Embers (dir fehlen {hd.price - profile.embers})";
                float lw = TextW(lt, Bold, 12) + S(22);
                var lr = new Rect((W - lw) / 2, y, lw, S(24));
                Box(lr, new Color(60 / 255f, 14 / 255f, 20 / 255f, .8f), Hex(0x7a2a34), 999);
                Text(lr, lt, Bold, 12, Hex(0xffd2d2), TextAnchor.MiddleCenter);
                y += S(24);
            }
            y += S(8);
            var hs = Content.Heroes;
            float dw = S(7), gap = S(6), dx = W / 2 - (hs.Length * dw + (hs.Length - 1) * gap) / 2;
            if (Event.current.type == EventType.Repaint)
                for (int i = 0; i < hs.Length; i++)
                    GUI.DrawTexture(new Rect(dx + i * (dw + gap), y, dw, dw), Disc(hs[i].id == viewHero ? EmberC : new Color(236 / 255f, 230 / 255f, 220 / 255f, .3f)));
        }

        void BottomBar()
        {
            float pad = S(12), bottom = H - S(14);
            // Missionen (Kugel links)
            var mo = new Rect(pad, bottom - S(96), S(96), S(96));
            Orb(mo, new[] { (0f, Hex(0x6b5338)), (.55f, Hex(0x3a2a1c)), (1f, Hex(0x1c140e)) }, Hex(0x8a6238), 3, .35f, .3f, new Color(0, 0, 0, .45f), 12, .25f);
            Text(mo, "Missionen", Display, 17, Ink, TextAnchor.MiddleCenter);
            if (profile.AnyMissionReady()) RedDot(new Vector2(mo.xMax - S(6 + 5.5f), mo.y + S(6 + 5.5f)));
            if (Click(mo)) OpenTab(Tab.Mis);

            // Spielen (große Kugel rechts)
            var po = new Rect(W - pad - S(112), bottom - S(112), S(112), S(112));
            var hd = Content.Hero(viewHero);
            bool owned = profile.HeroUnlocked(viewHero), can = owned || profile.CanBuyHero(viewHero);
            var stops = new[] { (0f, Hex(0xffb36b)), (.35f, Hex(0xff8a3d)), (.8f, Hex(0xa8401a)), (1f, Hex(0x5a1f0c)) };
            if (!can) for (int i = 0; i < stops.Length; i++) stops[i].Item2 = Gray(stops[i].Item2);
            Orb(po, stops, can ? EmberDeep : Gray(EmberDeep), 3, .35f, .3f, can ? A(EmberC, .45f) : new Color(0, 0, 0, .4f), 20);
            string main = owned ? "Spielen" : "Kaufen", sub = owned ? "" : hd.price + " Embers";
            var col = can ? Dark : Hex(0x2a2a2a);
            Text(new Rect(po.x, po.y + (sub.Length > 0 ? -S(7) : 0), po.width, po.height), main, Display, 22, col, TextAnchor.MiddleCenter);
            if (sub.Length > 0) Text(new Rect(po.x, po.y + S(16), po.width, po.height), sub, Semi, 10, col, TextAnchor.MiddleCenter);
            if (Click(po))
            {
                if (owned) { profile.hero = viewHero; OpenTab(Tab.Modes); }
                else if (profile.BuyHero(viewHero)) { profile.hero = viewHero; SaveSystem.Save(profile); Sfx.Win(); Banner(hd.name + " gehört jetzt dir"); }
            }

            // Reiter Held, Inventar, Pass, Shop
            float x0 = mo.xMax + S(10), x1 = po.x - S(10);
            int cols = Wide ? 4 : 2; float gap = S(6), bh = S(37);
            float bw = (x1 - x0 - gap * (cols - 1)) / cols;
            var tabs = new[] { (Tab.Hero, "Held", profile.SpFree > 0), (Tab.Inv, "Inventar", false), (Tab.Pass, "Pass", profile.CanClaimAnyPass()), (Tab.Shop, "Shop", false) };
            int rowsN = 4 / cols;
            float ty = bottom - S(6) - rowsN * bh - (rowsN - 1) * gap;
            for (int i = 0; i < 4; i++)
            {
                var r = new Rect(x0 + (i % cols) * (bw + gap), ty + (i / cols) * (bh + gap), bw, bh);
                bool sel = tab == tabs[i].Item1;
                BoxGrad(r, new Color(40 / 255f, 52 / 255f, 60 / 255f, .92f), new Color(22 / 255f, 28 / 255f, 34 / 255f, .92f), sel ? EmberC : Hex(0x4a5a66), 8);
                Text(r, tabs[i].Item2, Display, 15, sel ? EmberC : Ink, TextAnchor.MiddleCenter);
                if (tabs[i].Item3) RedDot(new Vector2(r.xMax + S(4) - S(5.5f), r.y - S(4) + S(5.5f)));
                if (Click(r)) OpenTab(tabs[i].Item1);
            }
        }

        void OpenTab(Tab t, bool ups = false)
        {
            tab = t; scrollY = 0; contentH = 0;
            if (t == Tab.Hero) segUps = ups;
            if (t != Tab.Shop) bundlePick = false;
            viewHero = profile.hero;
            ShowStageHero(viewHero);
        }

        // ================= Blatt (Sheet) =================
        void Sheet()
        {
            var e = Event.current;
            Fill(new Rect(0, 0, W, H), new Color(8 / 255f, 10 / 255f, 12 / 255f, .72f));
            float sw = Mathf.Min(W, S(600)), sh = H - S(56);
            var sr = new Rect((W - sw) / 2, H - sh, sw, sh);
            if (e.type == EventType.MouseUp && !Dragging && !sr.Contains(e.mousePosition)) { tab = Tab.None; e.Use(); return; }
            Shadow(sr, 18, .5f, 20, -6);
            Box(new Rect(sr.x, sr.y, sr.width, sr.height + S(30)), Hex(0x13171c), Line, 18);
            Text(new Rect(sr.x + S(18), sr.y + S(12), sw - S(80), S(38)), TabTitles[tab], Display, 26, EmberC);
            var cb = new Rect(sr.xMax - S(14 + 38), sr.y + S(12), S(38), S(38));
            Box(cb, Hover(cb) ? new Color(1, 1, 1, .05f) : Clear, Line, 999);
            Text(cb, "✕", Sym, 18, Ink, TextAnchor.MiddleCenter);
            if (Click(cb)) { tab = Tab.None; return; }
            Fill(new Rect(sr.x, sr.y + S(60), sw, Mathf.Max(1, S(1))), Line);

            var view = new Rect(sr.x, sr.y + S(61), sw, sh - S(61));
            if (view.Contains(e.mousePosition))
            {
                if (e.type == EventType.ScrollWheel) { scrollY += e.delta.y * S(18); e.Use(); }
                if (e.type == EventType.MouseDrag && Dragging) { scrollY -= e.delta.y; e.Use(); }
            }
            scrollY = Mathf.Clamp(scrollY, 0, Mathf.Max(0, contentH - view.height));

            GUI.BeginClip(view);
            clip = view;
            float cw = Mathf.Min(S(520), sw - S(32)), x = (sw - cw) / 2, y = S(16) - scrollY;
            viewH = view.height;
            switch (tab)
            {
                case Tab.Play: TabPlay(x, ref y, cw); break;
                case Tab.Modes: TabModes(x, ref y, cw); break;
                case Tab.Hero: TabHero(x, ref y, cw); break;
                case Tab.Inv: TabInv(x, ref y, cw); break;
                case Tab.Mis: TabMis(x, ref y, cw); break;
                case Tab.Pass: TabPass(x, ref y, cw); break;
                case Tab.Shop: TabShop(x, ref y, cw); break;
            }
            contentH = y + scrollY + S(24);
            clip = All; viewH = 1e6f;
            GUI.EndClip();
            // Bildlaufleiste
            if (contentH > view.height + 1)
            {
                float k = view.height / contentH, bh = Mathf.Max(S(30), view.height * k), by = view.y + (view.height - bh) * (scrollY / (contentH - view.height));
                Box(new Rect(view.xMax - S(6), by, S(3), bh), new Color(1, 1, 1, .15f), Clear, 2, 0);
            }
        }

        float viewH;
        bool Visible(float y, float h) => y + h >= 0 && y <= viewH;

        void Card(Rect r, float radius = 12, Color? border = null, Color? fill = null)
        {
            if (!Visible(r.y, r.height)) return;
            Box(r, fill ?? Panel, border ?? Line, radius);
        }

        // ---------- Übersicht ----------
        void TabPlay(float x, ref float y, float w)
        {
            Note(x, ref y, w, "Der Nebel kommt. Halte die Bastion, sammle Münzen und baue Türme.");
            Facts(x, ref y, w, (profile.best.ToString(), "Beste Welle", Gold), (profile.levels.Total.ToString(), "Machtstufe", EmberC), (Mathf.Min(profile.bossesBeaten, 10) + "/10", "Fürsten", Mint));
            int n = profile.bossesBeaten;
            string bl = n > 0 ? "Besiegte Nebelfürsten: " + string.Join(", ", Content.Bosses, 0, Mathf.Min(n, 10)) : "Erster Nebelfürst: " + Content.Bosses[0] + " bei Welle 10.";
            Para(x, ref y, w, bl, Semi, 12.5f, Muted, TextAnchor.UpperCenter, 14);
            string help = "<color=#ece6dc>Bewegen:</color> WASD oder Pfeiltasten, am Handy mit dem Finger ziehen.\n" +
                          "<color=#ece6dc>Angreifen:</color> automatisch. <color=#ece6dc>Skills:</color> Leertaste und E, oder die Knöpfe unten rechts.\n" +
                          "<color=#ece6dc>Bauen:</color> 1 Sekunde auf einem Bauplatz stehen. Auf einem Turm stehen verbessert ihn.\n" +
                          "Neue Turmarten nach Boss 1 bis 3: auf einem leeren Bauplatz wählst du dann die Art (Tasten 1 bis 4).\n" +
                          "Alle 10 Wellen kommt ein Nebelfürst. Embers bleiben nach jedem Lauf.";
            float hh = TextH(help, Semi, 12.5f, w - S(24)) + S(20);
            Card(new Rect(x, y, w, hh), 10);
            Text(new Rect(x + S(12), y + S(10), w - S(24), hh - S(20)), help, Semi, 12.5f, Muted, TextAnchor.UpperLeft, true);
            y += hh + S(14);
        }

        void Facts(float x, ref float y, float w, params (string v, string l, Color c)[] f)
        {
            float g = S(8), fw = (w - g * 2) / 3, h = S(60);
            for (int i = 0; i < 3; i++)
            {
                var r = new Rect(x + i * (fw + g), y, fw, h);
                Card(r, 10);
                Text(new Rect(r.x, r.y + S(9), fw, S(24)), f[i].v, Bold, 20, f[i].c, TextAnchor.MiddleCenter);
                Text(new Rect(r.x, r.y + S(35), fw, S(16)), f[i].l.ToUpperInvariant(), Semi, 11, Muted, TextAnchor.MiddleCenter);
            }
            y += h + S(14);
        }

        // ---------- Modus wählen ----------
        void TabModes(float x, ref float y, float w)
        {
            bool open = profile.EgOpen;
            // Normaler Lauf
            ModeCard(x, ref y, w, "Normaler Lauf", "Endlose Wellen. Embers, Skillpunkte und alle 10 Wellen ein Nebelfürst.", EmberC, true, () => StartRun(RunMode.Normal), 0, null);
            // Ember-Sturm
            var S0 = profile.StormNow();
            ModeCard(x, ref y, w, "Ember-Sturm", "10 Minuten auf Zeit. Wellen kommen sofort nacheinander, so viele wie möglich. Kein Schnellvorlauf.", Hex(0xff6a8a), open,
                () => StartRun(RunMode.Storm), S(8 + 44), (yy, ww, xx) =>
                {
                    float g = S(6), cw2 = (ww - g) / 2;
                    var recs = new[] { ("Diese Woche", S0.wBest + " Wellen · " + S0.wB + " Bosse"), ("Bestwert", S0.best + " Wellen · " + S0.bestB + " Bosse") };
                    for (int i = 0; i < 2; i++)
                    {
                        var r = new Rect(xx + i * (cw2 + g), yy + S(8), cw2, S(44));
                        Box(r, Inset, Clear, 8, 0);
                        Text(new Rect(r.x + S(8), r.y + S(5), r.width, S(14)), recs[i].Item1, Semi, 11, Muted);
                        Text(new Rect(r.x + S(8), r.y + S(19), r.width - S(10), S(20)), recs[i].Item2, Bold, 15, Ink);
                    }
                });
            // Boss-Jagd
            HuntCard(x, ref y, w, open);
            if (!open)
            {
                Note(x, ref y, w, "Ember-Sturm und Boss-Jagd öffnen sich, wenn du Nebelfürst 5 besiegt hast.");
                if (BigBtn(new Rect(x, y, w, S(48)), "Prototyp: Endgame zum Testen freischalten", true, true, 15)) { profile.egTest = true; SaveSystem.Save(profile); }
                y += S(48) + S(14);
            }
        }

        void ModeCard(float x, ref float y, float w, string title, string info, Color tc, bool enabled, Action start, float extraH, Action<float, float, float> extra)
        {
            float iw = w - S(28);
            float ih = TextH(info, Semi, 13, iw);
            float h = S(14) + S(27 + 4) + ih + extraH + S(10) + S(48) + S(14);
            var r = new Rect(x, y, w, h);
            var old = GUI.color; if (!enabled) GUI.color = A(old, .5f);
            Card(r, 14);
            float yy = y + S(14);
            Text(new Rect(x + S(14), yy, iw, S(27)), title, Display, 22, tc);
            yy += S(31);
            Text(new Rect(x + S(14), yy, iw, ih), info, Semi, 13, Muted, TextAnchor.UpperLeft, true);
            yy += ih;
            extra?.Invoke(yy, iw, x + S(14));
            yy += extraH + S(10);
            if (BigBtn(new Rect(x + S(14), yy, iw, S(48)), "Starten", false, enabled)) start();
            GUI.color = old;
            y += h + S(14);
        }

        void HuntCard(float x, ref float y, float w, bool open)
        {
            string info = "Ein besiegter Nebelfürst, 60 s Bauphase, dann der Kampf. Höhere Stufe: mehr Leben, bessere Beute. Drops ohne Fangnetz.";
            float iw = w - S(28), ih = TextH(info, Semi, 13, iw);
            int mx = profile.HuntMax;
            float rowH = S(44), rowsH = mx == 0 ? S(18) : mx * rowH + (mx - 1) * S(6);
            int topSel = 1;
            for (int k = 1; k <= mx; k++) { int top = Mathf.Min(10, profile.hunt[k] + 1); if (huntSel[k] <= 0 || huntSel[k] > top) huntSel[k] = top; topSel = Mathf.Max(topSel, huntSel[k]); }
            var dt = Gear.DropTable(topSel);
            var labels = new List<(string, Color)> { ("Drop-Chance (höchste gewählte Stufe):", Muted) };
            for (int i = 0; i < dt.Length; i++)
                labels.Add(((i == 0 ? "Kein Drop" : Gear.Rar[i - 1].name) + " " + (Mathf.Round(dt[i] * 10) / 10f).ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("de-DE")) + " %", i == 0 ? Muted : Hex(Gear.Rar[i - 1].color)));
            // Drop-Zeilen umbrechen
            float lineH = S(16), dropH = lineH, lx = 0;
            var pos = new List<Vector2>();
            for (int i = 0; i < labels.Count; i++)
            {
                float lw2 = TextW(labels[i].Item1, Semi, 11.5f);
                if (i == 0) { pos.Add(Vector2.zero); dropH = lineH; lx = iw; continue; }
                if (lx + lw2 > iw) { lx = 0; dropH += lineH + S(4); }
                pos.Add(new Vector2(lx, dropH - lineH)); lx += lw2 + S(10);
            }
            float h = S(14) + S(31) + ih + S(10) + rowsH + S(10) + dropH + S(14);
            var r = new Rect(x, y, w, h);
            var old = GUI.color; if (!open) GUI.color = A(old, .5f);
            Card(r, 14);
            float yy = y + S(14), xx = x + S(14);
            Text(new Rect(xx, yy, iw, S(27)), "Boss-Jagd", Display, 22, Hex(0xff6a8a));
            yy += S(31);
            Text(new Rect(xx, yy, iw, ih), info, Semi, 13, Muted, TextAnchor.UpperLeft, true);
            yy += ih + S(10);
            if (mx == 0) Text(new Rect(xx, yy, iw, S(18)), "Noch kein Nebelfürst besiegt.", Semi, 13, Muted);
            for (int k = 1; k <= mx; k++)
            {
                var rr = new Rect(xx, yy, iw, rowH);
                Box(rr, Inset, Clear, 10, 0);
                int top = Mathf.Min(10, profile.hunt[k] + 1);
                float goW = TextW("Jagen", Bold, 14) + S(24), bx = rr.xMax - S(8) - goW;
                var go = new Rect(bx, rr.y + S(7), goW, S(30));
                var plus = new Rect(go.x - S(6 + 30), rr.y + S(7), S(30), S(30));
                var tv = new Rect(plus.x - S(6 + 44), rr.y, S(44), rowH);
                var minus = new Rect(tv.x - S(6 + 30), rr.y + S(7), S(30), S(30));
                float nw = minus.x - rr.x - S(14);
                Text(new Rect(rr.x + S(8), rr.y + S(5), nw, S(17)), Content.Bosses[k - 1], Bold, 13, Ink);
                Text(new Rect(rr.x + S(8), rr.y + S(23), nw, S(15)), "Mythisch: " + Gear.Myths[k - 1].name + (profile.hunt[k] > 0 ? " · beste Stufe " + profile.hunt[k] : ""), Semi, 11, Muted);
                if (StepBtn(minus, "−", open && huntSel[k] > 1)) huntSel[k]--;
                Text(tv, "St. " + huntSel[k], Bold, 14, Ink, TextAnchor.MiddleCenter);
                if (StepBtn(plus, "+", open && huntSel[k] < top)) huntSel[k]++;
                Box(go, Hover(go) && open ? Hex(0xe0628a) : Hex(0xd64f7a), Clear, 8, 0);
                Text(go, "Jagen", Bold, 14, Color.white, TextAnchor.MiddleCenter);
                if (Click(go, open)) { StartRun(RunMode.Hunt, k, huntSel[k]); GUI.color = old; return; }
                yy += rowH + S(6);
            }
            if (mx > 0) yy -= S(6);
            yy += S(10);
            for (int i = 0; i < labels.Count; i++)
                Text(new Rect(xx + pos[i].x, yy + pos[i].y, i == 0 ? iw : S(200), lineH), labels[i].Item1, Semi, 11.5f, labels[i].Item2);
            GUI.color = old;
            y += h + S(14);
        }

        bool StepBtn(Rect r, string t, bool enabled)
        {
            var old = GUI.color; if (!enabled) GUI.color = A(old, old.a * .4f);
            Box(r, Line, Clear, 8, 0);
            Text(r, t, Bold, 16, Ink, TextAnchor.MiddleCenter);
            GUI.color = old;
            return Click(r, enabled);
        }

        // ---------- Held ----------
        void TabHero(float x, ref float y, float w)
        {
            var hd = Content.Hero(profile.hero);
            string sk = profile.SkinOf(hd.id);
            var skin = Cosmetics.Skin(sk);
            var m = RunMults.From(profile.levels, hd, profile);
            // Heldenkarte
            float tx = x + S(12 + 84 + 14), tw = w - S(12 + 84 + 14 + 12);
            string desc = hd.role + ". " + hd.desc;
            float dh = TextH(desc, Semi, 12, tw);
            float textH = S(22) + dh + S(8) + S(34);
            float ch = S(24) + Mathf.Max(S(84), textH);
            var cr = new Rect(x, y, w, ch);
            Card(cr, 14);
            var av = new Rect(x + S(12), y + (ch - S(84)) / 2, S(84), S(84));
            Box(av, Inset, Line, 12);
            if (Event.current.type == EventType.Repaint) GUI.DrawTexture(new Rect(av.center.x - S(31), av.yMax - S(80), S(62), S(78)), Figure.Hero(hd.id, sk));
            float ty = y + (ch - textH) / 2;
            Text(new Rect(tx, ty, tw, S(22)), hd.name + (skin != null ? " · " + skin.name : ""), Bold, 18, Ink);
            Text(new Rect(tx, ty + S(22), tw, dh), desc, Semi, 12, Muted, TextAnchor.UpperLeft, true);
            float sy = ty + S(22) + dh + S(8), sw3 = (tw - S(12)) / 3;
            var stats = new[] { ("Schaden/s", (Mathf.Round(hd.dmg / hd.rate * m.hero * 10) / 10f).ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("de-DE"))), ("Reichweite", hd.range.ToString("0")), ("Bastion", m.lives.ToString()) };
            for (int i = 0; i < 3; i++)
            {
                Text(new Rect(tx + i * (sw3 + S(6)), sy, sw3, S(14)), stats[i].Item1, Semi, 11, Muted);
                Text(new Rect(tx + i * (sw3 + S(6)), sy + S(14), sw3, S(20)), stats[i].Item2, Bold, 15, Ink);
            }
            y += ch + S(14);
            Para(x, ref y, w, "Eigenschaft: " + hd.passive + ". Wechseln kannst du den Helden mit den Pfeilen im Menü.", Semi, 13, Muted, TextAnchor.UpperLeft, 14);

            // Umschalter Skills / Upgrades
            var seg = new Rect(x, y, w, S(43));
            Card(seg, 12);
            var a = new Rect(seg.x + S(4), seg.y + S(4), (w - S(12)) / 2, S(35)); var b = new Rect(a.xMax + S(4), a.y, a.width, a.height);
            if (!segUps) Box(a, Line, Clear, 9, 0); else Box(b, Line, Clear, 9, 0);
            Text(a, $"Skills ({profile.SpFree} frei)", Bold, 14, segUps ? Muted : Ink, TextAnchor.MiddleCenter);
            Text(b, "Upgrades", Bold, 14, segUps ? Ink : Muted, TextAnchor.MiddleCenter);
            if (Click(a)) segUps = false;
            if (Click(b)) segUps = true;
            y += S(43) + S(14);
            if (segUps) UpgradesList(x, ref y, w); else SkillsList(x, ref y, w, hd);
        }

        void UpgradesList(float x, ref float y, float w)
        {
            Para(x, ref y, w, $"Du hast <color=#ff8a3d>{profile.embers}</color> Embers. Jede gekaufte Stufe macht die nächste teurer.", Semi, 13, Muted, TextAnchor.UpperCenter, 10);
            int price = profile.UpgradeCost(0);
            for (int i = 0; i < 5; i++)
            {
                int lv = profile.UpgradeLevel(i), max = Profile.UpgradeMax[i];
                bool maxed = lv >= max;
                string bt = maxed ? "Maximal" : price + " Embers";
                float bw = Mathf.Max(S(84), TextW(bt, Bold, 14) + S(24));
                float lw = w - S(24) - bw - S(10);
                float ph = TextH(Profile.UpgradeInfo[i], Semi, 12.5f, lw);
                float h = S(10) + S(19) + S(4) + ph + S(4) + S(15) + S(10);
                var r = new Rect(x, y, w, h);
                Card(r, 10);
                Text(new Rect(x + S(12), y + S(10), lw, S(19)), Profile.UpgradeNames[i], Bold, 15, Ink);
                Text(new Rect(x + S(12), y + S(33), lw, ph), Profile.UpgradeInfo[i], Semi, 12.5f, Muted, TextAnchor.UpperLeft, true);
                Text(new Rect(x + S(12), y + S(37) + ph, lw, S(15)), $"Stufe {lv} von {max}", Semi, 12, Muted);
                var br = new Rect(r.xMax - S(12) - bw, r.center.y - S(19), bw, S(38));
                if (ListBtn(br, bt, !maxed && profile.embers >= price, 14)) { profile.BuyUpgrade(i); SaveSystem.Save(profile); }
                y += h + S(8);
            }
            y += S(6);
        }

        void SkillsList(float x, ref float y, float w, HeroDef hd)
        {
            Para(x, ref y, w, $"Freie Skillpunkte: <color=#6fe0d0>{profile.SpFree}</color>. Du nimmst zwei Skills in den Lauf mit (drei mit dem Herz des Nebels). Knoten eines Astes werden der Reihe nach gekauft.", Semi, 13, Muted, TextAnchor.UpperCenter, 10);
            foreach (var s in SkillBook.ForHero(hd.id))
            {
                bool un = profile.SkillUnlocked(s.id);
                float iw = w - S(24);
                bool on = profile.Equipped(hd.id, s.id);
                string eqT = on ? "Ausgerüstet" : "Ausrüsten";
                float ebw = un ? TextW(eqT, Semi, 13) + S(22) : 0;
                float hw = iw - (un ? ebw + S(8) : 0);
                float cdV = s.cd * (profile.Has(s.id, s.cdNode) ? s.cdFactor : 1) * (1 - profile.GearStat("helm") / 100f);
                string sub = un ? $"Abklingzeit {Mathf.RoundToInt(cdV)} s" : $"Freischalten: Nebelfürst {s.unlockBoss} besiegen";
                float infoH = TextH(s.info, Semi, 12, hw);
                float headH = S(19) + infoH + S(15);
                // Knoten: zwei Spalten
                float nw = (iw - S(6)) / 2;
                float[] nh = new float[s.nodes.Length];
                for (int k = 0; k < s.nodes.Length; k++) nh[k] = S(7) + S(14) + TextH(s.nodes[k], Semi, 12, nw - S(16)) + S(7);
                float nodesH = 0;
                for (int k = 0; k < s.nodes.Length; k += 2) nodesH += Mathf.Max(nh[k], k + 1 < nh.Length ? nh[k + 1] : 0) + S(6);
                nodesH -= S(6);
                float h = S(10) + headH + S(8) + nodesH + S(10);
                var r = new Rect(x, y, w, h);
                var old = GUI.color; if (!un) GUI.color = A(old, .55f);
                Card(r, 10);
                float yy = y + S(10), xx = x + S(12);
                Text(new Rect(xx, yy, hw, S(19)), s.name, Bold, 15, Ink);
                Text(new Rect(xx, yy + S(19), hw, infoH), s.info, Semi, 12, Muted, TextAnchor.UpperLeft, true);
                Text(new Rect(xx, yy + S(19) + infoH, hw, S(15)), sub, Semi, 12, Muted);
                if (un)
                {
                    var eb = new Rect(xx + iw - ebw, yy + (headH - S(30)) / 2, ebw, S(30));
                    Box(eb, Clear, on ? EmberC : Line, 8);
                    Text(eb, eqT, Semi, 13, on ? EmberC : Ink, TextAnchor.MiddleCenter);
                    if (Click(eb)) { profile.ToggleSkill(hd.id, s.id); SaveSystem.Save(profile); }
                }
                yy += headH + S(8);
                int have = profile.Nodes(s.id);
                for (int k = 0; k < s.nodes.Length; k += 2)
                {
                    float rh = Mathf.Max(nh[k], k + 1 < nh.Length ? nh[k + 1] : 0);
                    for (int j = k; j < Mathf.Min(k + 2, s.nodes.Length); j++)
                    {
                        var nr = new Rect(xx + (j - k) * (nw + S(6)), yy, nw, rh);
                        bool owned = have > j;
                        int cost = SkillBook.NodeCost[j];
                        bool can = !owned && un && have == j && profile.SpFree >= cost;
                        var o2 = GUI.color; if (!owned && !can) GUI.color = A(o2, o2.a * .6f);
                        Box(nr, owned ? Hex(0x14261f) : Inset, owned ? Mint : (Hover(nr) && can ? Hex(0x4a5a66) : Line), 8);
                        Text(new Rect(nr.x + S(8), nr.y + S(7), nw - S(16), S(14)), owned ? "Gekauft" : cost + (cost > 1 ? " Punkte" : " Punkt"), Bold, 11, Mint);
                        Text(new Rect(nr.x + S(8), nr.y + S(21), nw - S(16), rh - S(28)), s.nodes[j], Semi, 12, Ink, TextAnchor.UpperLeft, true);
                        GUI.color = o2;
                        if (Click(nr, can)) { profile.BuyNode(s.id); SaveSystem.Save(profile); }
                    }
                    yy += rh + S(6);
                }
                GUI.color = old;
                y += h + S(8);
            }
            y += S(6);
        }

        // ---------- Inventar ----------
        void TabInv(float x, ref float y, float w)
        {
            Sec(x, ref y, w, "Ausrüstung");
            float g = S(8), sw = (w - 4 * g) / 5;
            for (int i = 0; i < 5; i++)
            {
                var sl = Gear.Slots[i];
                var it = profile.GearIn(sl.id);
                var r = new Rect(x + i * (sw + g), y, sw, sw);
                var rc = it != null ? Hex(Gear.Rar[it.rar].color) : Line;
                if (Visible(r.y, r.height)) Box(r, it != null ? Hex(0x181d23) : Inset, rc, 12, it != null ? 1 : 1.2f);
                var tc = it != null ? Ink : Muted;
                float content = S(24 + 4 + 13) + (it != null ? S(13) : 0), cy = r.center.y - content / 2;
                if (Event.current.type == EventType.Repaint)
                {
                    var old = GUI.color; GUI.color = A(tc, .7f);
                    GUI.DrawTexture(new Rect(r.center.x - S(12), cy, S(24), S(24)), Figure.Icon(sl.id));
                    GUI.color = old;
                }
                Text(new Rect(r.x, cy + S(28), sw, S(13)), sl.name, Semi, 10.5f, tc, TextAnchor.MiddleCenter);
                if (it != null) Text(new Rect(r.x, cy + S(41), sw, S(13)), (sl.neg ? "−" : "+") + it.val + sl.unit, Bold, 10, rc, TextAnchor.MiddleCenter);
            }
            y += sw + S(14);
            var eq = profile.EquippedItems();
            string sum;
            if (eq.Count > 0)
            {
                var parts = new List<string>();
                foreach (var sl in Gear.Slots) { int v = profile.GearStat(sl.id); if (v != 0) parts.Add(sl.stat + " " + (sl.neg ? "−" : "+") + v + sl.unit); }
                sum = string.Join(" · ", parts) + ". Ausrüstung wirkt in allen Modi.";
            }
            else sum = "Ausrüstung droppt in der Boss-Jagd. Sie wirkt in allen Modi.";
            Note(x, ref y, w, sum);

            Sec(x, ref y, w, "Taschen", "· " + profile.bag.Count + " / " + Gear.BagMax);
            var sorted = new List<Item>(profile.bag);
            sorted.Sort((a, b) => a.rar != b.rar ? b.rar - a.rar : string.CompareOrdinal(a.slot, b.slot));
            if (sorted.Count == 0) Note(x, ref y, w, "Noch leer.");
            foreach (var it in sorted)
            {
                bool on = profile.IsWorn(it);
                var acts = new List<(string, Action, bool)> { (on ? "Ablegen" : "Anlegen", () => { profile.ToggleWear(it); SaveSystem.Save(profile); }, false) };
                if (!on) acts.Add(("Wegwerfen", () => { profile.Discard(it); SaveSystem.Save(profile); }, true));
                ItemCard(x, ref y, w, it, acts);
                y += S(8);
            }
            y += S(6);

            Sec(x, ref y, w, "Skins");
            var cards = new List<(string hero, string skin)>();
            foreach (var h in Content.Heroes)
            {
                bool any = false; foreach (var sid in profile.skins) { var k = Cosmetics.Skin(sid); if (k != null && k.hero == h.id) any = true; }
                if (!profile.HeroUnlocked(h.id) && !any) continue;
                cards.Add((h.id, null));
                foreach (var sid in profile.skins) { var k = Cosmetics.Skin(sid); if (k != null && k.hero == h.id) cards.Add((h.id, sid)); }
            }
            Grid(x, ref y, w, cards.Count, (i, r, measure) =>
            {
                var (hid, sid) = cards[i];
                bool on = profile.SkinOf(hid) == sid;
                return SkinCard(r, hid, sid, on ? "Ausgerüstet" : "Ausrüsten", !on, measure, () => { profile.SetSkin(hid, sid); SaveSystem.Save(profile); if (hid == viewHero) ShowStageHero(viewHero, true); });
            });

            Sec(x, ref y, w, "Sammlung");
            if (profile.cosm.Count == 0) Note(x, ref y, w, "Noch leer. Optik-Belohnungen aus dem Saison-Pass landen hier.");
            else Grid(x, ref y, w, profile.cosm.Count, (i, r, measure) =>
            {
                string n = Cosmetics.CosmName(profile.cosm[i]);
                float th = TextH(n, Bold, 14, r.width - S(20));
                if (!measure) { Card(new Rect(r.x, r.y, r.width, r.height), 12); Text(new Rect(r.x + S(10), r.y + S(10), r.width - S(20), th), n, Bold, 14, Ink, TextAnchor.UpperLeft, true); }
                return th + S(20);
            });
        }

        /// <summary>Raster wie .grid2 (Spalten ab 140 px). cell(i, rect, nurMessen) gibt die Höhe zurück.</summary>
        void Grid(float x, ref float y, float w, int n, Func<int, Rect, bool, float> cell)
        {
            if (n == 0) return;
            float g = S(8);
            int cols = Mathf.Max(1, Mathf.FloorToInt((w + g) / (S(140) + g)));
            float cw = (w - g * (cols - 1)) / cols;
            for (int i = 0; i < n; i += cols)
            {
                float rh = 0;
                for (int j = i; j < Mathf.Min(n, i + cols); j++) rh = Mathf.Max(rh, cell(j, new Rect(0, 0, cw, 0), true));
                for (int j = i; j < Mathf.Min(n, i + cols); j++) cell(j, new Rect(x + (j - i) * (cw + g), y, cw, rh), false);
                y += rh + g;
            }
            y += S(14) - g;
        }

        float SkinCard(Rect r, string hid, string sid, string btn, bool enabled, bool measure, Action act)
        {
            var hd = Content.Hero(hid);
            var k = Cosmetics.Skin(sid);
            string name = k != null ? k.name : "Standard";
            string info = hd.name + (k != null ? " · " + k.info : "");
            float iw = r.width - S(20);
            float ih = TextH(info, Semi, 11.5f, iw);
            float h = S(10) + S(54) + S(6) + S(18) + S(6) + ih + (btn != null ? S(6) + S(32) : 0) + S(10);
            if (measure) return h;
            if (!Visible(r.y, r.height)) return h;
            bool on = profile.SkinOf(hid) == sid;
            Card(r, 12, on ? EmberC : (Color?)null);
            var sw = new Rect(r.x + S(10), r.y + S(10), iw, S(54));
            int cape = k != null ? k.cape : HeroModel.For(hid).cape;
            BoxGrad(sw, Hex(cape, .2f), Inset, Clear, 8, 0);
            if (Event.current.type == EventType.Repaint) GUI.DrawTexture(new Rect(sw.center.x - S(20), sw.yMax - S(50), S(40), S(50)), Figure.Hero(hid, sid));
            float yy = sw.yMax + S(6);
            Text(new Rect(r.x + S(10), yy, iw, S(18)), name, Bold, 14, k != null && k.rare ? Gold : Ink);
            yy += S(24);
            Text(new Rect(r.x + S(10), yy, iw, ih), info, Semi, 11.5f, Muted, TextAnchor.UpperLeft, true);
            if (btn != null && ListBtn(new Rect(r.x + S(10), r.yMax - S(10 + 32), iw, S(32)), btn, enabled)) act();
            return h;
        }

        float ItemCardHeight(float w, Item it, int nActs, float bw)
        {
            float iw = w - S(4 + 10 + 10) - (bw > 0 ? bw + S(10) : 0);
            string sub = Gear.Rar[it.rar].name + " · " + Gear.Slot(it.slot).name + " · " + Gear.StatText(it);
            float sh = TextH(sub, Semi, 12, iw);
            float mh = it.myth ? TextH(Gear.Myths[it.boss - 1].fx, Semi, 12, iw) : 0;
            float th = S(18) + S(2) + sh + (it.myth ? S(2) + mh : 0);
            float ah = nActs == 0 ? 0 : nActs * S(28) + (nActs - 1) * S(4);
            return S(16) + Mathf.Max(th, ah);
        }

        void ItemCard(float x, ref float y, float w, Item it, List<(string t, Action a, bool alt)> acts)
        {
            var rc = Hex(Gear.Rar[it.rar].color);
            float bw = 0;
            if (acts != null) foreach (var a in acts) bw = Mathf.Max(bw, TextW(a.t, Bold, 12) + S(22));
            float iw = w - S(4 + 10 + 10) - (bw > 0 ? bw + S(10) : 0);
            string sub = Gear.Rar[it.rar].name + " · " + Gear.Slot(it.slot).name + " · " + Gear.StatText(it);
            float sh = TextH(sub, Semi, 12, iw);
            float mh = it.myth ? TextH(Gear.Myths[it.boss - 1].fx, Semi, 12, iw) : 0;
            float th = S(18) + S(2) + sh + (it.myth ? S(2) + mh : 0);
            float ah = acts == null ? 0 : acts.Count * S(28) + (acts.Count - 1) * S(4);
            float h = ItemCardHeight(w, it, acts == null ? 0 : acts.Count, bw);
            var r = new Rect(x, y, w, h);
            if (Visible(r.y, r.height))
            {
                Box(r, Panel, Line, 10);
                Box(new Rect(r.x, r.y, S(14), r.height), rc, Clear, 10, 0);
                Box(new Rect(r.x + S(4), r.y + S(1), r.width - S(5), r.height - S(2)), Panel, Clear, 8, 0);
            }
            float xx = x + S(14), yy = y + S(8) + (h - S(16) - th) / 2;
            Text(new Rect(xx, yy, iw, S(18)), it.name, Bold, 14, rc);
            Text(new Rect(xx, yy + S(20), iw, sh), sub, Semi, 12, Muted, TextAnchor.UpperLeft, true);
            if (it.myth) Text(new Rect(xx, yy + S(22) + sh, iw, mh), Gear.Myths[it.boss - 1].fx, Semi, 12, rc, TextAnchor.UpperLeft, true);
            if (acts != null)
            {
                float ay = y + (h - ah) / 2;
                foreach (var a in acts)
                {
                    var br = new Rect(r.xMax - S(10) - bw, ay, bw, S(28));
                    if (a.alt ? AltBtn(br, a.t) : ListBtn(br, a.t, true, 12, 8)) a.a();
                    ay += S(32);
                }
            }
            y += h;
        }

        // ---------- Missionen ----------
        void TabMis(float x, ref float y, float w)
        {
            var now = DateTime.Now;
            int hrs = Mathf.CeilToInt((float)(now.Date.AddDays(1) - now).TotalHours);
            Sec(x, ref y, w, "Täglich", "· neu in " + hrs + " Std.");
            foreach (var m in profile.DailyList()) { MisRow(x, ref y, w, m, false); y += S(8); }
            y += S(6);
            Sec(x, ref y, w, "Wöchentlich");
            foreach (var m in profile.WeeklyList()) { MisRow(x, ref y, w, m, true); y += S(8); }
            y += S(6);
            Note(x, ref y, w, "Missionen geben Pass-Erfahrung und ein paar Embers. Fortschritt zählt am Ende jedes Laufs.");
        }

        void MisRow(float x, ref float y, float w, MissionState m, bool weekly)
        {
            int xp = weekly ? Missions.WeeklyXp : Missions.DailyXp, em = weekly ? Missions.WeeklyEm : Missions.DailyEm;
            string bt = m.got ? "Abgeholt" : "Abholen";
            float bw = Mathf.Max(S(88), TextW(bt, Bold, 13) + S(24));
            float lw = w - S(24) - bw - S(10);
            string sm = Mathf.Min(m.v, m.def.goal) + " / " + m.def.goal + "  ·  +" + xp + " Pass-Erfahrung, +" + em + " Embers";
            float th = TextH(m.def.text, Bold, 14, lw), sh = TextH(sm, Semi, 12, lw);
            float h = S(10) + th + S(4) + sh + S(4) + S(6) + S(10);
            var r = new Rect(x, y, w, h);
            var old = GUI.color; if (m.got) GUI.color = A(old, .6f);
            Card(r, 12);
            Text(new Rect(x + S(12), y + S(10), lw, th), m.def.text, Bold, 14, Ink, TextAnchor.UpperLeft, true);
            Text(new Rect(x + S(12), y + S(14) + th, lw, sh), sm, Semi, 12, Muted, TextAnchor.UpperLeft, true);
            var bar = new Rect(x + S(12), y + S(18) + th + sh, lw, S(6));
            Box(bar, Inset, Clear, 3, 0);
            float f = Mathf.Clamp01(m.v / (float)m.def.goal);
            if (f > 0) Box(new Rect(bar.x, bar.y, Mathf.Max(S(6), bar.width * f), bar.height), Mint, Clear, 3, 0);
            if (ListBtn(new Rect(r.xMax - S(12) - bw, r.center.y - S(17), bw, S(34)), bt, !m.got && m.Done)) { profile.ClaimMission(m, weekly); SaveSystem.Save(profile); }
            GUI.color = old;
            y += h;
        }

        // ---------- Saison-Pass ----------
        void TabPass(float x, ref float y, float w)
        {
            int L = profile.PassLevel;
            bool showBuy = !profile.passPrem;
            float h = S(14) + S(15) + S(8) + S(27) + S(8) + S(17) + S(8) + S(8) + (showBuy ? S(8) + S(44) + S(8) + S(14) : 0) + S(14);
            var r = new Rect(x, y, w, h);
            if (Visible(r.y, h)) BoxGrad(r, Hex(0x2b1d3d), Panel, Hex(0x4a3a66), 14, 1, 135);
            float xx = x + S(14), iw = w - S(28), yy = y + S(14);
            Text(new Rect(xx, yy, iw, S(15)), "Saison 1", Semi, 12, Muted); yy += S(23);
            Text(new Rect(xx, yy, iw, S(27)), "Nebelmond", Display, 22, Violet); yy += S(35);
            int into = profile.passXp - L * Pass.Xp;
            Text(new Rect(xx, yy, iw, S(17)), "Stufe " + L + " von " + Pass.Tiers, Bold, 13, Ink);
            Text(new Rect(xx, yy, iw, S(17)), L >= Pass.Tiers ? "Maximal" : into + " / " + Pass.Xp + " Erfahrung", Bold, 13, Muted, TextAnchor.MiddleRight);
            yy += S(25);
            var bar = new Rect(xx, yy, iw, S(8));
            Box(bar, Inset, Clear, 4, 0);
            float f = L >= Pass.Tiers ? 1 : into / (float)Pass.Xp;
            if (f > 0) Box(new Rect(bar.x, bar.y, Mathf.Max(S(8), iw * f), S(8)), Violet, Clear, 4, 0);
            yy += S(16);
            if (showBuy)
            {
                if (BigBtn(new Rect(xx, yy, iw, S(44)), "Premium-Pass freischalten", false, true, 15)) { profile.passPrem = true; SaveSystem.Save(profile); }
                yy += S(52);
                Text(new Rect(xx, yy, iw, S(14)), "Prototyp: Freischalten kostet hier nichts, im fertigen Spiel ist es ein Kauf.", Semi, 11, Muted, TextAnchor.MiddleCenter);
            }
            y += h + S(14);

            float c0 = S(38), g = S(6), cw = (w - c0 - 2 * g) / 2;
            Text(new Rect(x + c0 + g, y, cw, S(14)), "GRATIS", Bold, 11, Muted);
            Text(new Rect(x + c0 + g * 2 + cw, y, cw, S(14)), "PREMIUM", Bold, 11, Muted);
            y += S(14) + S(14);
            for (int lv = 1; lv <= Pass.Tiers; lv++)
            {
                var rf = Pass.RewardFor(lv, false); var rp = Pass.RewardFor(lv, true);
                float th = Mathf.Max(TextH(rf.Text, Semi, 12, cw - S(16)), TextH(rp.Text, Semi, 12, cw - S(16)));
                float rh = S(14) + th;
                if (Visible(y, rh))
                {
                    bool reached = lv <= L;
                    var ln = new Rect(x, y, c0, rh);
                    Box(ln, reached ? Violet : Inset, Clear, 8, 0);
                    Text(ln, lv.ToString(), Bold, 15, reached ? Dark : Muted, TextAnchor.MiddleCenter);
                    for (int p = 0; p < 2; p++)
                    {
                        bool prem = p == 1; var rw = prem ? rp : rf;
                        var rr = new Rect(x + c0 + g + p * (cw + g), y, cw, rh);
                        bool got = profile.PassGot(lv, prem), can = profile.CanClaim(lv, prem), lockd = prem && !profile.passPrem;
                        var old = GUI.color;
                        if (got) GUI.color = A(old, .45f); else if (!can && lockd) GUI.color = A(old, .6f);
                        Color fill = prem ? Hex(0x1f1a2a) : Panel, border = can ? Mint : prem ? Hex(0x4a3a66) : Line;
                        Box(rr, fill, border, 9, can ? 2 : 1);
                        var tr = new Rect(rr.x + S(8), rr.y + S(7), cw - S(16), th);
                        Text(tr, rw.Text, Semi, 12, Ink, TextAnchor.UpperLeft, true);
                        if (got) Fill(new Rect(tr.x, tr.y + S(8), Mathf.Min(tr.width, TextW(rw.Text, Semi, 12)), Mathf.Max(1, S(1))), Ink);
                        GUI.color = old;
                        if (Click(rr, can)) { profile.ClaimPass(lv, prem); SaveSystem.Save(profile); }
                    }
                }
                y += rh + S(6);
            }
            y += S(8);
        }

        // ---------- Shop ----------
        void TabShop(float x, ref float y, float w)
        {
            string[] li = { "Schnellvorlauf 2x, dauerhaft", "Skin nach Wahl: Ascheklinge oder Glutritter", "500 Glimmer" };
            bool picking = bundlePick && !profile.bundle;
            float h = S(14) + S(29) + S(8) + li.Length * S(22) + S(8) + (picking ? 0 : S(48) + S(8)) + S(14) + S(14);
            var r = new Rect(x, y, w, h);
            if (Visible(r.y, h)) BoxGrad(r, Hex(0x3a2112), Panel, EmberDeep, 14, 1, 135, .7f);
            float xx = x + S(14), iw = w - S(28), yy = y + S(14);
            Text(new Rect(xx, yy, iw, S(29)), "Starter-Bundle", Display, 24, EmberC); yy += S(37);
            foreach (var l in li) { Text(new Rect(xx + S(4), yy, iw, S(22)), "•  " + l, Semi, 13.5f, Ink); yy += S(22); }
            yy += S(8);
            if (!picking)
            {
                if (BigBtn(new Rect(xx, yy, iw, S(48)), profile.bundle ? "Gekauft" : "Bundle holen", false, !profile.bundle)) bundlePick = true;
                yy += S(56);
            }
            Text(new Rect(xx, yy, iw, S(14)), "Prototyp: kostenlos zum Testen. Preis folgt.", Semi, 11, Muted, TextAnchor.MiddleCenter);
            y += h + S(14);
            if (picking)
            {
                var pick = new[] { "ascheklinge", "glutritter" };
                Grid(x, ref y, w, 2, (i, rr, measure) =>
                {
                    var k = Cosmetics.Skin(pick[i]);
                    return SkinCard(rr, k.hero, k.id, k.name + " wählen", true, measure, () => { profile.TakeBundle(k.id); bundlePick = false; SaveSystem.Save(profile); });
                });
            }

            Sec(x, ref y, w, "Skins für Glimmer");
            var shop = new List<SkinDef>(); foreach (var k in Cosmetics.Skins) if (k.src == "shop") shop.Add(k);
            Grid(x, ref y, w, shop.Count, (i, rr, measure) =>
            {
                var k = shop[i]; bool own = profile.OwnsSkin(k.id);
                return SkinCard(rr, k.hero, k.id, own ? "Im Besitz" : k.cost + " Glimmer", !own && profile.glimmer >= k.cost, measure, () => { if (profile.BuySkin(k.id)) SaveSystem.Save(profile); });
            });

            Sec(x, ref y, w, "Glimmer");
            var packs = new[] { (500, "Kleiner Beutel"), (1200, "Truhe"), (2600, "Schatzkammer") };
            Grid(x, ref y, w, packs.Length, (i, rr, measure) =>
            {
                float hh = S(10 + 18 + 6 + 15 + 6 + 32 + 10);
                if (measure) return hh;
                Card(rr, 12);
                Text(new Rect(rr.x + S(10), rr.y + S(10), rr.width - S(20), S(18)), packs[i].Item1 + " Glimmer", Bold, 14, Ink);
                Text(new Rect(rr.x + S(10), rr.y + S(34), rr.width - S(20), S(15)), packs[i].Item2 + " · Preis folgt", Semi, 11.5f, Muted);
                if (ListBtn(new Rect(rr.x + S(10), rr.yMax - S(42), rr.width - S(20), S(32)), "Testweise holen", true)) { profile.glimmer += packs[i].Item1; SaveSystem.Save(profile); }
                return hh;
            });
            Note(x, ref y, w, "Im Shop gibt es nur Optik und Komfort. Embers, Skillpunkte und Ausrüstung kann man nicht kaufen.");
        }

        // ================= Lauf =================
        void Chip(ref float x, float y, string label, string val, Color vc)
        {
            float w = TextW(label + " ", Semi, 13) + TextW(val, Bold, 13) + S(20) + S(2);
            var r = new Rect(x, y, w, S(26));
            Box(r, new Color(18 / 255f, 22 / 255f, 26 / 255f, .78f), Line, 999);
            Text(new Rect(r.x + S(10), r.y, w, r.height), label + " ", Semi, 13, Ink);
            Text(new Rect(r.xMax - S(10) - TextW(val, Bold, 13) - S(1), r.y, S(80), r.height), val, Bold, 13, vc);
            x += w + S(6);
        }

        void RunGui()
        {
            if (sim == null) return;
            bool live = screen == Screen.Run && !paused;
            clip = live ? All : Off;
            float top = S(8);
            float cx = S(16);
            Chip(ref cx, top, "Welle", sim.wave.ToString(), EmberC);
            Chip(ref cx, top, "Bastion", Mathf.Max(0, sim.lives).ToString(), Danger);
            Chip(ref cx, top, "Münzen", sim.coins.ToString(), Gold);
            Chip(ref cx, top, "Skillpunkte", (profile.sp + sim.spRun).ToString(), Mint);
            if (sim.mode == RunMode.Storm) { int s = Mathf.CeilToInt(sim.timeLeft); Chip(ref cx, top, "Zeit", s / 60 + ":" + (s % 60).ToString("00"), Danger); }
            if (sim.build && sim.phase == Phase.Pause)
            {
                string gt = "Los (" + Mathf.CeilToInt(sim.timer) + " s)";
                var gr = new Rect(cx, top - S(1), SmallW(gt), S(28));
                uiRects.Add(gr);
                if (SmallBtn(gr, gt)) sim.EndBuild();
            }
            // rechts: 2x und Pause
            float rx = W - S(16);
            var pr = new Rect(rx - SmallW("Pause"), top - S(1), SmallW("Pause"), S(28));
            var fr = new Rect(pr.x - S(6) - SmallW("2x"), pr.y, SmallW("2x"), S(28));
            uiRects.Add(pr); uiRects.Add(fr);
            bool storm = sim.mode == RunMode.Storm;
            if (SmallBtn(fr, "2x", profile.ff && !storm, !storm)) { profile.ff = !profile.ff; SaveSystem.Save(profile); }
            if (SmallBtn(pr, "Pause") && live) paused = true;

            // Buffs links
            float by = S(92);
            foreach (var kv in sim.buffs)
            {
                if (kv.Value <= 0) continue;
                string n = SkillBook.Get(kv.Key)?.name ?? (kv.Key == "haste" ? "Schattentempo" : kv.Key == "trail" ? "Sturmsporen" : kv.Key);
                Text(new Rect(S(16), by, S(300), S(16)), n + " " + kv.Value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s", Semi, 12, Gold, TextAnchor.MiddleLeft, false, .6f);
                by += S(20);
            }

            // Preise über den Bauplätzen
            foreach (var pl in sim.plots)
            {
                if (pl.level >= Balance.TowerMaxLevel) continue;
                if (pl.level == 0 && sim.onPlot == pl && sim.UnlockedTowerCount() > 1) continue;
                Vector3 sp = cam.WorldToScreenPoint(ToWorld(pl.pos, pl.level > 0 ? 1.25f + pl.level * .15f : .45f));
                if (sp.z < 0) continue;
                string t = (pl.level == 0 ? "" : "↑") + pl.Cost;
                float tw = TextW(t, Bold, 13) + S(14);
                var r = new Rect(sp.x - tw / 2, H - sp.y - S(11), tw, S(22));
                Box(r, new Color(.047f, .059f, .07f, .75f), Clear, 999, 0);
                Text(r, t, Bold, 13, sim.coins >= pl.Cost ? Gold : Muted, TextAnchor.MiddleCenter);
            }

            // Bossbalken unten links
            foreach (var e in sim.enemies)
            {
                if (e.boss == 0 || e.hp <= 0) continue;
                float x0 = S(16), w = Mathf.Min(W - S(16) - S(120), S(520)), y0 = H - S(34) - S(12) - S(4) - S(17);
                string nm = e.name + (e.heads > 0 ? " (" + e.heads + " Köpfe)" : "") + (e.headT > 0 && e.heads < 3 ? " · Nachwachsen in " + Mathf.CeilToInt(e.headT) + " s" : "");
                Text(new Rect(x0, y0, w, S(17)), nm, Bold, 13, Ink, TextAnchor.MiddleLeft, false, .8f);
                Text(new Rect(x0, y0, w, S(17)), Mathf.CeilToInt(e.hp).ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("de-DE")), Bold, 13, Ink, TextAnchor.MiddleRight, false, .8f);
                var tr = new Rect(x0, y0 + S(21), w, S(12));
                Box(tr, new Color(10 / 255f, 12 / 255f, 15 / 255f, .8f), Line, 6);
                float f = Mathf.Clamp01(e.hp / e.max);
                if (f > 0) Box(new Rect(tr.x + S(1), tr.y + S(1), Mathf.Max(S(4), (tr.width - S(2)) * f), tr.height - S(2)), Hex(0xd64f7a), Clear, 5, 0);
                break;
            }

            // Skills unten rechts (Platz 0 ganz rechts)
            float sx = W - S(16) - S(78);
            string[] keys = { "Leertaste", "E", "Q" };
            for (int i = 0; i < 3; i++)
            {
                var id = sim.slots[i];
                if (id == null) continue;
                var s = SkillBook.Get(id);
                float left = sim.CdLeft(id), cd = Mathf.Max(.01f, sim.CdOf(id));
                var r = new Rect(sx, H - S(20) - S(78), S(78), S(78));
                uiRects.Add(r);
                bool ready = left <= 0;
                Orb(r, new[] { (0f, Hex(0x3a2216)), (1f, Hex(0x1a1412)) }, ready ? EmberC : Line, 2, .5f, .4f);
                if (!ready && Event.current.type == EventType.Repaint)
                {
                    float k = Mathf.Clamp01(left / cd);
                    var cr = new Rect(r.x, r.y + r.height * (1 - k), r.width, r.height * k);
                    GUI.DrawTextureWithTexCoords(cr, Disc(new Color(0, 0, 0, .6f)), new Rect(0, 0, 1, k));
                }
                Text(new Rect(r.x + S(4), r.y + S(18), r.width - S(8), S(30)), s.name, Bold, 12, Ink, TextAnchor.MiddleCenter, true);
                Text(new Rect(r.x, r.y + S(44), r.width, S(15)), keys[i], Semi, 12, Muted, TextAnchor.MiddleCenter);
                if (Click(r, live && ready)) sim.UseSkill(i);
                sx -= S(78 + 10);
            }

            // Turmauswahl
            if (sim.onPlot != null && sim.onPlot.level == 0 && sim.UnlockedTowerCount() > 1)
            {
                var kinds = new List<TowerDef>();
                foreach (var t in Content.Towers.Values) if (sim.bossesBeaten >= t.unlockBoss) kinds.Add(t);
                float pw = Mathf.Min(W * .92f, S(460)), g = S(6), bw = (pw - g * (kinds.Count - 1)) / kinds.Count, px = (W - pw) / 2, py = H - S(112) - S(46);
                for (int i = 0; i < kinds.Count; i++)
                {
                    var r = new Rect(px + i * (bw + g), py, bw, S(46));
                    uiRects.Add(r);
                    bool can = sim.coins >= sim.onPlot.Cost;
                    var old = GUI.color; if (!can) GUI.color = A(old, .5f);
                    Box(r, new Color(18 / 255f, 22 / 255f, 26 / 255f, .9f), Line, 10);
                    Text(new Rect(r.x, r.y + S(6), r.width, S(16)), sim.onPlot.Cost + " Münzen", Bold, 12, Gold, TextAnchor.MiddleCenter);
                    Text(new Rect(r.x, r.y + S(22), r.width, S(16)), kinds[i].name + " (" + (i + 1) + ")", Semi, 12, Ink, TextAnchor.MiddleCenter);
                    GUI.color = old;
                    if (Click(r, live && can)) sim.BuildKind(kinds[i].id);
                }
            }

            // Schwebende Texte
            foreach (var pp in popups)
            {
                var sp = cam.WorldToScreenPoint(pp.pos + Vector3.up * pp.t * .8f);
                if (sp.z < 0) continue;
                var old = GUI.color; GUI.color = new Color(1, 1, 1, 1 - pp.t / 1.2f);
                Text(new Rect(sp.x - S(80), H - sp.y - S(12), S(160), S(24)), pp.text, Bold, 14, pp.col, TextAnchor.MiddleCenter, false, .7f);
                GUI.color = old;
            }

            // Joystick
            if (joyActive && !joyOnUi && screen == Screen.Run && !paused && Event.current.type == EventType.Repaint)
            {
                float rad = S(55);
                var o = new Vector2(joyOrigin.x, H - joyOrigin.y);
                var d = new Vector2(joyPos.x - joyOrigin.x, -(joyPos.y - joyOrigin.y));
                if (d.magnitude > JoyRadius) d = d.normalized * JoyRadius;
                d *= rad / JoyRadius;
                Box(new Rect(o.x - rad, o.y - rad, rad * 2, rad * 2), Clear, new Color(236 / 255f, 230 / 255f, 220 / 255f, .35f), 999, 2);
                GUI.DrawTexture(new Rect(o.x + d.x - S(22), o.y + d.y - S(22), S(44), S(44)), Disc(new Color(1, 138 / 255f, 61 / 255f, .6f)));
            }

            if (bannerT > 0 && !string.IsNullOrEmpty(banner)) BannerGui();
            clip = All;
        }

        void BannerGui()
        {
            var old = GUI.color; GUI.color = new Color(1, 1, 1, Mathf.Clamp01(bannerT / .4f));
            float y = H * .22f;
            Text(new Rect(S(16), y, W - S(32), S(52)), banner, Display, 44, EmberC, TextAnchor.MiddleCenter, false, .6f);
            if (!string.IsNullOrEmpty(bannerSub)) Text(new Rect(S(16), y + S(52), W - S(32), S(20)), bannerSub, Semi, 15, Ink, TextAnchor.MiddleCenter, false, .8f);
            GUI.color = old;
        }

        // ================= Pause und Ergebnis =================
        Rect CardArea(float contentH)
        {
            float w = Mathf.Min(S(440), W - S(32));
            return new Rect((W - w) / 2, Mathf.Max(S(24), (H - contentH) / 2), w, contentH);
        }

        void PauseGui()
        {
            Fill(new Rect(0, 0, W, H), new Color(10 / 255f, 12 / 255f, 15 / 255f, .88f));
            float h = S(41 + 14 + 48 + 14 + 30 + 14 + 48);
            var r = CardArea(h); float y = r.y;
            Text(new Rect(r.x, y, r.width, S(41)), "Pause", Display, 34, EmberC, TextAnchor.MiddleCenter); y += S(55);
            if (BigBtn(new Rect(r.x, y, r.width, S(48)), "Weiter")) paused = false;
            y += S(62);
            if (Synth.I != null)
            {
                string m = "Musik: " + (Synth.I.musicOn ? "an" : "aus"), e = "Effekte: " + (Synth.I.sfxOn ? "an" : "aus");
                float w1 = SmallW("Musik: aus"), w2 = SmallW("Effekte: aus"), x0 = r.center.x - (w1 + w2 + S(8)) / 2;
                if (SmallBtn(new Rect(x0, y, w1, S(30)), m, Synth.I.musicOn)) Synth.I.SetMusic(!Synth.I.musicOn);
                if (SmallBtn(new Rect(x0 + w1 + S(8), y, w2, S(30)), e, Synth.I.sfxOn)) Synth.I.SetSfx(!Synth.I.sfxOn);
            }
            y += S(44);
            if (BigBtn(new Rect(r.x, y, r.width, S(48)), "Lauf aufgeben", true)) { paused = false; quitRun = true; sim.over = true; }
        }

        void EndGui()
        {
            Fill(new Rect(0, 0, W, H), new Color(10 / 255f, 12 / 255f, 15 / 255f, .88f));
            var res = lastResult ?? new Profile.RunResult();
            string title, note;
            int sk = res.sp;
            if (sim.huntWon)
            {
                title = "Jagd erfolgreich";
                note = Content.Bosses[sim.huntBoss - 1] + " auf Stufe " + sim.tier + " besiegt. " + (sim.tier < 10 ? "Stufe " + (sim.tier + 1) + " ist jetzt offen. " : "") + "+60 Pass-Erfahrung.";
                sk = 0;
            }
            else if (sim.mode == RunMode.Hunt)
            {
                title = quitRun ? "Jagd abgebrochen" : "Jagd gescheitert";
                note = Content.Bosses[sim.huntBoss - 1] + " auf Stufe " + sim.tier + " war zu stark. Keine Beute.";
            }
            else if (sim.mode == RunMode.Storm)
            {
                var S0 = profile.storm;
                title = sim.timeUp ? "Zeit abgelaufen" : quitRun ? "Sturm abgebrochen" : "Die Bastion ist gefallen";
                note = (res.weekRecord ? "Neuer Wochenrekord! " : "") + "Ember-Sturm: " + sim.cleared + " Wellen, " + sim.bossKills + " Bosse. Wochenbestwert: " + S0.wBest + " Wellen.";
            }
            else
            {
                title = quitRun ? "Lauf aufgegeben" : "Die Bastion ist gefallen";
                int next = sim.cleared / 10 + 1;
                note = sim.wave % 10 == 0 && !quitRun
                    ? Content.Bosses[(sim.wave / 10 - 1) % Content.Bosses.Length] + " war zu stark. Mit Upgrades schaffst du ihn."
                    : "Nächster Nebelfürst: " + Content.Bosses[(next - 1) % Content.Bosses.Length] + " bei Welle " + next * 10 + ".";
                note += " +" + res.passXp + " Pass-Erfahrung.";
            }
            float cw = Mathf.Min(S(440), W - S(32));
            float th = TextH(title, Display, 34, cw), nh = TextH(note, Semi, 15, cw);
            bool lootBox = sim.huntWon;
            float lootH = 0;
            if (lootBox)
            {
                if (res.loot != null) lootH = ItemCardHeight(cw, res.loot, 0, 0);
                else lootH = TextH("Kein Drop. Der Nebelfürst hat diesmal nichts fallen lassen.", Semi, 13, cw);
            }
            float h = th + S(14) + S(60) + S(14) + nh + S(14) + (lootBox ? lootH + S(14) : 0) + S(48) + S(14) + S(48);
            var r = CardArea(h); float y = r.y;
            Text(new Rect(r.x, y, r.width, th), title, Display, 34, EmberC, TextAnchor.MiddleCenter, true); y += th + S(14);
            Facts(r.x, ref y, r.width, (sim.cleared.ToString(), "Wellen", Gold), ("+" + res.embers, "Embers", EmberC), ("+" + sk, "Skillpunkte", Mint));
            Text(new Rect(r.x, y, r.width, nh), note, Semi, 15, Muted, TextAnchor.UpperCenter, true); y += nh + S(14);
            if (lootBox)
            {
                if (res.loot != null) ItemCard(r.x, ref y, r.width, res.loot, null);
                else Para(r.x, ref y, r.width, "Kein Drop. Der Nebelfürst hat diesmal nichts fallen lassen.", Semi, 13, Muted);
                y += S(14);
            }
            string again = sim.huntWon ? "Nochmal jagen" : sim.mode == RunMode.Normal ? "Upgrades kaufen" : "Nochmal";
            if (BigBtn(new Rect(r.x, y, r.width, S(48)), again))
            {
                var md = sim.mode; int hb = sim.huntBoss, ht = sim.tier;
                if (md == RunMode.Normal) { EnterMenu(); OpenTab(Tab.Hero, true); }
                else StartRun(md, hb, ht);
                return;
            }
            y += S(62);
            if (BigBtn(new Rect(r.x, y, r.width, S(48)), "Zum Menü", true)) EnterMenu();
        }
    }
}
