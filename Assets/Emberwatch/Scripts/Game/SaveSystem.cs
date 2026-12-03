using System;
using System.IO;
using Emberwatch.Sim;
using UnityEngine;

namespace Emberwatch.Game
{
    /// <summary>Speichert den Spielstand als JSON-Datei im persönlichen Datenordner des Spiels.</summary>
    public static class SaveSystem
    {
        static string FilePath => Path.Combine(Application.persistentDataPath, "emberwatch-save.json");

        public static Profile Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var p = JsonUtility.FromJson<Profile>(File.ReadAllText(FilePath));
                    if (p != null) { p.levels ??= new Levels(); p.tree ??= new System.Collections.Generic.List<Profile.TreeEntry>(); p.loadouts ??= new System.Collections.Generic.List<Profile.Loadout>(); p.Migrate(); return p; }
                }
            }
            catch (Exception e) { Debug.LogWarning("Spielstand konnte nicht geladen werden: " + e.Message); }
            return new Profile();
        }

        public static void Save(Profile p)
        {
            try
            {
                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(p, true));
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
            }
            catch (Exception e) { Debug.LogWarning("Spielstand konnte nicht gespeichert werden: " + e.Message); }
        }

        public static void Reset() { try { if (File.Exists(FilePath)) File.Delete(FilePath); } catch { } }
    }
}
