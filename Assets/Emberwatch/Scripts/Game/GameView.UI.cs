using System.Collections.Generic;
using Emberwatch.Sim;
using UnityEngine;

namespace Emberwatch.Game
{
    /// <summary>Menü, Anzeige im Lauf und Ergebnis. Gezeichnet mit OnGUI, aber im Stil des Browser-Prototyps (abgerundet, Glut-Farben).</summary>
    public partial class GameView
    {
        enum Panel { None, Upgrades, Skills }
        Panel panel = Panel.None;
        string viewHero = "waechterin";
        bool paused;
        Vector2 panelScroll;
        readonly List<Rect> uiRects = new List<Rect>(); // Bereiche mit Knöpfen, dort startet kein Joystick

        GUIStyle sTitle, sBig, sText, sSmall, sGold, sButton, sPrimary, sRound, sBox, sChip, sPlate, sCost, sCostDim;
        Texture2D texTrack, texBoss, texCd, texJoyBase, texJoyKnob, texWhite;
        float u;

        static readonly Color Ember = Kit.C(0xff8a3d), TextCol = Kit.C(0xece6dc), Muted = Kit.C(0x9aa3ad), Gold = Kit.C(0xf2c14e), Mint = Kit.C(0x6fe0d0);

        /// <summary>Abgerundetes Rechteck als Textur (für 9-Slice-Stile), optional mit Verlauf und Rand.</summary>
        static Texture2D RoundTex(Color top, Color bottom, Color border, int radius, int size = 48, float borderW = 1.5f)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = size / 2f;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float qx = Mathf.Abs(x + .5f - half) - (half - radius), qy = Mathf.Abs(y + .5f - half) - (half - radius);
                    float d = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
                    var fill = Color.Lerp(bottom, top, y / (size - 1f));
                    var c = d > -borderW ? Color.Lerp(fill, border, border.a) : fill;
                    c.a = (d > -borderW ? Mathf.Max(fill.a, border.a) : fill.a) * Mathf.Clamp01(.5f - d);
                    px[y * size + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        static Texture2D Solid(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }

        static GUIStyle Box9(Texture2D normal, int radius, Texture2D hover = null, Texture2D active = null)
        {
            var s = new GUIStyle { richText = true, border = new RectOffset(radius + 2, radius + 2, radius + 2, radius + 2), alignment = TextAnchor.MiddleCenter, wordWrap = true, fontStyle = FontStyle.Bold };
            s.normal.background = normal; s.normal.textColor = TextCol;
            s.hover.background = hover ?? normal; s.hover.textColor = Color.white;
            s.active.background = active ?? hover ?? normal; s.active.textColor = Color.white;
            s.focused.background = normal; s.focused.textColor = TextCol;
            return s;
        }

        void Styles()
        {
            u = Mathf.Max(1f, Mathf.Min(UnityEngine.Screen.height / 900f, UnityEngine.Screen.width / 520f));
            if (sTitle == null)
            {
                var line = Kit.C(0x3a4450);
                sButton = Box9(RoundTex(Kit.C(0x2a3440), Kit.C(0x1a2027), line, 10), 10,
                               RoundTex(Kit.C(0x34404d), Kit.C(0x222a33), Kit.C(0x5a6a78), 10),
                               RoundTex(Kit.C(0x3a2a1e), Kit.C(0x221812), Ember, 10));
                sPrimary = Box9(RoundTex(Kit.C(0xffb36b), Kit.C(0xc4511c), Kit.C(0xffd2a0), 14), 14,
                                RoundTex(Kit.C(0xffc489), Kit.C(0xd85e24), Kit.C(0xffe2c0), 14),
                                RoundTex(Kit.C(0xe0773a), Kit.C(0x9a3a14), Kit.C(0xffd2a0), 14));
                sPrimary.normal.textColor = sPrimary.hover.textColor = sPrimary.active.textColor = Kit.C(0x1a0f08);
                sRound = Box9(RoundTex(Kit.C(0x6b5338), Kit.C(0x2a1e14), Kit.C(0x8a6238), 23), 23,
                              RoundTex(Kit.C(0x7d6342), Kit.C(0x33251a), Kit.C(0xb08048), 23));
                sRound.normal.textColor = Kit.C(0xffd27a);
                sBox = Box9(RoundTex(new Color(.075f, .09f, .11f, .95f), new Color(.075f, .09f, .11f, .95f), new Color(.17f, .19f, .22f, 1), 16), 16);
                sChip = Box9(RoundTex(new Color(.055f, .067f, .082f, .85f), new Color(.055f, .067f, .082f, .85f), new Color(.17f, .19f, .22f, 1), 20), 20);
                sChip.fontStyle = FontStyle.Bold;
                sPlate = Box9(RoundTex(Kit.C(0x3a2a1e), new Color(.13f, .09f, .07f, .9f), Kit.C(0x6b4a2e), 8), 8);
                sPlate.normal.textColor = Ember;
                sCost = Box9(RoundTex(new Color(.047f, .059f, .07f, .75f), new Color(.047f, .059f, .07f, .75f), new Color(0, 0, 0, 0), 12), 12);
                sCost.normal.textColor = Gold;
                sCostDim = new GUIStyle(sCost); sCostDim.normal.textColor = Muted;

                sTitle = new GUIStyle { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                sTitle.normal.textColor = Ember;
                sBig = new GUIStyle { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
                sBig.normal.textColor = TextCol;
                sText = new GUIStyle { alignment = TextAnchor.MiddleLeft, wordWrap = true, richText = true };
                sText.normal.textColor = TextCol;
                sSmall = new GUIStyle { alignment = TextAnchor.MiddleCenter, wordWrap = true, richText = true };
                sSmall.normal.textColor = Muted;
                sGold = new GUIStyle(sSmall) { fontStyle = FontStyle.Bold };
                sGold.normal.textColor = Gold;

                texTrack = RoundTex(new Color(.04f, .05f, .06f, .85f), new Color(.04f, .05f, .06f, .85f), new Color(.17f, .19f, .22f, 1), 6, 24);
                texBoss = RoundTex(Kit.C(0xe86a90), Kit.C(0xb0385e), new Color(0, 0, 0, 0), 6, 24);
                texCd = Solid(new Color(0, 0, 0, .6f));
                texWhite = Solid(Color.white);
                texJoyBase = RoundTex(new Color(1, 1, 1, .08f), new Color(1, 1, 1, .08f), new Color(1, 1, 1, .25f), 31, 64, 2);
                texJoyKnob = RoundTex(new Color(1f, .54f, .24f, .7f), new Color(1f, .54f, .24f, .55f), new Color(1f, .7f, .45f, .8f), 31, 64, 2);
            }
            sTitle.fontSize = R(30); sBig.fontSize = R(24); sText.fontSize = R(15); sSmall.fontSize = R(13); sGold.fontSize = R(14);
            sButton.fontSize = R(15); sPrimary.fontSize = R(20); sRound.fontSize = R(24); sChip.fontSize = R(14); sPlate.fontSize = R(26);
            sCost.fontSize = sCostDim.fontSize = R(14);
            var pad = new RectOffset(R(10), R(10), R(6), R(6));
            sButton.padding = sPrimary.padding = sChip.padding = pad;
        }

        int R(float v) => Mathf.RoundToInt(v * u);
        float W => UnityEngine.Screen.width;
        float H => UnityEngine.Screen.height;

        bool Btn(Rect r, string text, bool enabled = true, GUIStyle style = null)
        {
            uiRects.Add(r);
            bool was = GUI.enabled; GUI.enabled = enabled;
            var col = GUI.color;
            if (!enabled) GUI.color = new Color(1, 1, 1, .45f);
            bool hit = GUI.Button(r, text, style ?? sButton);
            if (hit) Sfx.Ui();
            GUI.color = col;
            GUI.enabled = was;
            return hit;
        }

        void Chip(Rect r, string text) => GUI.Label(r, text, sChip);

        bool PointerOnUi(Vector2 screenPos)
        {
            var p = new Vector2(screenPos.x, H - screenPos.y); // GUI-Koordinaten zählen von oben
            foreach (var r in uiRects) if (r.Contains(p)) return true;
            return false;
        }

        void OnGUI()
        {
            if (profile == null) return;
            Styles();
            if (Event.current.type == EventType.Layout) uiRects.Clear();
            switch (screen)
            {
                case Screen.Menu: MenuGui(); break;
                case Screen.Run: RunGui(); break;
                case Screen.RunEnd: RunGui(); EndGui(); break;
            }
        }

        // ---------- Menü ----------
        void MenuGui()
        {
            GUI.Label(new Rect(W / 2 - R(130), R(18), R(260), R(52)), "Emberwatch", sPlate);
            Chip(new Rect(W - R(186), R(84), R(170), R(32)), $"<color=#ff8a3d>●</color> {profile.embers} Embers");
            Chip(new Rect(W - R(186), R(120), R(170), R(32)), $"{profile.SpFree} Skillpunkte");
            Chip(new Rect(R(16), R(84), R(210), R(32)), $"Bestwert: Welle {profile.best}");
            Chip(new Rect(R(16), R(120), R(210), R(32)), $"Nebelfürsten: {Mathf.Min(profile.bossesBeaten, 10)} / 10");

            SoundButtons(R(16), R(160));
            if (panel != Panel.None) { PanelGui(); return; }

            var heroes = Content.Heroes;
            int idx = System.Array.FindIndex(heroes, h => h.id == viewHero);
            var hd = heroes[idx];
            bool owned = profile.HeroUnlocked(hd.id);
            if (Btn(new Rect(R(14), H * .42f, R(50), R(50)), "‹", true, sRound)) { viewHero = heroes[(idx + heroes.Length - 1) % heroes.Length].id; SelectView(); }
            if (Btn(new Rect(W - R(64), H * .42f, R(50), R(50)), "›", true, sRound)) { viewHero = heroes[(idx + 1) % heroes.Length].id; SelectView(); }

            float ny = H - R(250);
            GUI.Label(new Rect(0, ny, W, R(34)), hd.name, sBig);
            GUI.Label(new Rect(0, ny + R(32), W, R(22)), hd.role, sSmall);
            if (!owned) GUI.Label(new Rect(W / 2 - R(90), ny + R(58), R(180), R(26)), $"Preis: {hd.price} Embers", sGold);
            // Punkte: welcher Held von wie vielen
            float dw = R(14), dx = W / 2 - heroes.Length * dw / 2;
            for (int i = 0; i < heroes.Length; i++)
            {
                var c = GUI.color;
                GUI.color = i == idx ? Ember : new Color(1, 1, 1, profile.HeroUnlocked(heroes[i].id) ? .45f : .18f);
                GUI.DrawTexture(new Rect(dx + i * dw + R(3), ny + R(90), R(8), R(8)), texJoyKnob);
                GUI.color = c;
            }

            float by = H - R(116), bh = R(84);
            if (Btn(new Rect(R(16), by, R(110), bh), "Upgrades")) panel = Panel.Upgrades;
            if (Btn(new Rect(R(134), by, R(110), bh), "Skills")) panel = Panel.Skills;
            var playRect = new Rect(W - R(196), by - R(10), R(180), bh + R(10));
            if (owned)
            {
                if (Btn(playRect, "Spielen", true, sPrimary)) StartRun();
            }
            else
            {
                bool can = profile.CanBuyHero(hd.id);
                if (Btn(playRect, $"Kaufen\n{hd.price} Embers", can, sPrimary))
                {
                    if (profile.BuyHero(hd.id)) { profile.hero = hd.id; SaveSystem.Save(profile); Banner(hd.name + " gehört jetzt dir"); }
                }
                if (!can) GUI.Label(new Rect(playRect.x - R(40), playRect.y - R(28), playRect.width + R(40), R(24)), $"Dir fehlen {hd.price - profile.embers} Embers", sSmall);
            }
            if (bannerT > 0 && !string.IsNullOrEmpty(banner)) { GUI.Label(new Rect(0, R(170), W, R(40)), banner, sBig); }
        }

        /// <summary>Zwei Schalter: Musik und Effekte getrennt an und aus (wird gespeichert).</summary>
        void SoundButtons(float x, float y, float w = -1)
        {
            var syn = Synth.I;
            if (syn == null) return;
            if (w < 0) w = R(103);
            if (Btn(new Rect(x, y, w, R(36)), "Musik: " + (syn.musicOn ? "an" : "aus"))) syn.SetMusic(!syn.musicOn);
            if (Btn(new Rect(x + w + R(6), y, w, R(36)), "Effekte: " + (syn.sfxOn ? "an" : "aus"))) syn.SetSfx(!syn.sfxOn);
        }

        void SelectView()
        {
            ShowStageHero(viewHero);
            if (profile.HeroUnlocked(viewHero)) { profile.hero = viewHero; SaveSystem.Save(profile); }
        }

        void PanelGui()
        {
            var area = new Rect(R(16), R(206), W - R(32), H - R(312));
            GUI.Box(area, GUIContent.none, sBox);
            uiRects.Add(area);
            GUILayout.BeginArea(new Rect(area.x + R(14), area.y + R(12), area.width - R(28), area.height - R(24)));
            panelScroll = GUILayout.BeginScrollView(panelScroll, GUIStyle.none, GUIStyle.none);
            if (panel == Panel.Upgrades) UpgradesGui(); else SkillsGui();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            if (Btn(new Rect(R(16), H - R(92), R(160), R(60)), "Zurück")) panel = Panel.None;
        }

        void UpgradesGui()
        {
            GUILayout.Label("Dauerhafte Upgrades", sBig);
            GUILayout.Label("Bezahlt mit Embers, die du in jedem Lauf verdienst.", sSmall);
            GUILayout.Space(R(8));
            for (int i = 0; i < 5; i++)
            {
                int lvl = profile.UpgradeLevel(i), max = Profile.UpgradeMax[i];
                GUILayout.BeginHorizontal(sChip);
                GUILayout.Label($"<b>{Profile.UpgradeNames[i]}</b>  <color=#9aa3ad>{lvl}/{max}</color>\n<size={R(12)}><color=#9aa3ad>{Profile.UpgradeInfo[i]}</color></size>", sText, GUILayout.Height(R(58)));
                bool can = lvl < max && profile.embers >= profile.UpgradeCost(i);
                GUI.enabled = can;
                var col = GUI.color; if (!can) GUI.color = new Color(1, 1, 1, .45f);
                if (GUILayout.Button(lvl >= max ? "Max" : $"{profile.UpgradeCost(i)} Embers", sPrimary, GUILayout.Width(R(130)), GUILayout.Height(R(50)))) { profile.BuyUpgrade(i); SaveSystem.Save(profile); }
                GUI.color = col;
                GUI.enabled = true;
                GUILayout.EndHorizontal();
                GUILayout.Space(R(6));
            }
            GUILayout.Label($"Machtstufe: {profile.levels.Total}", sSmall);
        }

        void SkillsGui()
        {
            var hd = Content.Hero(profile.hero);
            var lo = profile.LoadoutFor(hd.id);
            GUILayout.Label($"Skills von {hd.name}", sBig);
            GUILayout.Label($"{profile.SpFree} Skillpunkte frei · gelten für alle Helden · zwei Skills kannst du mitnehmen", sSmall);
            foreach (var s in SkillBook.ForHero(hd.id))
            {
                bool open = profile.SkillUnlocked(s.id);
                GUILayout.Space(R(8));
                GUILayout.BeginVertical(sChip);
                GUILayout.Label($"<b>{s.name}</b>  <color=#9aa3ad>· {s.cd:0} s Abklingzeit</color>" + (open ? "" : $"  <color=#e8a0a0>· frei ab Nebelfürst {s.unlockBoss}</color>"), sText);
                GUILayout.Label(s.info, sSmall);
                if (open)
                {
                    GUILayout.BeginHorizontal();
                    bool in1 = lo.slot1 == s.id, in2 = lo.slot2 == s.id;
                    if (GUILayout.Button(in1 ? "✓ Platz 1" : "Platz 1", in1 ? sPrimary : sButton, GUILayout.Height(R(38)))) { if (in2) lo.slot2 = lo.slot1; lo.slot1 = s.id; SaveSystem.Save(profile); }
                    if (GUILayout.Button(in2 ? "✓ Platz 2" : "Platz 2", in2 ? sPrimary : sButton, GUILayout.Height(R(38)))) { if (in1) lo.slot1 = lo.slot2; lo.slot2 = s.id; SaveSystem.Save(profile); }
                    GUILayout.EndHorizontal();
                    int n = profile.Nodes(s.id);
                    for (int k = 0; k < s.nodes.Length; k++)
                    {
                        GUILayout.BeginHorizontal();
                        string mark = k < n ? "<color=#6fe0d0>✓</color>" : "<color=#9aa3ad>·</color>";
                        GUILayout.Label($"{mark} {s.nodes[k]}", sText, GUILayout.Height(R(30)));
                        if (k == n)
                        {
                            bool can = profile.CanBuyNode(s.id);
                            GUI.enabled = can;
                            var col = GUI.color; if (!can) GUI.color = new Color(1, 1, 1, .45f);
                            if (GUILayout.Button($"{SkillBook.NodeCost[k]} SP", sButton, GUILayout.Width(R(90)), GUILayout.Height(R(30)))) { profile.BuyNode(s.id); SaveSystem.Save(profile); }
                            GUI.color = col;
                            GUI.enabled = true;
                        }
                        GUILayout.EndHorizontal();
                    }
                }
                GUILayout.EndVertical();
            }
        }

        // ---------- Lauf ----------
        void RunGui()
        {
            if (sim == null) return;
            float cx = R(12), cy = R(10), ch = R(32);
            Chip(new Rect(cx, cy, R(110), ch), $"Welle {sim.wave}"); cx += R(116);
            Chip(new Rect(cx, cy, R(120), ch), $"Bastion {sim.lives}"); cx += R(126);
            Chip(new Rect(cx, cy, R(116), ch), $"<color=#f2c14e>●</color> {sim.coins}"); cx += R(122);
            if (sim.spRun > 0) Chip(new Rect(cx, cy, R(90), ch), $"<color=#6fe0d0>+{sim.spRun} SP</color>");
            if (screen == Screen.Run && Btn(new Rect(W - R(100), cy, R(88), ch + R(4)), paused ? "Weiter" : "Pause")) paused = !paused;

            // Preise über den Bauplätzen
            foreach (var pl in sim.plots)
            {
                if (pl.level >= Balance.TowerMaxLevel) continue;
                if (pl.level == 0 && sim.onPlot == pl && sim.UnlockedTowerCount() > 1) continue;
                Vector3 sp = cam.WorldToScreenPoint(ToWorld(pl.pos, pl.level > 0 ? 1.25f + pl.level * .15f : .45f));
                if (sp.z < 0) continue;
                GUI.Label(new Rect(sp.x - R(32), H - sp.y - R(13), R(64), R(26)), (pl.level == 0 ? "" : "↑") + pl.Cost, sim.coins >= pl.Cost ? sCost : sCostDim);
            }

            // Bossbalken
            foreach (var e in sim.enemies)
            {
                if (e.boss == 0) continue;
                float w = Mathf.Min(W - R(40), R(560)), x = (W - w) / 2, y = R(52);
                string extra = e.heads > 0 ? $" · {e.heads} Köpfe" + (e.headT > 0 && e.heads < 3 ? $" · Nachwachsen in {Mathf.CeilToInt(e.headT)} s" : "") : "";
                GUI.Label(new Rect(x, y, w, R(22)), $"<b>{e.name}</b>{extra}   <color=#9aa3ad>{Mathf.CeilToInt(e.hp):N0}</color>", sSmall);
                GUI.DrawTexture(new Rect(x, y + R(22), w, R(12)), texTrack);
                float f = Mathf.Clamp01(e.hp / e.max);
                if (f > 0) GUI.DrawTexture(new Rect(x + R(1), y + R(23), (w - R(2)) * f, R(10)), texBoss);
                break;
            }

            // Skill-Knöpfe unten rechts
            for (int i = 0; i < 2; i++)
            {
                var id = sim.slots[i];
                if (id == null) continue;
                var s = SkillBook.Get(id);
                float left = sim.CdLeft(id), cd = Mathf.Max(.01f, sim.CdOf(id));
                var r = new Rect(W - R(108) - i * R(100), H - R(116), R(92), R(92));
                string key = i == 0 ? "Leertaste" : "Q / E";
                if (Btn(r, $"{s.name}\n<size={R(11)}>{(left > 0 ? Mathf.CeilToInt(left) + " s" : key)}</size>", screen == Screen.Run && left <= 0, sRound)) sim.UseSkill(i);
                if (left > 0) GUI.DrawTexture(new Rect(r.x + R(4), r.y + R(4) + (r.height - R(8)) * (1 - left / cd), r.width - R(8), (r.height - R(8)) * (left / cd)), texCd);
            }

            // Turmauswahl auf einem leeren Bauplatz
            if (sim.onPlot != null && sim.onPlot.level == 0 && sim.UnlockedTowerCount() > 1)
            {
                float x = R(16);
                foreach (var t in Content.Towers.Values)
                {
                    if (sim.bossesBeaten < t.unlockBoss) continue;
                    if (Btn(new Rect(x, H - R(190), R(112), R(56)), $"{t.name}\n<size={R(12)}>{sim.onPlot.Cost} Münzen</size>", sim.coins >= sim.onPlot.Cost)) sim.BuildKind(t.id);
                    x += R(118);
                }
            }

            // Schwebende Texte (+1 Skillpunkt)
            foreach (var pp in popups)
            {
                var sp = cam.WorldToScreenPoint(pp.pos + Vector3.up * pp.t * .8f);
                if (sp.z < 0) continue;
                var c = GUI.color; GUI.color = new Color(1, 1, 1, 1 - pp.t / 1.2f);
                var st = new GUIStyle(sGold); st.normal.textColor = pp.col;
                GUI.Label(new Rect(sp.x - R(80), H - sp.y - R(12), R(160), R(24)), pp.text, st);
                GUI.color = c;
            }

            // Joystick
            if (joyActive && !joyOnUi && screen == Screen.Run)
            {
                float rad = JoyRadius;
                var o = new Vector2(joyOrigin.x, H - joyOrigin.y);
                var d = new Vector2(joyPos.x - joyOrigin.x, -(joyPos.y - joyOrigin.y));
                if (d.magnitude > rad) d = d.normalized * rad;
                GUI.DrawTexture(new Rect(o.x - rad, o.y - rad, rad * 2, rad * 2), texJoyBase);
                GUI.DrawTexture(new Rect(o.x + d.x - rad * .4f, o.y + d.y - rad * .4f, rad * .8f, rad * .8f), texJoyKnob);
            }

            if (bannerT > 0 && !string.IsNullOrEmpty(banner))
            {
                var c = GUI.color; GUI.color = new Color(1, 1, 1, Mathf.Clamp01(bannerT / .4f));
                GUI.Label(new Rect(0, H * .26f, W, R(60)), banner, sTitle);
                GUI.color = c;
            }

            if (paused && screen == Screen.Run)
            {
                var r = new Rect(W / 2 - R(150), H * .32f, R(300), R(240));
                GUI.Box(r, GUIContent.none, sBox);
                GUI.Label(new Rect(r.x, r.y + R(14), r.width, R(40)), "Pause", sBig);
                if (Btn(new Rect(r.x + R(20), r.y + R(66), r.width - R(40), R(50)), "Weiter", true, sPrimary)) paused = false;
                if (Btn(new Rect(r.x + R(20), r.y + R(124), r.width - R(40), R(46)), "Lauf aufgeben")) { paused = false; sim.over = true; }
                SoundButtons(r.x + R(20), r.y + R(180), (r.width - R(46)) / 2);
            }
        }

        void EndGui()
        {
            var r = new Rect(W / 2 - R(170), H * .32f, R(340), R(250));
            GUI.Box(r, GUIContent.none, sBox);
            GUI.Label(new Rect(r.x, r.y + R(16), r.width, R(40)), "Die Bastion ist gefallen", sBig);
            GUI.Label(new Rect(r.x, r.y + R(62), r.width, R(26)), $"{sim.cleared} Wellen geschafft · {sim.bossKills} Bosse", sSmall);
            GUI.Label(new Rect(r.x, r.y + R(94), r.width, R(30)), $"+{lastEarned} Embers", sTitle);
            if (sim.spRun > 0) GUI.Label(new Rect(r.x, r.y + R(126), r.width, R(24)), $"<color=#6fe0d0>+{sim.spRun} Skillpunkte</color>", sSmall);
            if (Btn(new Rect(r.x + R(20), r.y + R(170), r.width - R(40), R(58)), "Zum Menü", true, sPrimary)) EnterMenu();
        }
    }
}
