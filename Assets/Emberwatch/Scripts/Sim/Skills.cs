using System.Collections.Generic;

namespace Emberwatch.Sim
{
    public class SkillDef
    {
        public string id, hero, name, info;
        public float cd;
        public int unlockBoss;
        /// <summary>Welcher Knoten die Abklingzeit senkt und um welchen Faktor.</summary>
        public int cdNode; public float cdFactor;
        public string[] nodes;
    }

    /// <summary>Die 20 Skills aus dem Prototyp, vier pro Held. Jeder hat einen Baum mit vier Knoten.</summary>
    public static class SkillBook
    {
        public static readonly int[] NodeCost = { 1, 2, 3, 5 };

        static SkillDef S(string id, string hero, int cdNode, float cdFactor, string name, float cd, int unlock, string info, params string[] nodes) =>
            new SkillDef { id = id, hero = hero, cdNode = cdNode, cdFactor = cdFactor, name = name, cd = cd, unlockBoss = unlock, info = info, nodes = nodes };

        public static readonly SkillDef[] All =
        {
            S("fire", "waechterin", 2, .8f, "Feuerwelle", 15, 0, "Feuerring um den Helden, 150 Schaden", "+30 % Schaden", "+25 % Radius", "−20 % Abklingzeit", "Hinterlässt 4 s brennenden Boden"),
            S("horn", "waechterin", 1, .85f, "Kriegshorn", 30, 1, "Türme schießen 6 s doppelt so schnell", "+2 s Dauer", "−15 % Abklingzeit", "Held schlägt doppelt so schnell", "Türme machen +50 % Schaden"),
            S("magnet", "waechterin", 1, .8f, "Ember-Magnet", 25, 2, "Zieht 4 s alle Münzen an", "+2 s Dauer", "−20 % Abklingzeit", "Münzen zählen +25 %", "Zieht auch Skillpunkte an"),
            S("ban", "waechterin", 2, .8f, "Bannkreis", 40, 3, "Hält Gegner im Kreis 3 s fest", "+1 s Dauer", "+30 % Radius", "−20 % Abklingzeit", "Gebannte Gegner erleiden +40 % Schaden"),
            S("hail", "waldlaeufer", 2, .8f, "Pfeilhagel", 18, 0, "Pfeilregen auf die nächsten Gegner, 3 s", "+30 % Schaden", "+1 s Dauer", "−20 % Abklingzeit", "Getroffene Gegner werden langsamer"),
            S("net", "waldlaeufer", 2, .8f, "Fangnetz", 25, 1, "Hält die 6 vordersten Gegner 3 s fest", "+1 s Dauer", "+3 Gegner", "−20 % Abklingzeit", "Hält auch Bosse voll fest"),
            S("eagle", "waldlaeufer", 1, .85f, "Adlerauge", 30, 2, "8 s: +50 % Reichweite, jeder Treffer kritisch", "+2 s Dauer", "−15 % Abklingzeit", "Türme +25 % Schaden", "Held schießt doppelt so schnell"),
            S("pierce", "waldlaeufer", 1, .8f, "Durchschuss", 20, 3, "Pfeil durch die ganze Reihe, 250 Schaden", "+30 % Schaden", "−20 % Abklingzeit", "+50 % Breite", "Doppelter Schaden gegen Bosse"),
            S("storm", "frostweberin", 2, .8f, "Eissturm", 20, 0, "Eisfeld 4 s, verlangsamt und macht Schaden", "+30 % Schaden", "+25 % Radius", "−20 % Abklingzeit", "+2 s Dauer"),
            S("nova", "frostweberin", 2, .8f, "Frostnova", 30, 1, "Friert alle Gegner in der Nähe 2,5 s ein", "+1 s Einfrieren", "+30 % Radius", "−20 % Abklingzeit", "Gefrorene Gegner erleiden +40 % Schaden"),
            S("wall", "frostweberin", 1, .8f, "Gletscherwand", 35, 2, "Eiswand auf dem Weg hält Gegner 5 s auf", "+2 s Dauer", "−20 % Abklingzeit", "Wand macht Frostschaden", "Hält auch Bosse auf"),
            S("soul", "frostweberin", 1, .85f, "Eisseele", 40, 3, "8 s: alle Türme verlangsamen und schießen schneller", "+2 s Dauer", "−15 % Abklingzeit", "Türme +25 % Schaden", "Held-Angriffe springen auf 2 weitere Gegner"),
            S("overload", "brann", 1, .85f, "Überladung", 30, 0, "Türme machen 6 s doppelten Schaden", "+2 s Dauer", "−15 % Abklingzeit", "Türme schießen 30 % schneller", "Held +50 % Schaden während Überladung"),
            S("turret", "brann", 2, .8f, "Geschütz", 25, 1, "Stellt 12 s ein Geschütz an deinen Platz", "+4 s Dauer", "+40 % Schaden", "−20 % Abklingzeit", "Zwei Geschütze"),
            S("quake", "brann", 2, .8f, "Hammerschlag", 18, 2, "Erdstoß: 120 Schaden und 1,5 s Betäubung", "+30 % Schaden", "+1 s Betäubung", "−20 % Abklingzeit", "+30 % Radius"),
            S("vein", "brann", 1, .8f, "Goldader", 45, 3, "Sofort Münzen, danach 8 s +50 % Münzwert", "+50 % Münzen", "−20 % Abklingzeit", "+4 s Dauer", "Gibt 1 Bastion-Leben zurück"),
            S("step", "schattentaenzerin", 1, .8f, "Schattenschritt", 10, 0, "Springt zum vordersten Gegner, 200 Schaden", "+30 % Schaden", "−20 % Abklingzeit", "Trifft alle Gegner am Ziel", "Danach 3 s doppeltes Angriffstempo"),
            S("poison", "schattentaenzerin", 2, .8f, "Giftklinge", 25, 1, "8 s: Treffer vergiften (Schaden über Zeit)", "+2 s Dauer", "+50 % Giftschaden", "−20 % Abklingzeit", "Vergiftete Gegner werden langsamer"),
            S("whirl", "schattentaenzerin", 2, .8f, "Klingenwirbel", 20, 2, "3 s Wirbel um die Heldin, trifft alle in der Nähe", "+1 s Dauer", "+30 % Radius", "−20 % Abklingzeit", "+30 % Schaden"),
            S("mark", "schattentaenzerin", 1, .8f, "Todesmal", 35, 3, "Markiert den stärksten Gegner: +50 % Schaden für 10 s", "+3 s Dauer", "−20 % Abklingzeit", "Markierung +75 % statt +50 %", "Markierung springt beim Tod weiter"),
        };

        static Dictionary<string, SkillDef> byId;
        public static SkillDef Get(string id)
        {
            if (byId == null) { byId = new Dictionary<string, SkillDef>(); foreach (var s in All) byId[s.id] = s; }
            return id != null && byId.TryGetValue(id, out var d) ? d : null;
        }

        public static List<SkillDef> ForHero(string heroId)
        {
            var l = new List<SkillDef>();
            foreach (var s in All) if (s.hero == heroId) l.Add(s);
            return l;
        }
    }
}
