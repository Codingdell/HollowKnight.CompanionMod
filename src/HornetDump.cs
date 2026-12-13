using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using HutongGames.PlayMaker;
using UnityEngine;

namespace CompanionMod
{
    // Development aid for the Hornet companion: writes everything about Hollow Knight's own Hornet (the Greenpath
    // boss) to Mods/CompanionMod/hornet-dump.txt, once per start of the game. Her animation names, speeds, objects,
    // colliders and FSM states are what the companion has to be built from.
    internal static class HornetDump
    {
        // The scene and object path Hornet is preloaded from (the Godhome copy of Hornet Sentinel, Greenpath's Hornet in
        // the Fungus1_04 scene cannot be preloaded by path).
        internal const string Scene = "GG_Hornet_2";
        internal const string Path = "Boss Holder/Hornet Boss 2";

        internal static void Write(GameObject hornet)
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("Hornet dump (" + Scene + " / " + Path + ")");
                sb.AppendLine("Game version info: " + Application.version);
                sb.AppendLine();
                Describe(sb, hornet.transform, 0);

                sb.AppendLine();
                sb.AppendLine("=== Animations (every tk2dSpriteAnimator) ===");
                foreach (tk2dSpriteAnimator a in hornet.GetComponentsInChildren<tk2dSpriteAnimator>(true))
                {
                    sb.AppendLine("Animator on '" + a.name + "', library '" + (a.Library != null ? a.Library.name : "none") +
                                  "', default clip " + a.DefaultClipId);
                    if (a.Library == null || a.Library.clips == null) continue;
                    foreach (tk2dSpriteAnimationClip c in a.Library.clips)
                    {
                        if (c == null) continue;
                        sb.AppendLine("  clip '" + c.name + "' fps " + c.fps + " frames " + (c.frames != null ? c.frames.Length : 0) +
                                      " wrap " + c.wrapMode + " loopStart " + c.loopStart);
                    }
                }

                sb.AppendLine();
                sb.AppendLine("=== Sprite collections ===");
                foreach (tk2dBaseSprite s in hornet.GetComponentsInChildren<tk2dBaseSprite>(true))
                {
                    tk2dSpriteCollectionData coll = s.Collection;
                    sb.AppendLine("Sprite on '" + s.name + "': collection '" + (coll != null ? coll.spriteCollectionName : "none") +
                                  "', sprites " + (coll != null && coll.spriteDefinitions != null ? coll.spriteDefinitions.Length : 0));
                }

                sb.AppendLine();
                sb.AppendLine("=== FSMs ===");
                foreach (PlayMakerFSM fsm in hornet.GetComponentsInChildren<PlayMakerFSM>(true))
                {
                    sb.AppendLine("FSM '" + fsm.FsmName + "' on '" + fsm.name + "', state " + fsm.ActiveStateName);
                    foreach (FsmState state in fsm.FsmStates)
                    {
                        sb.Append("  state '" + state.Name + "'");
                        if (state.Transitions != null && state.Transitions.Length > 0)
                        {
                            var events = new List<string>();
                            foreach (FsmTransition t in state.Transitions)
                                events.Add(t.EventName + " -> " + t.ToState);
                            sb.Append("  [" + string.Join(", ", events.ToArray()) + "]");
                        }
                        sb.AppendLine();
                        if (state.Actions != null)
                        {
                            foreach (FsmStateAction act in state.Actions)
                                if (act != null) sb.AppendLine("      action " + act.GetType().Name);
                        }
                    }
                    sb.AppendLine("  variables:");
                    foreach (FsmFloat v in fsm.FsmVariables.FloatVariables) sb.AppendLine("    float " + v.Name + " = " + v.Value);
                    foreach (FsmInt v in fsm.FsmVariables.IntVariables) sb.AppendLine("    int " + v.Name + " = " + v.Value);
                    foreach (FsmBool v in fsm.FsmVariables.BoolVariables) sb.AppendLine("    bool " + v.Name + " = " + v.Value);
                }

                string dir = System.IO.Path.Combine(Application.dataPath, "Managed/Mods/CompanionMod");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string file = System.IO.Path.Combine(dir, "hornet-dump.txt");
                File.WriteAllText(file, sb.ToString());
                CompanionModMain.Say("Hornet dump written: " + file + " (" + sb.Length + " characters).");
            }
            catch (Exception e)
            {
                CompanionModMain.Say("Hornet dump failed: " + e);
            }
        }

        private static void Describe(StringBuilder sb, Transform t, int depth)
        {
            string pad = new string(' ', depth * 2);
            sb.Append(pad + t.name + "  layer " + t.gameObject.layer + " tag " + t.tag + " active " + t.gameObject.activeSelf +
                      " pos " + t.localPosition + " scale " + t.localScale + "  components:");
            foreach (Component c in t.GetComponents<Component>())
            {
                if (c == null || c is Transform) continue;
                sb.Append(" " + c.GetType().Name);
                BoxCollider2D box = c as BoxCollider2D;
                if (box != null) sb.Append("(box " + box.size + " off " + box.offset + (box.isTrigger ? " trigger" : "") + ")");
                CircleCollider2D circle = c as CircleCollider2D;
                if (circle != null) sb.Append("(circle r " + circle.radius + (circle.isTrigger ? " trigger" : "") + ")");
                Rigidbody2D rb = c as Rigidbody2D;
                if (rb != null) sb.Append("(mass " + rb.mass + " gravity " + rb.gravityScale + ")");
                DamageHero dh = c as DamageHero;
                if (dh != null) sb.Append("(damage " + dh.damageDealt + ")");
                HealthManager hm = c as HealthManager;
                if (hm != null) sb.Append("(hp " + hm.hp + ")");
            }
            sb.AppendLine();
            for (int i = 0; i < t.childCount; i++) Describe(sb, t.GetChild(i), depth + 1);
        }
    }
}
