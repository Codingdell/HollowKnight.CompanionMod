using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace CompanionMod
{
    // Regret's pictures: one atlas (regret_atlas.png) and a text list of the frames (regret_atlas.txt), both inside the DLL.
    // The list has "anim <name> <count>" followed by one line per frame: "x y w h pivotX pivotY" in atlas pixels, where x and
    // y count from the top left, the pivot is where the feet stand, counted from the left and the bottom of the frame, and the last number says where the frame belongs on the original animation (0, 1, 2 ... are the drawn frames, x.5 are the in-between frames made from them).
    internal static class RegretArt
    {
        internal class Frame
        {
            public Sprite Sprite;
            public float Pos;        // place on the animation, in the numbers of the drawn frames (in-betweens are x.5)
            public Vector2 Offset;   // where the sprite's bottom left corner goes so that the feet are at the companion's origin
        }

        private static readonly Dictionary<string, Frame[]> anims = new Dictionary<string, Frame[]>();
        private static bool tried, loaded;
        private static MethodInfo loadImage;
        internal static Material SpriteMaterial;

        // true: the in-between frames made from the drawn ones are used too (smoother, but they can look smeared).
        // false: only the frames that were drawn.
        internal const bool UseInBetweens = false;

        // How tall Regret is from head to feet in his first idle frame, in the game's units (the Knight is about 2 tall). Change it to make Regret bigger or smaller.
        internal const float IdleHeight = 2.0f;

        internal static bool Load()
        {
            if (tried) return loaded;
            tried = true;
            try
            {
                Assembly asm = typeof(RegretArt).Assembly;
                byte[] png = ReadBytes(asm, "CompanionMod.regret_atlas.png");
                byte[] list = ReadBytes(asm, "CompanionMod.regret_atlas.txt");
                if (png == null || list == null)
                {
                    CompanionModMain.Say("Regret: the pictures are missing from the DLL.");
                    return false;
                }

                if (loadImage == null)
                {
                    foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        Type type = a.GetType("UnityEngine.ImageConversion");
                        if (type == null) continue;
                        loadImage = type.GetMethod("LoadImage", new[] { typeof(Texture2D), typeof(byte[]) });
                        if (loadImage != null) break;
                    }
                }
                if (loadImage == null)
                {
                    CompanionModMain.Say("Regret: ImageConversion.LoadImage not found.");
                    return false;
                }

                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                loadImage.Invoke(null, new object[] { tex, png });
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;

                string[] lines = System.Text.Encoding.UTF8.GetString(list).Split('\n');
                // First pass: the idle frame decides the size of everything.
                float unit = 0f;
                for (int i = 0; i < lines.Length; i++)
                {
                    string[] p = lines[i].Trim().Split(' ');
                    if (p.Length == 3 && p[0] == "anim" && p[1] == "idle")
                    {
                        // Head to feet of the first idle frame (the frame height minus the pivot, which counts from the bottom edge).
                        string[] first = lines[i + 1].Trim().Split(' ');
                        float h = Num(first, 3) - Num(first, 5);
                        unit = IdleHeight / Mathf.Max(1f, h);
                        break;
                    }
                }
                if (unit <= 0f)
                {
                    CompanionModMain.Say("Regret: no idle frame in the list.");
                    return false;
                }

                int line = 0;
                while (line < lines.Length)
                {
                    string[] head = lines[line].Trim().Split(' ');
                    line++;
                    if (head.Length != 3 || head[0] != "anim") continue;
                    int count = int.Parse(head[2], CultureInfo.InvariantCulture);
                    var frames = new Frame[count];
                    for (int i = 0; i < count; i++, line++)
                    {
                        string[] f = lines[line].Trim().Split(' ');
                        float x = Num(f, 0), y = Num(f, 1), w = Num(f, 2), h = Num(f, 3), px = Num(f, 4), py = Num(f, 5), pos = f.Length > 6 ? Num(f, 6) : i;
                        Rect rect = new Rect(x, tex.height - y - h, w, h);
                        // Pivot at the bottom left corner; the offset below moves it to the feet.
                        Sprite sprite = Sprite.Create(tex, rect, Vector2.zero, 1f / unit, 0, SpriteMeshType.FullRect);
                        frames[i] = new Frame { Sprite = sprite, Offset = new Vector2(-px * unit, -py * unit), Pos = pos };
                    }
                    anims[head[1]] = frames;
                }

                Shader shader = Shader.Find("Sprites/Default");
                if (shader == null)
                {
                    CompanionModMain.Say("Regret: the sprite shader was not found.");
                    return false;
                }
                SpriteMaterial = new Material(shader);

                loaded = true;
                CompanionModMain.Say("Regret: " + anims.Count + " animations loaded, atlas " + tex.width + "x" + tex.height + ", " + unit.ToString("0.0000") + " units per pixel.");
            }
            catch (Exception e)
            {
                CompanionModMain.Say("Regret: the pictures could not be loaded: " + e);
                loaded = false;
            }
            return loaded;
        }

        private static float Num(string[] parts, int i)
        {
            return float.Parse(parts[i], CultureInfo.InvariantCulture);
        }

        private static byte[] ReadBytes(Assembly asm, string name)
        {
            using (Stream s = asm.GetManifestResourceStream(name))
            {
                if (s == null) return null;
                var ms = new MemoryStream();
                s.CopyTo(ms);
                return ms.ToArray();
            }
        }

        internal static int Count(string anim)
        {
            Frame[] f;
            return anims.TryGetValue(anim, out f) ? f.Length : 0;
        }

        // The frame to show at this place on the animation: the last one that is not past it.
        internal static Frame Get(string anim, float pos)
        {
            Frame[] f;
            if (!anims.TryGetValue(anim, out f) || f.Length == 0) return null;
            Frame best = f[0];
            for (int i = 0; i < f.Length; i++)
            {
                if (f[i].Pos > pos + 0.001f) break;
                if (UseInBetweens || Mathf.Abs(f[i].Pos - Mathf.Round(f[i].Pos)) < 0.01f) best = f[i];
            }
            return best;
        }
    }

    // Writes every clip of the Knight (name, frames, speed, how it ends) to Mods/CompanionMod/knight-clips.txt, once per game start.
    internal static class KnightClipDump
    {
        private static bool done;

        internal static void Write(tk2dSpriteAnimator animator)
        {
            if (done || animator == null || animator.Library == null || animator.Library.clips == null) return;
            done = true;
            try
            {
                string dir = Path.Combine(Application.dataPath, "Managed/Mods/CompanionMod");
                Directory.CreateDirectory(dir);
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("The Knight's animation clips (name, frames, frames per second, how it ends)");
                foreach (tk2dSpriteAnimationClip clip in animator.Library.clips)
                {
                    if (clip == null) continue;
                    int frames = clip.frames != null ? clip.frames.Length : 0;
                    sb.AppendLine("'" + clip.name + "'  frames " + frames + "  fps " + clip.fps.ToString("0.#", CultureInfo.InvariantCulture) + "  " + clip.wrapMode);
                }
                File.WriteAllText(Path.Combine(dir, "knight-clips.txt"), sb.ToString());
                CompanionModMain.Say("Wrote knight-clips.txt (" + animator.Library.clips.Length + " clips).");
            }
            catch (Exception e)
            {
                CompanionModMain.Say("knight-clips.txt could not be written: " + e.Message);
            }
        }
    }

    // The Regret companion (slot type "Regret (Experimental)"). Underneath he is the same companion as the Knight clone:
    // same body, same hitboxes, same moves and timing. The Knight's picture is hidden and Regret's frames are drawn in its
    // place, chosen each frame from what the companion is doing (the Knight's clip that is playing, the mode, the attack).
    //
    // He is a duelist. His gimmick is the counter: he is better at parrying than the others (he tries more often, the
    // guard waits longer, it rarely fails), the riposte that answers a parry hits three times as hard instead of twice,
    // and every parry gives back half a mask (Mortal mode). He is faster than the others only while he is in a fight;
    // walking and running around he moves at the normal speed. The price: when a hit does land he is stunned much
    // longer than the other companions.
    public partial class CompanionController
    {
        internal bool IsRegret;

        // His own body and moves (the saber): slim, quick precise swings that hit a little lighter. Height stays the
        // Knight's so the path-finding and the room checks stay right.
        private const float RegretWidth = 1.0f;         // body box width (the Knight's)
        private const float RegretHurtWidth = 1.1f;     // the box enemies hit
        private const float RegretFightSpeed = 1.12f;   // ground speed while he is in a fight (outside a fight: the same as everyone)
        private const float RegretFightHold = 1.2f;     // seconds a fight lasts after the last enemy or swing
        private const float RegretSwing = 0.8f;         // a swing lasts this much of the Knight's time (faster)
        private const float RegretCooldown = 0.8f;      // and the pause between swings
        private const float RegretReach = 1.1f;         // slash size (reach)
        private const float RegretBaseDamage = 0.9f;    // nail damage
        // The duelist: the counter after a parry, healing from parries, and how long a hit stuns him.
        private const float RegretRiposte = 3f;         // riposte damage (the others: 2)
        private const float RegretParryMasks = 0.5f;     // masks given back by each parry (Mortal mode)
        private const float RegretParryChance = 0.55f;  // how often he tries to parry (Knight clone 0.3, Hornet 0.6)
        private const float RegretStunFreeze = 2.5f;    // the stun lasts this many times longer than the others'
        private const float RegretStunRecoil = 1.5f;    // and so does the knockback after it
        // Pictures: speeds and timing (tune here).
        private const float RegretWalkFps = 11f;        // walk cycle speed at the Knight's run speed
        private const float RegretRunFps = 17f;         // run cycle speed at the Knight's run speed
        private const float RegretSwingFps = 34f;       // the swing pictures play at this speed, and finish even after the attack itself has ended
        private const float RegretChainGap = 0.7f;      // swings closer than this (seconds) make a combo: slash 1, 2, 3
        private const float RegretHardFall = 0.85f;     // a fall longer than this (seconds) ends with a hard landing
        private const float RegretParryShow = 0.31f;    // how long the parry picture shows

        // His pictures face right. If he walks backwards in the game, set this to false.
        private const bool RegretArtFacesRight = true;

        private GameObject regretVisual;
        private Transform regretSpriteTf;
        private SpriteRenderer regretSr;
        private string regretKey = "";
        private float regretKeyStart;
        private float regretParryCarry;
        private float regretFightUntil;
        private float regretParryAt = -10f;          // when the last parry landed
        private bool regretWasAir, regretHard;       // falling long enough means a hard landing
        private float regretFallT0 = -1f, regretLandAt = -10f;
        private bool regretWasHeal;
        private float regretHealEndAt = -10f;
        private float regretFlourishStart = -1f, regretNextFlourish = -1f;
        private float regretLastAtkStart = -10f, regretPrevAtkEnd = -10f;
        private int regretChain;
        private string regretSwingAnim;              // the swing picture that is playing, and when it began
        private float regretSwingStart;
        private float regretRunPhase;                // place on the walk and run cycle (it moves on every frame, so a change of speed cannot make it jump)

        // True while he is fighting: an enemy is the target, he is swinging or guarding, or it was so a moment ago.
        private bool RegretInFight()
        {
            float now = Time.time;
            if (target != null || attacking || mode == Mode.Parry || mode == Mode.Frozen || mode == Mode.Recoiling)
                regretFightUntil = now + RegretFightHold;
            return now < regretFightUntil;
        }

        // Each parry gives back half a mask, so every second parry is one mask (Mortal mode only).
        private void RegretParryHeal()
        {
            if (!IsRegret) return;
            regretParryAt = Time.time;   // the "parry" picture (called for every parry, healing or not)
            if (!MortalMode || dead || MaxHealth <= 0 || Health >= MaxHealth) return;
            regretParryCarry += RegretParryMasks;
            int whole = Mathf.FloorToInt(regretParryCarry);
            if (whole <= 0) return;
            regretParryCarry -= whole;
            Health = Mathf.Min(MaxHealth, Health + whole);
            FlashMasks();
            CompanionModMain.Say("Companion " + (Slot + 1) + " got a mask back from a parry: " + Health + "/" + MaxHealth + " masks.");
        }

        // Called from Start before the path-finding reads the body size.
        private void ApplyRegretBody()
        {
            attackDuration *= RegretSwing;
            attackCooldown *= RegretCooldown;

            // Wider, with the feet where they were.
            Vector2 size = body.size;
            body.size = new Vector2(size.x * RegretWidth, size.y);

            Transform hurt = transform.Find("Hurtbox");
            BoxCollider2D hurtBox = hurt != null ? hurt.GetComponent<BoxCollider2D>() : null;
            if (hurtBox != null) hurtBox.size = new Vector2(hurtBox.size.x * RegretHurtWidth, hurtBox.size.y);
            CompanionModMain.Say("Companion " + (Slot + 1) + " Regret body " + body.size.x.ToString("0.00") + " x " + body.size.y.ToString("0.00") + ".");
        }

        private void SetupRegret()
        {
            if (!RegretArt.Load())
            {
                IsRegret = false;
                return;
            }

            GameObject visual = new GameObject("Regret Visual");
            visual.layer = gameObject.layer;
            visual.transform.SetParent(transform, false);
            // His art faces right, the Knight's faces left: the companion's own flip turns it, so it starts mirrored.
            visual.transform.localScale = new Vector3(RegretArtFacesRight ? -1f : 1f, 1f, 1f);
            float feetY = body.offset.y - body.size.y * 0.5f;
            visual.transform.localPosition = new Vector3(0f, feetY, 0f);

            GameObject spriteObject = new GameObject("Sprite");
            spriteObject.layer = gameObject.layer;
            spriteObject.transform.SetParent(visual.transform, false);
            SpriteRenderer sr = spriteObject.AddComponent<SpriteRenderer>();
            sr.sharedMaterial = RegretArt.SpriteMaterial;
            if (meshRenderer != null)
            {
                sr.sortingLayerID = meshRenderer.sortingLayerID;
                sr.sortingOrder = meshRenderer.sortingOrder;
            }

            regretVisual = visual;
            regretSpriteTf = spriteObject.transform;
            regretSr = sr;
            CompanionModMain.Say("Companion " + (Slot + 1) + " is Regret (feet offset " + feetY.ToString("0.00") + ", body " + body.size.y.ToString("0.00") + ").");
        }

        // Runs every frame after the controller has chosen the Knight's clip: hides the Knight, shows Regret's frame.
        private void UpdateRegret()
        {
            if (regretSr == null) return;
            if (meshRenderer != null)
            {
                meshRenderer.forceRenderingOff = true;
                regretSr.enabled = meshRenderer.enabled;   // hiding, waiting and the blink after a hit still work
            }

            string animName;
            float frame;
            PickRegretFrame(out animName, out frame);
            RegretArt.Frame f = RegretArt.Get(animName, frame);
            if (f == null) return;
            regretSr.sprite = f.Sprite;
            regretSpriteTf.localPosition = new Vector3(f.Offset.x, f.Offset.y, 0f);
        }

        // Seconds since the picture of this kind began (a new kind starts the count again).
        private float RegretTime(string key)
        {
            if (key != regretKey)
            {
                regretKey = key;
                regretKeyStart = Time.time;
            }
            return Time.time - regretKeyStart;
        }

        // Places on the animation, in the numbers of the drawn frames (0 is the first frame).
        private static float Looping(float t, float fps, int count)
        {
            return (t * fps) % count;
        }

        private static float Once(float t, float fps, int count)
        {
            return Mathf.Min(count - 1, t * fps);
        }

        // A piece of an animation spread over a part of an action: from the first to the last frame number given, as the action goes from 0 to 1.
        private static float Span(float frac, int from, int to)
        {
            return Mathf.Min(to, from + Mathf.Clamp01(frac) * (to - from + 1));
        }

        private float ClipLength()
        {
            tk2dSpriteAnimationClip c = anim != null ? anim.CurrentClip : null;
            if (c == null || c.frames == null || c.fps <= 0f) return 0.4f;
            return Mathf.Max(0.05f, c.frames.Length / c.fps);
        }

        private bool RegretLowHealth()
        {
            return MortalMode && MaxHealth > 0 && Health > 0 && Health <= Mathf.Max(1f, MaxHealth * 0.34f);
        }

        // Which picture goes with the moment. RegretTime may be called only once per call of this method (it restarts the count when the kind changes).
        private void PickRegretFrame(out string a, out float frame)
        {
            float now = Time.time;
            string clip = anim != null && anim.CurrentClip != null ? anim.CurrentClip.name : "Idle";
            float vx = rb != null ? Mathf.Abs(rb.velocity.x) : 0f;
            float vy = rb != null ? rb.velocity.y : 0f;

            // How long the last fall was decides between a normal and a hard landing.
            if (!grounded)
            {
                regretWasAir = true;
                if (vy > 0.5f) regretFallT0 = -1f;
                else if (vy < -0.5f && regretFallT0 < 0f) regretFallT0 = now;
            }
            else if (regretWasAir)
            {
                regretWasAir = false;
                regretHard = regretFallT0 >= 0f && now - regretFallT0 > RegretHardFall;
                regretLandAt = now;
                regretFallT0 = -1f;
            }

            if (regretFlourishStart >= 0f && (clip != "Idle" || mode != Mode.Normal || attacking || !grounded || target != null))
                regretFlourishStart = -1f;

            if (dead || mode != Mode.Normal) regretSwingAnim = null;

            if (dead)
            {
                a = "death";
                frame = Mathf.Min(13f, (now - deathStart) / DeathTime * 14f);
                return;
            }
            if (mode == Mode.Heal)
            {
                regretWasHeal = true;
                a = "heal";
                float n = RegretTime("heal") * 10f;
                frame = n < 4f ? n : 4f + (n - 4f) % 8f;   // kneels (1-4), breathes (5-12)
                return;
            }
            if (regretWasHeal)
            {
                regretWasHeal = false;
                if (mode == Mode.Normal) regretHealEndAt = now;   // gets up (13-16)
            }
            if (mode == Mode.Parry)
            {
                if (now - regretParryAt < RegretParryShow)
                {
                    a = "parry";
                    frame = Mathf.Min(4f, (now - regretParryAt) * 16f);
                }
                else if (parryInWindow)
                {
                    a = "guard";
                    frame = Mathf.Min(7f, (now - parryStart) * 20f);   // raises the saber, then holds
                }
                else
                {
                    a = "idle";
                    frame = 0f;                                          // the guard is over: open for a moment
                }
                RegretTime("guard");
                return;
            }
            if (mode == Mode.Frozen || mode == Mode.Recoiling)
            {
                a = "hurt";
                frame = Once(RegretTime("hurt"), 16f, 7);
                return;
            }
            if (attacking && mode == Mode.Normal)
            {
                if (attackStart != regretLastAtkStart)
                {
                    regretChain = attackStart - regretPrevAtkEnd < RegretChainGap ? (regretChain + 1) % 3 : 0;
                    regretLastAtkStart = attackStart;
                }
                regretPrevAtkEnd = attackEnd;

                if (clip == "UpSlash") a = "upslash";
                else if (clip == "DownSlash") a = "downslash";
                else if (attackStart < riposteUntil && attackStart >= riposteUntil - RiposteTime - 0.02f) a = "counter";   // the answer to a parry
                else a = regretChain == 0 ? "slash1" : (regretChain == 1 ? "slash2" : "slash3");

                // Every frame is shown at a steady speed (no frames skipped), starting with the attack.
                regretSwingAnim = a;
                regretSwingStart = attackStart;
                frame = Mathf.Min(RegretArt.Count(a) - 1, (now - attackStart) * RegretSwingFps);
                RegretTime("attack");
                return;
            }
            if (regretSwingAnim != null)
            {
                // The attack is over but the swing picture is not: it plays out (standing or in the air; not while he runs off).
                float f = (now - regretSwingStart) * RegretSwingFps;
                if (f < RegretArt.Count(regretSwingAnim) && (!grounded || vx < 1.5f))
                {
                    a = regretSwingAnim;
                    frame = f;
                    return;
                }
                regretSwingAnim = null;
            }
            if (mode == Mode.Normal && grounded && vx < 2f && now - regretParryAt < RegretParryShow)
            {
                a = "parry";
                frame = Mathf.Min(4f, (now - regretParryAt) * 16f);   // a parry that did not stop him (Perfect setting)
                return;
            }
            if (mode == Mode.Normal && grounded && vx < 1f && now - regretHealEndAt < 0.4f)
            {
                a = "heal";
                frame = Mathf.Min(15f, 12f + (now - regretHealEndAt) * 10f);
                return;
            }
            if (mode == Mode.Normal && grounded && regretHard && vx < 0.5f && now - regretLandAt < 8f / 14f && (clip == "Land" || clip == "Idle"))
            {
                a = "hardlanding";
                frame = Once(now - regretLandAt, 14f, 8);
                return;
            }

            float speedScale = Mathf.Clamp(vx / 8.3f, 0.6f, 1.6f);
            switch (clip)
            {
                case "Walk":
                    regretRunPhase = (regretRunPhase + Time.deltaTime * RegretWalkFps * speedScale) % 12f;
                    a = "walk"; frame = regretRunPhase; return;
                case "Run":
                    regretRunPhase = (regretRunPhase + Time.deltaTime * RegretRunFps * speedScale) % 12f;
                    a = "run"; frame = regretRunPhase; return;
                case "Sprint":
                    regretRunPhase = (regretRunPhase + Time.deltaTime * RegretRunFps * 1.3f * speedScale) % 12f;
                    a = "run"; frame = regretRunPhase; return;
                case "Land":
                    a = "landing"; frame = Once(RegretTime(clip + "|" + mode), 16f, 4); return;
                case "Airborne":
                case "Double Jump":
                case "Walljump":
                case "Wall Slide":
                {
                    if (clip == "Wall Slide")
                    {
                        a = "fall"; frame = 3f + (RegretTime("wallslide") * 10f) % 3f; return;
                    }
                    if (vy > 2f)
                    {
                        a = "rise"; frame = Once(RegretTime("rise|" + clip), 14f, 6); return;
                    }
                    if (vy > -2f)
                    {
                        a = "apex"; frame = vy > 0.7f ? 0f : (vy > -0.7f ? 1f : 2f); RegretTime("apex"); return;
                    }
                    float fn = RegretTime("fall") * 12f;
                    a = "fall"; frame = fn < 6f ? fn : 3f + (fn - 3f) % 3f; return;   // falls into the pose, then holds it
                }
                case "Dash":
                case "Shadow Dash":
                    a = "agile"; frame = Once(RegretTime(clip + "|dash"), 30f, 8); return;
                case "NA Charge":
                    a = "slash1"; frame = 2f; return;
                case "NA Big Slash":
                    a = "sweep"; frame = Span(Mathf.Clamp01(RegretTime(clip) / ClipLength()), 0, 13); return;
                case "NA Cyclone Start":
                    a = "sweep"; frame = Span(Mathf.Clamp01(RegretTime(clip) / ClipLength()), 0, 3); return;
                case "NA Cyclone":
                    a = "sweep"; frame = 3f + (RegretTime(clip) * 26f) % 6f; return;
                case "NA Cyclone End":
                    a = "sweep"; frame = Span(Mathf.Clamp01(RegretTime(clip) / ClipLength()), 10, 13); return;
                case "NA Dash Slash":
                    a = "lunge"; frame = Span(Mathf.Clamp01(RegretTime(clip) / ClipLength()), 0, 12); return;
                case "Fireball Antic":
                    a = "lunge"; frame = Span(Mathf.Clamp01(RegretTime(clip) / ClipLength()), 0, 1); return;
                case "Fireball1 Cast":
                case "Fireball2 Cast":
                    a = "lunge"; frame = Span(Mathf.Clamp01(RegretTime(clip) / ClipLength()), 2, 12); return;
                case "Quake Antic":
                    a = "downslash"; frame = Span(Mathf.Clamp01(RegretTime(clip) / ClipLength()), 0, 5); return;
                case "Quake Fall":
                case "Quake Fall 2":
                    a = "downslash"; frame = 8f; return;
                case "Quake Land":
                case "Quake Land 2":
                    a = "hardlanding"; frame = Once(RegretTime(clip), 14f, 8); return;
                case "Scream Start":
                    a = "upslash"; frame = Span(Mathf.Clamp01(RegretTime(clip) / ClipLength()), 0, 2); return;
                case "Scream":
                case "Scream 2":
                    a = "upslash"; frame = 8f; return;
                case "Scream End":
                case "Scream End 2":
                    a = "upslash"; frame = Span(Mathf.Clamp01(RegretTime(clip) / ClipLength()), 9, 11); return;
                case "SD Charge Ground":
                    a = "guard"; frame = 4f; return;
                case "SD Dash":
                    a = "lunge"; frame = 4f; return;
                case "SD Hit Wall":
                case "SD Air Brake":
                    a = "lunge"; frame = 8f; return;
                default:
                {
                    float time = RegretTime(clip + "|" + mode);
                    bool calm = clip == "Idle" && mode == Mode.Normal && grounded && target == null && !RegretLowHealth();
                    if (calm)
                    {
                        if (regretNextFlourish < 0f) regretNextFlourish = now + UnityEngine.Random.Range(10f, 20f);
                        if (regretFlourishStart < 0f && time > 2.5f && now >= regretNextFlourish) regretFlourishStart = now;
                        if (regretFlourishStart >= 0f)
                        {
                            float ft = (now - regretFlourishStart) * 12f;
                            if (ft < 12f)
                            {
                                a = "flourish"; frame = ft; return;   // an idle twirl of the saber
                            }
                            regretFlourishStart = -1f;
                            regretNextFlourish = now + UnityEngine.Random.Range(15f, 30f);
                        }
                    }
                    a = RegretLowHealth() ? "lowidle" : "idle";
                    frame = Looping(time, 8f, 9);
                    return;
                }
            }
        }
    }
}
