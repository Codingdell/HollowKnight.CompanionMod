using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace CompanionMod
{
    // Writes down the animation names the player's Knight plays in scripted moments (cutscenes, an arena intro, any
    // time the player has no control) and in the Radiance arena. They go to Mods/CompanionMod/player-anims.txt, so
    // a pose like the one before the Radiance fight can be found by name and given to the companions later.
    // Each (scene, animation, scripted) combination is written once per session.
    public class PlayerAnimLogger : MonoBehaviour
    {
        private const int MaxLines = 500;
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly HashSet<string> seen = new HashSet<string>();
        private tk2dSpriteAnimator animator;
        private string lastClip = "";
        private int lines;
        private string file;
        private bool started;

        private void Update()
        {
            HeroController hero = HeroController.SilentInstance;
            if (hero == null || lines >= MaxLines) return;

            if (animator == null || animator.gameObject != hero.gameObject)
                animator = hero.GetComponent<tk2dSpriteAnimator>();
            if (animator == null || animator.CurrentClip == null) return;

            string clip = animator.CurrentClip.name;
            if (clip == lastClip) return;
            lastClip = clip;

            GameManager gm = GameManager.instance;
            string scene = gm != null ? gm.sceneName : "?";
            bool scripted = !ReadBool(hero, "acceptingInput", true) || ReadBool(hero, "controlReqlinquished", false);
            bool arena = scene.IndexOf("Radiance", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                         scene.IndexOf("Final_Boss", System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (!scripted && !arena) return;

            if (!seen.Add(scene + "|" + clip + "|" + scripted)) return;
            Write(System.DateTime.Now.ToString("HH:mm:ss") + "  " + scene + "  " + clip + "  scripted=" + scripted);
        }

        private void Write(string line)
        {
            try
            {
                if (file == null)
                {
                    string dir = Path.Combine(Application.dataPath, "Managed/Mods/CompanionMod");
                    Directory.CreateDirectory(dir);
                    file = Path.Combine(dir, "player-anims.txt");
                }
                if (!started)
                {
                    started = true;
                    File.AppendAllText(file, "--- new session " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") +
                                             " (time, scene, animation, whether the player had no control) ---\r\n");
                }
                File.AppendAllText(file, line + "\r\n");
                lines++;
            }
            catch (System.Exception e)
            {
                lines = MaxLines;
                CompanionModMain.Say("Animation log failed: " + e.Message);
            }
        }

        // Reads a bool field or property by name, so a different game version cannot break the build.
        private static bool ReadBool(object o, string name, bool fallback)
        {
            try
            {
                FieldInfo f = o.GetType().GetField(name, Flags);
                if (f != null && f.FieldType == typeof(bool)) return (bool)f.GetValue(o);
                PropertyInfo p = o.GetType().GetProperty(name, Flags);
                if (p != null && p.PropertyType == typeof(bool)) return (bool)p.GetValue(o, null);
            }
            catch (System.Exception)
            {
            }
            return fallback;
        }
    }
}
