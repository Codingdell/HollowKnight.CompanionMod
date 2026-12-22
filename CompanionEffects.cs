using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace CompanionMod
{
    // 1.3.0: the particles around a focus (healing) and the Monarch Wings feathers of a double jump.
    //
    // The Knight draws these from objects under the player (and from a few prefabs the hero controller holds). They are
    // found by name when the companion starts, copied with only their sprites and particles left, and played at the
    // right moments. What was found is written to Mods/CompanionMod/player-effects.txt, so a name that does not match
    // can be fixed from that list. If nothing is found, the companion simply has no particles (nothing breaks).
    public partial class CompanionController
    {
        private class FxAnim
        {
            public tk2dSpriteAnimator Animator;
            public tk2dSpriteAnimationClip Clip;
            public float Length;
            public float Next;
        }

        private class FxHide
        {
            public GameObject Target;
            public float At;
        }

        private readonly List<GameObject> healFx = new List<GameObject>();
        private readonly List<GameObject> wingFx = new List<GameObject>();
        private readonly List<FxAnim> healAnims = new List<FxAnim>();
        private readonly List<FxHide> fxHide = new List<FxHide>();
        private bool healFxOn, wasDoubleJumping;
        private int lastFxHealth = -1;
        private static bool effectsDumped;

        private static readonly string[] HealWords = { "focus" };
        // "Can Focus Particles" glows whenever the player could focus; it is not part of a focus itself.
        private static readonly string[] HealSkip = { "can focus" };
        private static readonly string[] WingWords = { "wing", "feather", "double jump", "djump", "dj " };
        private static readonly string[] PulseWords = { "heal", "flash", "burst", "pulse" };
        private static readonly string[] KnightOwnChildren = { "Attacks", "Spells", "SuperDash Damage", "Sounds" };

        // ---------------------------------------------------------------- finding and copying

        private void SetupKnightFx()
        {
            if (hero == null) return;
            Transform root = hero.transform;
            if (!effectsDumped)
            {
                effectsDumped = true;
                DumpEffects(hero);
            }

            foreach (GameObject src in FindEffects(hero, HealWords, HealSkip, 3)) AddCopy(src, root, healFx);
            if (!IsHornet)
            {
                foreach (GameObject src in FindEffects(hero, WingWords, null, 4)) AddCopy(src, root, wingFx);
            }

            CompanionModMain.Say("Companion " + (Slot + 1) + " particles: " + healFx.Count + " for healing, " +
                                 wingFx.Count + " for the double jump.");
        }

        private void AddCopy(GameObject src, Transform heroRoot, List<GameObject> into)
        {
            try
            {
                Transform holder = CompanionModMain.Holder != null ? CompanionModMain.Holder.transform : null;
                GameObject copy = holder != null ? Instantiate(src, holder) : Instantiate(src);
                copy.SetActive(false);
                copy.name = "CompanionFx " + src.name;
                StripFx(copy);

                copy.transform.SetParent(transform, false);
                if (src.scene.IsValid())
                {
                    copy.transform.localPosition = heroRoot.InverseTransformPoint(src.transform.position);
                    copy.transform.localRotation = Quaternion.identity;
                    copy.transform.localScale = src.transform.localScale;
                }
                into.Add(copy);
            }
            catch (System.Exception e)
            {
                CompanionModMain.Say("Particle '" + src.name + "' could not be copied: " + e.Message);
            }
        }

        // Everything but what draws and animates: the copy must not run the Knight's own scripts.
        private static void StripFx(GameObject root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                Component[] all = t.GetComponents<Component>();
                for (int i = all.Length - 1; i >= 0; i--)
                {
                    Component c = all[i];
                    if (c == null) continue;
                    if (c is Transform || c is MeshFilter || c is MeshRenderer || c is SpriteRenderer ||
                        c is ParticleSystem || c is ParticleSystemRenderer) continue;
                    string n = c.GetType().Name;
                    if (n == "tk2dSprite" || n == "tk2dSpriteAnimator") continue;
                    DestroyImmediate(c);
                }
            }
        }

        // Objects (under the player, or held by the hero controller) whose name has one of the words, and that have a
        // sprite animation or particles in them. Only the outermost of nested matches is kept.
        private static List<GameObject> FindEffects(HeroController hero, string[] words, string[] skip, int max)
        {
            var found = new List<GameObject>();
            var inHero = new List<Transform>();

            foreach (Transform t in hero.GetComponentsInChildren<Transform>(true))
            {
                if (t == hero.transform || !NameHas(t.name, words) || UnderKnightOwn(t, hero.transform)) continue;
                if (skip != null && NameHas(t.name, skip)) continue;
                if (!HasVisuals(t.gameObject)) continue;
                inHero.Add(t);
            }
            foreach (Transform t in inHero)
            {
                bool nested = false;
                foreach (Transform other in inHero)
                {
                    if (other != t && t.IsChildOf(other)) { nested = true; break; }
                }
                if (!nested && found.Count < max) found.Add(t.gameObject);
            }

            // Prefabs and objects the hero controller keeps in fields (the double jump ones, for instance).
            foreach (FieldInfo f in typeof(HeroController).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (found.Count >= max) break;
                if (f.FieldType != typeof(GameObject) && f.FieldType != typeof(ParticleSystem)) continue;
                if (!NameHas(f.Name, words) || (skip != null && NameHas(f.Name, skip))) continue;

                object value = null;
                try { value = f.GetValue(hero); } catch (System.Exception) { }
                GameObject go = value as GameObject;
                if (go == null)
                {
                    ParticleSystem ps = value as ParticleSystem;
                    if (ps != null) go = ps.gameObject;
                }
                if (go == null || found.Contains(go) || !HasVisuals(go) || SameNameFound(found, go)) continue;

                bool covered = false;
                foreach (GameObject g in found)
                {
                    if (go.transform.IsChildOf(g.transform)) { covered = true; break; }
                }
                if (!covered) found.Add(go);
            }
            return found;
        }

        // The hero controller can hold a prefab of something that is also a child of the player; one copy is enough.
        private static bool SameNameFound(List<GameObject> found, GameObject go)
        {
            string n = go.name.Replace("(Clone)", "").Trim();
            foreach (GameObject g in found)
            {
                if (string.Equals(g.name.Replace("(Clone)", "").Trim(), n, System.StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static bool NameHas(string name, string[] words)
        {
            string n = name.ToLowerInvariant();
            foreach (string w in words)
            {
                if (n.Contains(w)) return true;
            }
            return false;
        }

        private static bool UnderKnightOwn(Transform t, Transform heroRoot)
        {
            Transform p = t;
            while (p != null && p != heroRoot)
            {
                if (p.parent == heroRoot && System.Array.IndexOf(KnightOwnChildren, p.name) >= 0) return true;
                p = p.parent;
            }
            return false;
        }

        private static bool HasVisuals(GameObject go)
        {
            return go.GetComponentInChildren<tk2dSpriteAnimator>(true) != null || go.GetComponentInChildren<ParticleSystem>(true) != null;
        }

        // A list of what the player has that looks like an effect, for fixing names later.
        private static void DumpEffects(HeroController hero)
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("Objects under the player that have a sprite animation or particles (path: animation clips / particle systems):");
                int count = 0;
                foreach (Transform t in hero.GetComponentsInChildren<Transform>(true))
                {
                    if (t == hero.transform) continue;
                    tk2dSpriteAnimator a = t.GetComponent<tk2dSpriteAnimator>();
                    ParticleSystem ps = t.GetComponent<ParticleSystem>();
                    if (a == null && ps == null) continue;
                    if (++count > 400) break;

                    string path = t.name;
                    for (Transform p = t.parent; p != null && p != hero.transform; p = p.parent) path = p.name + "/" + path;
                    sb.Append(path).Append(t.gameObject.activeSelf ? "" : " (off)").Append(": ");
                    if (a != null && a.Library != null && a.Library.clips != null)
                    {
                        var names = new List<string>();
                        foreach (tk2dSpriteAnimationClip c in a.Library.clips)
                        {
                            if (c != null && names.Count < 12) names.Add(c.name);
                        }
                        sb.Append("clips ").Append(string.Join(", ", names.ToArray()));
                    }
                    if (ps != null) sb.Append(a != null ? "; " : "").Append("particles");
                    sb.AppendLine();
                }

                sb.AppendLine();
                sb.AppendLine("Effect fields of the hero controller:");
                foreach (FieldInfo f in typeof(HeroController).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (f.FieldType != typeof(GameObject) && f.FieldType != typeof(ParticleSystem)) continue;
                    string n = f.Name.ToLowerInvariant();
                    if (n.Contains("jump") || n.Contains("wing") || n.Contains("feather") || n.Contains("focus") ||
                        n.Contains("heal") || n.Contains("flash") || n.Contains("effect"))
                        sb.AppendLine(f.Name + " (" + f.FieldType.Name + ")");
                }

                string dir = Path.Combine(Application.dataPath, "Managed/Mods/CompanionMod");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "player-effects.txt"), sb.ToString());
            }
            catch (System.Exception e)
            {
                CompanionModMain.Say("Effect list failed: " + e.Message);
            }
        }

        // ---------------------------------------------------------------- playing

        // Called every frame from LateUpdate.
        private void UpdateKnightFx()
        {
            LogDoubleJump();
            if (healFx.Count == 0 && wingFx.Count == 0) return;
            float now = Time.time;

            bool healing = mode == Mode.Heal && !dead;
            if (healFx.Count > 0)
            {
                // A mask was just healed: a flash, even when that was the last one of the focus.
                if (lastFxHealth >= 0 && Health > lastFxHealth && (healFxOn || healing))
                {
                    if (!healFxOn) FxHealStart();
                    FxHealPulse(now);
                }
                if (healing && !healFxOn) FxHealStart();
                else if (!healing && healFxOn) FxHealStop(now);
                if (healFxOn) ReplayAnims(now);
            }
            lastFxHealth = Health;

            if (wingFx.Count > 0 && doubleJumping && !wasDoubleJumping) FxWings(now);
            wasDoubleJumping = doubleJumping;

            for (int i = fxHide.Count - 1; i >= 0; i--)
            {
                if (now < fxHide[i].At) continue;
                if (fxHide[i].Target != null) fxHide[i].Target.SetActive(false);
                fxHide.RemoveAt(i);
            }
        }

        // A look at what is drawn while a companion double jumps (the first few times): every visible renderer under it,
        // and any other companion standing in the same place. Written to the ModLog, to find what draws a second body.
        private static int doubleJumpLogged;
        private bool doubleJumpSeen;
        private float doubleJumpLogAt = -1f;

        private void LogDoubleJump()
        {
            if (!doubleJumping)
            {
                doubleJumpSeen = false;
                doubleJumpLogAt = -1f;
                return;
            }
            if (!doubleJumpSeen)
            {
                doubleJumpSeen = true;
                if (doubleJumpLogged < 6) doubleJumpLogAt = Time.time + 0.12f;
            }
            if (doubleJumpLogAt < 0f || Time.time < doubleJumpLogAt) return;
            doubleJumpLogAt = -1f;
            doubleJumpLogged++;
            try
            {
                var sb = new System.Text.StringBuilder();
                sb.Append("Double jump look, companion ").Append(Slot + 1).Append(IsHornet ? " (Hornet)" : (IsRegret ? " (Regret)" : " (Knight clone)"));
                sb.Append(" at ").Append(transform.position.x.ToString("0.0")).Append(",").Append(transform.position.y.ToString("0.0")).Append(". Visible:");
                foreach (Renderer r in GetComponentsInChildren<Renderer>(false))
                {
                    if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                    string path = r.gameObject.name;
                    for (Transform p = r.transform.parent; p != null && p != transform; p = p.parent) path = p.name + "/" + path;
                    string collection = "";
                    tk2dBaseSprite sprite = r.GetComponent<tk2dBaseSprite>();
                    if (sprite != null && sprite.Collection != null) collection = " [" + sprite.Collection.spriteCollectionName + "]";
                    sb.Append(" | ").Append(path).Append(" ").Append(r.GetType().Name).Append(collection)
                      .Append(" ").Append(r.bounds.size.x.ToString("0.0")).Append("x").Append(r.bounds.size.y.ToString("0.0"));
                }
                foreach (CompanionController other in CompanionModMain.Party)
                {
                    if (other == null || other == this) continue;
                    if (Vector2.Distance(other.transform.position, transform.position) < 0.4f)
                        sb.Append(" | another companion is in the same place: ").Append(other.Slot + 1);
                }
                CompanionModMain.Say(sb.ToString());
            }
            catch (System.Exception e)
            {
                CompanionModMain.Say("Double jump look failed: " + e.Message);
            }
        }

        private static bool IsPulse(Transform t)
        {
            return NameHas(t.name, PulseWords);
        }

        private void FxHealStart()
        {
            healFxOn = true;
            healAnims.Clear();
            foreach (GameObject root in healFx)
            {
                if (root == null) continue;
                CancelHide(root);
                root.SetActive(true);

                if (root.transform.childCount == 0)
                {
                    AddLoop(root.transform);
                    continue;
                }
                foreach (Transform child in root.transform)
                {
                    if (IsPulse(child)) { child.gameObject.SetActive(false); continue; }
                    child.gameObject.SetActive(true);
                    AddLoop(child);
                }
            }
        }

        // The loop effects (focus lines, dust) stop; the flash of the last mask is left to finish.
        private void FxHealStop(float now)
        {
            healFxOn = false;
            healAnims.Clear();
            foreach (GameObject root in healFx)
            {
                if (root == null) continue;
                foreach (Transform child in root.transform)
                {
                    if (!IsPulse(child)) child.gameObject.SetActive(false);
                }
                Hide(root, now + 0.9f);
            }
        }

        private void FxHealPulse(float now)
        {
            foreach (GameObject root in healFx)
            {
                if (root == null) continue;
                CancelHide(root);
                if (!root.activeSelf) root.SetActive(true);
                foreach (Transform child in root.transform)
                {
                    if (!IsPulse(child)) continue;
                    child.gameObject.SetActive(false);
                    child.gameObject.SetActive(true);
                    PlayAll(child);
                    Hide(child.gameObject, now + 0.8f);
                }
            }
        }

        private void FxWings(float now)
        {
            foreach (GameObject root in wingFx)
            {
                if (root == null) continue;
                CancelHide(root);
                root.SetActive(false);
                root.SetActive(true);
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.GetComponent<tk2dSpriteAnimator>() != null || t.GetComponent<ParticleSystem>() != null)
                        t.gameObject.SetActive(true);
                }
                PlayAll(root.transform);
                Hide(root, now + 1.1f);
            }
        }

        // Plays every particle system and sprite animation under an object once.
        private static void PlayAll(Transform root)
        {
            foreach (ParticleSystem ps in root.GetComponentsInChildren<ParticleSystem>(true))
            {
                ps.Clear(true);
                ps.Play(true);
            }
            foreach (tk2dSpriteAnimator a in root.GetComponentsInChildren<tk2dSpriteAnimator>(true))
                PlayBest(a);
        }

        private void AddLoop(Transform t)
        {
            foreach (ParticleSystem ps in t.GetComponentsInChildren<ParticleSystem>(true))
            {
                ps.gameObject.SetActive(true);
                ps.Play(true);
            }
            foreach (tk2dSpriteAnimator a in t.GetComponentsInChildren<tk2dSpriteAnimator>(true))
            {
                a.gameObject.SetActive(true);
                FxAnim f = PlayBest(a);
                if (f != null) healAnims.Add(f);
            }
        }

        private static FxAnim PlayBest(tk2dSpriteAnimator a)
        {
            if (a == null || a.Library == null || a.Library.clips == null || a.Library.clips.Length == 0) return null;

            tk2dSpriteAnimationClip pick = null;
            foreach (tk2dSpriteAnimationClip c in a.Library.clips)
            {
                if (c == null) continue;
                if (pick == null) pick = c;
                string n = c.name.ToLowerInvariant();
                if (n.Contains("focus") || n.Contains("heal") || n.Contains("line") || n.Contains("wing") || n.Contains("feather"))
                {
                    pick = c;
                    break;
                }
            }
            if (pick == null) return null;

            a.Play(pick);
            float length = pick.fps > 0f && pick.frames != null ? pick.frames.Length / pick.fps : 0.5f;
            return new FxAnim { Animator = a, Clip = pick, Length = Mathf.Max(0.1f, length), Next = Time.time + Mathf.Max(0.1f, length) };
        }

        // A focus effect plays on for as long as the focus lasts, so a clip that has finished is started again.
        private void ReplayAnims(float now)
        {
            foreach (FxAnim f in healAnims)
            {
                if (f.Animator == null || !f.Animator.gameObject.activeInHierarchy || now < f.Next) continue;
                f.Animator.Play(f.Clip);
                f.Next = now + f.Length;
            }
        }

        private void Hide(GameObject go, float at)
        {
            CancelHide(go);
            fxHide.Add(new FxHide { Target = go, At = at });
        }

        private void CancelHide(GameObject go)
        {
            for (int i = fxHide.Count - 1; i >= 0; i--)
            {
                if (fxHide[i].Target == go) fxHide.RemoveAt(i);
            }
        }
    }
}
