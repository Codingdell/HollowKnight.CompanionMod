using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using HutongGames.PlayMaker;
using UnityEngine;

namespace CompanionMod
{
    // Hornet's own sounds. Her boss FSM plays her voice lines and effect sounds in its states (GDash Antic, Throw Antic,
    // Sphere Antic G ...). At start-up the sounds of every state are read from the preloaded Hornet, so the companion
    // can play the same ones for the matching move. What was found is written to Mods/CompanionMod/hornet-audio.txt
    // (a '*' marks the clips treated as her voice).
    internal static class HornetVoice
    {
        private static readonly string[] VoiceHints = { "yell", "voice", "shout", "laugh", "grunt", "gasp", "cry", "taunt", "hurt", "scream" };
        private static readonly string[] NotVoiceHints = { "step", "land", "jump", "dash", "needle", "swish", "slash", "throw", "sphere", "tink", "wall", "impact" };

        private static readonly Dictionary<string, List<AudioClip>> Voice = new Dictionary<string, List<AudioClip>>();
        private static readonly Dictionary<string, List<AudioClip>> Effects = new Dictionary<string, List<AudioClip>>();
        private static readonly List<AudioClip> AllVoice = new List<AudioClip>();

        internal static void Build(GameObject hornet)
        {
            try
            {
                Voice.Clear();
                Effects.Clear();
                AllVoice.Clear();

                var found = new List<KeyValuePair<string, List<AudioClip>>>();
                foreach (PlayMakerFSM fsm in hornet.GetComponentsInChildren<PlayMakerFSM>(true))
                {
                    if (fsm.gameObject != hornet || fsm.FsmStates == null) continue;   // her own FSMs only
                    foreach (FsmState state in fsm.FsmStates)
                    {
                        if (state.Actions == null) continue;
                        var clips = new List<AudioClip>();
                        foreach (FsmStateAction action in state.Actions)
                        {
                            if (action != null) Collect(action, clips);
                        }
                        if (clips.Count > 0) found.Add(new KeyValuePair<string, List<AudioClip>>(state.Name, clips));
                    }
                }

                // Her voice is whatever is named like a voice. If nothing is, any clip with her name that is not an
                // obvious effect sound.
                bool anyVoice = false;
                foreach (var entry in found)
                    foreach (AudioClip c in entry.Value)
                        if (Matches(c.name, VoiceHints)) anyVoice = true;

                var sb = new StringBuilder();
                sb.AppendLine("Hornet sounds by FSM state ('*' = used as her voice)");
                foreach (var entry in found)
                {
                    var voice = new List<AudioClip>();
                    var effects = new List<AudioClip>();
                    sb.Append(entry.Key + ":");
                    foreach (AudioClip c in entry.Value)
                    {
                        bool isVoice = IsVoice(c.name, anyVoice);
                        sb.Append(" " + (isVoice ? "*" : "") + c.name);
                        if (isVoice)
                        {
                            if (!voice.Contains(c)) voice.Add(c);
                            if (!AllVoice.Contains(c)) AllVoice.Add(c);
                        }
                        else if (!effects.Contains(c))
                        {
                            effects.Add(c);
                        }
                    }
                    sb.AppendLine();
                    if (voice.Count > 0) Voice[entry.Key] = voice;
                    if (effects.Count > 0) Effects[entry.Key] = effects;
                }

                string dir = Path.Combine(Application.dataPath, "Managed/Mods/CompanionMod");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "hornet-audio.txt"), sb.ToString());
                CompanionModMain.Say("Hornet sounds: " + AllVoice.Count + " voice clips in " + Voice.Count +
                                     " states, effect sounds in " + Effects.Count + " states.");
            }
            catch (Exception e)
            {
                CompanionModMain.Say("Hornet sounds could not be read: " + e);
            }
        }

        private static bool IsVoice(string name, bool anyVoice)
        {
            string n = name.ToLowerInvariant();
            if (anyVoice) return Matches(n, VoiceHints);
            return n.Contains("hornet") && !Matches(n, NotVoiceHints);
        }

        private static bool Matches(string name, string[] hints)
        {
            string n = name.ToLowerInvariant();
            foreach (string h in hints)
                if (n.Contains(h)) return true;
            return false;
        }

        // Audio clips held by an action (single clips, arrays, or PlayMaker object variables that hold a clip).
        private static void Collect(FsmStateAction action, List<AudioClip> into)
        {
            foreach (FieldInfo f in action.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                object value;
                try
                {
                    value = f.GetValue(action);
                }
                catch (Exception)
                {
                    continue;
                }
                Add(value, into, 0);
            }
        }

        private static void Add(object value, List<AudioClip> into, int depth)
        {
            if (value == null || depth > 2) return;

            AudioClip clip = value as AudioClip;
            if (clip != null)
            {
                into.Add(clip);
                return;
            }

            FsmObject variable = value as FsmObject;
            if (variable != null)
            {
                clip = variable.Value as AudioClip;
                if (clip != null) into.Add(clip);
                return;
            }

            Array array = value as Array;
            if (array != null)
            {
                foreach (object item in array) Add(item, into, depth + 1);
            }
        }

        // A random voice line of the first of these states that has one (null when none does).
        internal static AudioClip PickVoice(params string[] states)
        {
            return PickFrom(Voice, states);
        }

        // A random effect sound (not her voice) of the first of these states that has one.
        internal static AudioClip PickEffect(params string[] states)
        {
            return PickFrom(Effects, states);
        }

        internal static AudioClip AnyVoice()
        {
            return AllVoice.Count > 0 ? AllVoice[UnityEngine.Random.Range(0, AllVoice.Count)] : null;
        }

        private static AudioClip PickFrom(Dictionary<string, List<AudioClip>> table, string[] states)
        {
            foreach (string s in states)
            {
                List<AudioClip> list;
                if (table.TryGetValue(s, out list) && list.Count > 0)
                    return list[UnityEngine.Random.Range(0, list.Count)];
            }
            return null;
        }
    }
}
