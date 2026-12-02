using System.Collections.Generic;
using Emberwatch.Sim;
using UnityEngine;

namespace Emberwatch.Game
{
    /// <summary>Menü, Anzeige im Lauf und Ergebnis. Platzhalter mit OnGUI, wird später durch eine richtige Oberfläche ersetzt.</summary>
    public partial class GameView
    {
        enum Panel { None, Upgrades, Skills }
        Panel panel = Panel.None;
        string viewHero = "waechterin";
        bool paused;
        Vector2 panelScroll;
        readonly List<Rect> uiRects = new List<Rect>(); // Bereiche mit Knöpfen, dort startet kein Joystick

        GUIStyle sTitle, sBig, sText, sSmall, sButton, sBox;
        float u;

        void Styles()
        {
            u = Mathf.Max(1f, UnityEngine.Screen.height / 900f);
            if (sTitle == null)
            {
                sTitle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
                sTitle.normal.textColor = new Color(1f, .54f, .24f);
                sBig = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
                sText = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, wordWrap = true };
                sSmall = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
                sSmall.normal.textColor = new Color(.75f, .78f, .82f);
                sButton = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold, wordWrap = true };
                sBox = new GUIStyle(GUI.skin.box);
            }
            sTitle.fontSize = R(30); sBig.fontSize = R(24); sText.fontSize = R(15); sSmall.fontSize = R(13); sButton.fontSize = R(15);
        }

        int R(float v) => Mathf.RoundToInt(v * u);
        float W => UnityEngine.Screen.width;
        float H => UnityEngine.Screen.height;

        bool Btn(Rect r, string text, bool enabled = true)
        {
            uiRects.Add(r);
            bool was = GUI.enabled; GUI.enabled = enabled;
            bool hit = GUI.Button(r, text, sButton);
            GUI.enabled = was;
            return hit;
        }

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
            GUI.Label(new Rect(R(16), R(10), R(300), R(44)), "Emberwatch", sTitle);
            GUI.Label(new Rect(W - R(250), R(12), R(234), R(24)), $"Embers  {profile.embers}", sText);
            GUI.Label(new Rect(W - R(250), R(36), R(234), R(24)), $"Skillpunkte  {profile.SpFree} frei", sText);
            GUI.Label(new Rect(W - R(250), R(60), R(234), R(24)), $"Bestwert  Welle {profile.best} · Bosse {Mathf.Min(profile.bossesBeaten, 10)}/10", sText);

            if (panel != Panel.None) { PanelGui(); return; }

            var heroes = Content.Heroes;
            int idx = System.Array.FindIndex(heroes, h => h.id == viewHero);
            var hd = heroes[idx];
            bool locked = !profile.HeroUnlocked(hd.id);
            if (Btn(new Rect(R(16), H * .45f, R(56), R(56)), "‹")) { viewHero = heroes[(idx + heroes.Length - 1) % heroes.Length].id; SelectView(); }
            if (Btn(new Rect(W - R(72), H * .45f, R(56), R(56)), "›")) { viewHero = heroes[(idx + 1) % heroes.Length].id; SelectView(); }
            GUI.Label(new Rect(0, H * .66f, W, R(36)), hd.name, sBig);
            GUI.Label(new Rect(0, H * .66f + R(34), W, R(22)), locked ? $"Freischalten: Nebelfürst {hd.unlockBoss} besiegen" : hd.role, sSmall);

            float by = H - R(96), bw = R(130), bh = R(64);
            if (Btn(new Rect(R(16), by, bw, bh), "Upgrades")) panel = Panel.Upgrades;
            if (Btn(new Rect(R(16) + bw + R(10), by, bw, bh), "Skills")) panel = Panel.Skills;
            if (Btn(new Rect(W - R(176), by - R(12), R(160), bh + R(24)), locked ? "Gesperrt" : "Spielen", !locked)) StartRun();
        }

        void SelectView()
        {
            ShowStageHero(viewHero);
            if (profile.HeroUnlocked(viewHero)) { profile.hero = viewHero; SaveSystem.Save(profile); }
        }

        void PanelGui()
        {
            var area = new Rect(R(16), R(96), W - R(32), H - R(200));
            GUI.Box(area, GUIContent.none, sBox);
            uiRects.Add(area);
            GUILayout.BeginArea(new Rect(area.x + R(10), area.y + R(10), area.width - R(20), area.height - R(20)));
            panelScroll = GUILayout.BeginScrollView(panelScroll);
            if (panel == Panel.Upgrades) UpgradesGui(); else SkillsGui();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            if (Btn(new Rect(R(16), H - R(92), R(160), R(60)), "Zurück")) panel = Panel.None;
        }

        void UpgradesGui()
        {
            GUILayout.Label("Dauerhafte Upgrades (bezahlt mit Embers)", sBig);
            for (int i = 0; i < 5; i++)
            {
                int lvl = profile.UpgradeLevel(i), max = Profile.UpgradeMax[i];
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{Profile.UpgradeNames[i]}  {lvl}/{max}\n{Profile.UpgradeInfo[i]}", sText, GUILayout.Height(R(56)));
                bool can = lvl < max && profile.embers >= profile.UpgradeCost(i);
                GUI.enabled = can;
                if (GUILayout.Button(lvl >= max ? "Max" : $"{profile.UpgradeCost(i)} Embers", sButton, GUILayout.Width(R(140)), GUILayout.Height(R(52)))) { profile.BuyUpgrade(i); SaveSystem.Save(profile); }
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
            GUILayout.Label($"Skills von {hd.name} · {profile.SpFree} Skillpunkte frei", sBig);
            GUILayout.Label("Skillpunkte gelten für alle Helden gemeinsam. Zwei Skills kannst du mitnehmen.", sSmall);
            foreach (var s in SkillBook.ForHero(hd.id))
            {
                bool open = profile.SkillUnlocked(s.id);
                GUILayout.Space(R(8));
                GUILayout.Label($"{s.name}  ·  {s.cd:0} s Abklingzeit" + (open ? "" : $"  ·  frei ab Nebelfürst {s.unlockBoss}"), sText);
                GUILayout.Label(s.info, sSmall);
                if (!open) continue;
                GUILayout.BeginHorizontal();
                bool in1 = lo.slot1 == s.id, in2 = lo.slot2 == s.id;
                if (GUILayout.Button(in1 ? "✓ Platz 1" : "Platz 1", sButton, GUILayout.Height(R(40)))) { if (in2) lo.slot2 = lo.slot1; lo.slot1 = s.id; SaveSystem.Save(profile); }
                if (GUILayout.Button(in2 ? "✓ Platz 2" : "Platz 2", sButton, GUILayout.Height(R(40)))) { if (in1) lo.slot1 = lo.slot2; lo.slot2 = s.id; SaveSystem.Save(profile); }
                GUILayout.EndHorizontal();
                int n = profile.Nodes(s.id);
                for (int k = 0; k < s.nodes.Length; k++)
                {
                    GUILayout.BeginHorizontal();
                    string mark = k < n ? "✓" : "·";
                    GUILayout.Label($"{mark} {s.nodes[k]}", sText, GUILayout.Height(R(30)));
                    if (k == n)
                    {
                        GUI.enabled = profile.CanBuyNode(s.id);
                        if (GUILayout.Button($"{SkillBook.NodeCost[k]} SP", sButton, GUILayout.Width(R(90)), GUILayout.Height(R(30)))) { profile.BuyNode(s.id); SaveSystem.Save(profile); }
                        GUI.enabled = true;
                    }
                    GUILayout.EndHorizontal();
                }
            }
        }

        // ---------- Lauf ----------
        void RunGui()
        {
            if (sim == null) return;
            GUI.Label(new Rect(R(12), R(8), W - R(24), R(26)),
                $"Welle {sim.wave}    Bastion {sim.lives}    Münzen {sim.coins}    Skillpunkte +{sim.spRun}", sText);
            if (screen == Screen.Run && Btn(new Rect(W - R(100), R(8), R(88), R(36)), paused ? "Weiter" : "Pause")) paused = !paused;

            foreach (var pl in sim.plots)
            {
                if (pl.level >= Balance.TowerMaxLevel) continue;
                Vector3 sp = cam.WorldToScreenPoint(ToWorld(pl.pos, .9f + .12f * pl.level));
                if (sp.z < 0) continue;
                GUI.Label(new Rect(sp.x - R(40), H - sp.y - R(12), R(80), R(24)), (pl.level == 0 ? "" : "↑") + pl.Cost, sSmall);
                if (pl.hold > 0) GUI.Box(new Rect(sp.x - R(20), H - sp.y + R(12), R(40) * pl.hold, R(5)), GUIContent.none);
            }

            foreach (var e in sim.enemies)
            {
                if (e.boss == 0) continue;
                float w = W - R(40);
                GUI.Box(new Rect(R(20), R(44), w, R(18)), GUIContent.none);
                GUI.Box(new Rect(R(20), R(44), w * Mathf.Clamp01(e.hp / e.max), R(18)), e.name + (e.heads > 0 ? $" · {e.heads} Köpfe" : ""));
                break;
            }

            // Skill-Knöpfe unten rechts
            for (int i = 0; i < 2; i++)
            {
                var id = sim.slots[i];
                if (id == null) continue;
                var s = SkillBook.Get(id);
                float left = sim.CdLeft(id);
                var r = new Rect(W - R(120) - i * R(112), H - R(124), R(104), R(104));
                string label = s.name + "\n" + (left > 0 ? $"{left:0} s" : (i == 0 ? "Leertaste" : "Q / E"));
                if (Btn(r, label, left <= 0 && screen == Screen.Run)) sim.UseSkill(i);
            }

            if (sim.onPlot != null && sim.onPlot.level == 0 && sim.UnlockedTowerCount() > 1)
            {
                float x = R(16);
                foreach (var t in Content.Towers.Values)
                {
                    if (sim.bossesBeaten < t.unlockBoss) continue;
                    if (Btn(new Rect(x, H - R(190), R(110), R(48)), $"{t.name}\n{sim.onPlot.Cost}", sim.coins >= sim.onPlot.Cost)) sim.BuildKind(t.id);
                    x += R(116);
                }
            }

            if (bannerT > 0 && !string.IsNullOrEmpty(banner))
                GUI.Label(new Rect(0, H * .28f, W, R(60)), banner, sBig);

            if (paused && screen == Screen.Run)
            {
                GUI.Label(new Rect(0, H * .4f, W, R(40)), "Pause", sBig);
                if (Btn(new Rect(W / 2 - R(110), H * .48f, R(220), R(52)), "Lauf aufgeben")) { paused = false; sim.over = true; }
            }
        }

        void EndGui()
        {
            var r = new Rect(W / 2 - R(170), H * .36f, R(340), R(230));
            GUI.Box(r, GUIContent.none, sBox);
            GUI.Label(new Rect(r.x, r.y + R(10), r.width, R(40)), "Die Bastion ist gefallen", sBig);
            GUI.Label(new Rect(r.x, r.y + R(56), r.width, R(80)),
                $"{sim.cleared} Wellen geschafft · {sim.bossKills} Bosse\n+{lastEarned} Embers · +{sim.spRun} Skillpunkte", sText);
            if (Btn(new Rect(r.x + R(20), r.y + R(150), r.width - R(40), R(56)), "Zum Menü")) EnterMenu();
        }
    }
}
