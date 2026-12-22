using System.Collections.Generic;
using UnityEngine;

namespace CompanionMod
{
    // The Hornet companion (slot type "Hornet"). She is the same companion as the Knight clone underneath (same body,
    // same movement, same hitboxes, same save-based move list), but she wears Hollow Knight's own Hornet: her sprites
    // and her animation clips come from the Hornet boss that is preloaded from Godhome (GG_Hornet_2).
    //
    // Every animation call of the companion goes through PlayAnim / IsAnim / FindClip / PlayAnimFrom. For the Knight
    // those pass straight on. For Hornet the Knight's clip name is translated to one of her clips with ClipFor.
    // If you want a move to look different, change the table below, nothing else.
    public partial class CompanionController
    {
        // Set by CompanionModMain.Spawn before the companion starts.
        internal bool IsHornet;

        // Hornet's art faces left like the Knight's, so the existing flip works. If she turns out to walk backwards in
        // the game, set this to true.
        private const bool HornetArtFacesRight = false;

        private GameObject hornetVisual;
        private tk2dSpriteAnimator hornetAnim;

        // Knight clip name -> Hornet clip name. Names that are not here (and not handled in ClipFor) are skipped for
        // Hornet: the companion keeps going without playing anything.
        private static readonly Dictionary<string, string> HornetClips = new Dictionary<string, string>
        {
            // Standing and moving.
            { "Idle", "Idle" },
            { "Run", "Run" },
            { "Walk", "Run" },
            { "Run To Idle", "Idle" },
            { "Dash To Idle", "Idle" },
            { "Land", "Land" },
            { "Airborne", "Jump" },
            { "Double Jump", "Jump" },
            { "Walljump", "Jump" },
            { "Wall Slide", "Wall Impact" },

            // Hurt.
            { "Recoil", "Stun Air" },
            { "Death", "Death Air" },
            { "Focus", "Counter Stance" },
            { "Parry", "Counter Stance" },

            // Barb throw.
            { "Barb Antic", "Barb Throw Antic" },
            { "Barb Throw", "Barb Throw" },
            { "Barb Recover", "Barb Throw Recover" },

            // Nail.
            { "Slash", "Counter Attack 1" },
            { "SlashAlt", "Counter Attack 2" },
            { "UpSlash", "Counter Attack 2" },
            { "DownSlash", "Counter Attack 1" },

            // Nail arts.
            { "NA Charge", "G Dash Antic Q" },
            { "NA Big Slash", "Counter Attack 1" },
            { "NA Cyclone Start", "Sphere Antic G Q" },
            { "NA Cyclone", "Sphere Attack" },
            { "NA Cyclone End", "Sphere Recover G" },
            { "NA Dash Slash", "G Dash" },

            // Spells.
            { "Fireball Antic", "Throw Antic Q" },
            { "Fireball1 Cast", "Throw" },
            { "Fireball2 Cast", "Throw" },
            { "Quake Antic", "Sphere Antic A" },
            { "Quake Fall", "Sphere Ball" },
            { "Quake Fall 2", "Sphere Ball" },
            { "Quake Land", "Hard Land" },
            { "Quake Land 2", "Hard Land" },
            { "Scream Start", "Sphere Antic G Q" },
            { "Scream", "Sphere Attack" },
            { "Scream 2", "Sphere Attack" },
            { "Scream End", "Sphere Recover G" },
            { "Scream End 2", "Sphere Recover G" },

            // Crystal Heart.
            { "SD Charge Ground", "G Dash Antic" },
            { "SD Dash", "G Dash" },
            { "SD Hit Wall", "Wall Impact" },
            { "SD Air Brake", "A Dash Recover" }
        };

        // The Hornet clip for a Knight clip name, or the empty string when she has none.
        private string ClipFor(string knightName)
        {
            switch (knightName)
            {
                case "Dash":
                case "Shadow Dash":
                    return grounded ? "G Dash" : "A Dash";
                case "Stun":
                    return grounded ? "Stun" : "Stun Air";
            }

            string hornetName;
            return HornetClips.TryGetValue(knightName, out hornetName) ? hornetName : "";
        }

        // ---------------------------------------------------------------- animation calls (Knight and Hornet)

        private void PlayAnim(string clipName)
        {
            if (!IsHornet)
            {
                anim.Play(clipName);
                return;
            }
            string hornetName = ClipFor(clipName);
            if (hornetName.Length > 0 && anim.GetClipByName(hornetName) != null) anim.Play(hornetName);
        }

        private bool IsAnim(string clipName)
        {
            if (!IsHornet) return anim.IsPlaying(clipName);

            // These two are only "go back to Idle" for her, they are never a clip of their own.
            if (clipName == "Run To Idle" || clipName == "Dash To Idle") return false;

            // "Airborne" is her jump clip while rising and her fall clip while dropping.
            if (clipName == "Airborne") return CurrentIs("Jump") || CurrentIs("Fall");

            string hornetName = ClipFor(clipName);
            return hornetName.Length > 0 && CurrentIs(hornetName);
        }

        // True while the clip is the current one, including after a clip that plays once has ended and holds its last frame.
        private bool CurrentIs(string hornetName)
        {
            return anim.CurrentClip != null && anim.CurrentClip.name == hornetName;
        }

        private tk2dSpriteAnimationClip FindClip(string clipName)
        {
            if (!IsHornet) return anim.GetClipByName(clipName);
            string hornetName = ClipFor(clipName);
            return hornetName.Length > 0 ? anim.GetClipByName(hornetName) : null;
        }

        // The Knight's "Airborne" clip starts at frame 0 going up and at frame 5 once falling. Hornet has a clip for each.
        private void PlayAnimFrom(string clipName, int frame)
        {
            if (!IsHornet)
            {
                anim.PlayFromFrame(clipName, frame);
                return;
            }
            if (clipName != "Airborne")
            {
                PlayAnim(clipName);
                return;
            }
            if (frame <= 0)
            {
                if (!CurrentIs("Jump") && anim.GetClipByName("Jump") != null) anim.Play("Jump");
            }
            else if (anim.GetClipByName("Fall") != null)
            {
                anim.Play("Fall");
            }
        }

        // Her clips are often shorter than the Knight's (a one frame slash pose), so the move keeps the Knight's timing.
        private float HornetClipSeconds(float clipSeconds, float fallback)
        {
            return IsHornet ? Mathf.Max(clipSeconds, fallback) : clipSeconds;
        }

        private bool ClipIs(tk2dSpriteAnimationClip clip, string knightName)
        {
            if (clip == null) return false;
            return IsHornet ? clip.name == ClipFor(knightName) : clip.name == knightName;
        }

        // ---------------------------------------------------------------- setup

        // Builds her body: a copy of the preloaded Hornet with everything but the sprite stripped, placed so that her feet
        // stand on the bottom of the Knight clone's collider. The clone's own sprite is switched off.
        private void SetupHornet()
        {
            GameObject prefab = CompanionModMain.HornetPrefab;
            if (prefab == null)
            {
                CompanionModMain.Say("Companion " + (Slot + 1) + ": Hornet is not loaded, using the Knight's look.");
                IsHornet = false;
                return;
            }

            GameObject visual = Instantiate(prefab);   // the preloaded object is inactive, so nothing of hers runs yet
            visual.name = "Hornet Visual";
            StripHornet(visual);

            visual.transform.SetParent(transform, false);
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = new Vector3(HornetArtFacesRight ? -1f : 1f, 1f, 1f);
            visual.layer = prefab.layer;

            hornetAnim = visual.GetComponent<tk2dSpriteAnimator>();
            MeshRenderer hornetRenderer = visual.GetComponent<MeshRenderer>();
            if (hornetAnim == null || hornetRenderer == null || hornetAnim.Library == null)
            {
                CompanionModMain.Say("Companion " + (Slot + 1) + ": Hornet's copy has no sprite, using the Knight's look.");
                Destroy(visual);
                IsHornet = false;
                return;
            }

            // Stand her feet on the bottom of the body: the lowest point of her first Idle frame goes to the collider's floor.
            float spriteBottom = 0f;
            float spriteHeight = 0f;
            tk2dSpriteAnimationClip idle = hornetAnim.GetClipByName("Idle");
            if (idle != null && idle.frames != null && idle.frames.Length > 0 && idle.frames[0].spriteCollection != null)
            {
                tk2dSpriteDefinition def = idle.frames[0].spriteCollection.spriteDefinitions[idle.frames[0].spriteId];
                if (def != null && def.positions != null && def.positions.Length > 0)
                {
                    float min = float.MaxValue, max = float.MinValue;
                    foreach (Vector3 p in def.positions)
                    {
                        if (p.y < min) min = p.y;
                        if (p.y > max) max = p.y;
                    }
                    spriteBottom = min;
                    spriteHeight = max - min;
                }
            }
            float bodyBottom = body.offset.y - body.size.y * 0.5f;
            visual.transform.localPosition = new Vector3(0f, bodyBottom - spriteBottom, 0f);
            visual.SetActive(true);

            // The Knight's own sprite and animator stop; the companion's animation calls now go to Hornet's.
            MeshRenderer ownRenderer = GetComponent<MeshRenderer>();
            if (ownRenderer != null) ownRenderer.enabled = false;
            tk2dSpriteAnimator ownAnimator = GetComponent<tk2dSpriteAnimator>();
            if (ownAnimator != null) ownAnimator.enabled = false;

            hornetVisual = visual;
            anim = hornetAnim;
            meshRenderer = hornetRenderer;
            HideKnightEffects();

            CompanionModMain.Say("Companion " + (Slot + 1) + " is Hornet: " + hornetAnim.Library.clips.Length +
                                 " clips, sprite height " + spriteHeight.ToString("0.00") + " (body " +
                                 body.size.y.ToString("0.00") + "), feet offset " +
                                 (bodyBottom - spriteBottom).ToString("0.00") + ".");
        }

        // Removes everything from the Hornet copy except what draws and animates her.
        private static void StripHornet(GameObject go)
        {
            for (int i = go.transform.childCount - 1; i >= 0; i--)
                DestroyImmediate(go.transform.GetChild(i).gameObject);

            // Components are removed from last to first: a component that another one requires was added before it, so
            // the one that needs it goes first.
            Component[] all = go.GetComponents<Component>();
            for (int i = all.Length - 1; i >= 0; i--)
            {
                Component c = all[i];
                if (c == null) continue;
                string n = c.GetType().Name;
                if (c is Transform || n == "MeshFilter" || n == "MeshRenderer" || n == "tk2dSprite" || n == "tk2dSpriteAnimator") continue;
                DestroyImmediate(c);
            }
        }

        // ---------------------------------------------------------------- Hornet's own abilities
        //
        // The Hornet companion has her own kit and ignores what the player has unlocked of the Knight's:
        //   she always has: dash (her ground and air dash), wall cling and wall jump, the needle throw (in place of
        //   Vengeful Spirit), her sphere spin (in place of the Cyclone Slash), the sphere dive (in place of Desolate
        //   Dive) and the dash thrust.
        //   she never has: Shade Cloak, Monarch Wings, Crystal Heart, Great Slash, Howling Wraiths.

        private bool HasDash(PlayerData pd) { return IsHornet || (!IsRegret && pd.hasDash); }
        private bool HasShadow(PlayerData pd) { return !IsHornet && !IsRegret && pd.hasShadowDash; }
        private bool HasDouble(PlayerData pd) { return !IsHornet && !IsRegret && pd.hasDoubleJump; }
        private bool HasWall(PlayerData pd) { return IsHornet || (!IsRegret && pd.hasWalljump); }
        private bool HasSuper(PlayerData pd) { return !IsHornet && !IsRegret && pd.hasSuperDash; }
        private bool HasCyclone(PlayerData pd) { return IsHornet || (!IsRegret && pd.hasCyclone); }
        private bool HasGreat(PlayerData pd) { return !IsHornet && !IsRegret && pd.hasDashSlash; }
        private bool HasDashSlash(PlayerData pd) { return IsHornet || (!IsRegret && pd.hasUpwardSlash); }
        private int FireballLevel(PlayerData pd) { return IsHornet ? 1 : (IsRegret ? 0 : pd.fireballLevel); }
        private int QuakeLevel(PlayerData pd) { return IsHornet ? 1 : (IsRegret ? 0 : pd.quakeLevel); }
        private int ScreamLevel(PlayerData pd) { return IsHornet ? 0 : (IsRegret ? 0 : pd.screamLevel); }

        // She is quicker than the Knight: faster on the ground, shorter dash and attack cooldowns, a higher jump.
        private const float HornetSpeed = 1.25f;
        private const float HornetJump = 1.08f;
        private const float HornetDashCooldown = 0.45f;
        private const float HornetAttackSpeed = 0.75f;

        private void ApplyHornetStats()
        {
            dashCooldown *= HornetDashCooldown;
            attackCooldown *= HornetAttackSpeed;
            attackDuration *= 0.85f;
            jumpSpeed *= HornetJump;
        }

        // ---------------------------------------------------------------- the Knight's effects stay hidden

        private Renderer[] knightEffects;

        // The hitboxes of the Knight's attacks and spells still do the damage, but nothing of the Knight's own effects is
        // drawn: Hornet's moves get her effects (below) instead.
        private void HideKnightEffects()
        {
            var list = new List<Renderer>();
            foreach (string childName in new[] { "Attacks", "Spells", "SuperDash Damage" })
            {
                Transform t = transform.Find(childName);
                if (t != null) list.AddRange(t.GetComponentsInChildren<Renderer>(true));
            }
            knightEffects = list.ToArray();
        }

        private void LateUpdate()
        {
            UpdateKnightFx();   // heal and double jump particles (CompanionEffects.cs)
            if (IsRegret) UpdateRegret();
            if (!IsHornet) return;

            // Something of the Knight's may switch its renderer back on when it starts, so this runs every frame.
            if (knightEffects != null)
            {
                foreach (Renderer r in knightEffects)
                {
                    if (r != null && r.enabled) r.enabled = false;
                }
            }

            if (followFx != null) followFx.transform.position = FxPosition(body.bounds.center);
        }

        // ---------------------------------------------------------------- Hornet's effects

        private GameObject followFx;

        private Vector3 FxPosition(Vector3 p)
        {
            return new Vector3(p.x, p.y, transform.position.z - 0.02f);
        }

        // A copy of one of Hornet's effect objects (G Dash Effect, Needle, Sphere Ball ...) with only its sprite left. It
        // is returned switched off.
        private static GameObject MakeFx(string childName)
        {
            GameObject prefab = CompanionModMain.HornetPrefab;
            if (prefab == null) return null;
            Transform source = prefab.transform.Find(childName);
            if (source == null) return null;

            GameObject fx = Instantiate(source.gameObject);
            fx.name = "Hornet " + childName;
            fx.transform.SetParent(null, false);
            StripHornet(fx);
            return fx;
        }

        // Plays one of her effect clips at a place. life <= 0 means: until the clip has played once.
        private GameObject PlayFx(string childName, string clipName, Vector3 pos, int dir, float scale, float angle, float life)
        {
            if (CompanionModMain.HornetPrefab == null) return null;   // also used for the Knight clone's parry spark
            try
            {
                GameObject fx = MakeFx(childName);
                if (fx == null) return null;

                fx.transform.position = FxPosition(pos);
                fx.transform.rotation = Quaternion.Euler(0f, 0f, angle);
                Vector3 own = fx.transform.localScale;
                fx.transform.localScale = new Vector3((dir > 0 ? -1f : 1f) * own.x * scale, own.y * scale, 1f);   // her art faces left, like the Knight's
                fx.SetActive(true);

                float seconds = 0.35f;
                tk2dSpriteAnimator a = fx.GetComponent<tk2dSpriteAnimator>();
                if (a != null && a.GetClipByName(clipName) != null)
                {
                    tk2dSpriteAnimationClip clip = a.GetClipByName(clipName);
                    a.Play(clipName);
                    if (clip.fps > 0f && clip.frames != null) seconds = clip.frames.Length / clip.fps + 0.05f;
                }
                Destroy(fx, life > 0f ? life : seconds);
                return fx;
            }
            catch (System.Exception e)
            {
                CompanionModMain.Say("Hornet effect '" + childName + "' failed: " + e.Message);
                return null;
            }
        }

        // An effect that stays on her until StopFollowFx (the sphere).
        private void StartFollowFx(string childName, string clipName, float scale)
        {
            StopFollowFx();
            followFx = PlayFx(childName, clipName, body.bounds.center, facingRight ? 1 : -1, scale, 0f, 30f);
        }

        private void StopFollowFx()
        {
            if (followFx != null) Destroy(followFx);
            followFx = null;
        }

        private void HornetOnSlash(AttackKind kind)
        {
            int dir = facingRight ? 1 : -1;
            Vector3 c = body.bounds.center;
            if (kind == AttackKind.Up) PlayFx("Flash Effect", "Flash", c + new Vector3(0f, 1.6f, 0f), dir, 0.9f, 90f, 0f);
            else if (kind == AttackKind.Down) PlayFx("Flash Effect", "Flash", c + new Vector3(0f, -1.6f, 0f), dir, 0.9f, -90f, 0f);
            else PlayFx("Flash Effect", "Flash", c + new Vector3(dir * 1.5f, 0f, 0f), dir, 0.9f, 0f, 0f);
            HornetSay("slash");
        }

        private void HornetOnDash()
        {
            int dir = (int)Mathf.Sign(dashDir);
            Bounds b = body.bounds;
            if (grounded)
                PlayFx("G Dash Effect", "G Dash Effect", new Vector3(b.center.x - dir * 0.8f, b.min.y + 0.8f, 0f), dir, 0.9f, 0f, 0f);
            else
                PlayFx("A Dash Effect", "Air Dash Effect", new Vector3(b.center.x - dir * 0.8f, b.center.y, 0f), dir, 0.9f, 0f, 0f);
            HornetSfx(grounded ? "G Dash" : "A Dash");
            HornetSay(grounded ? "dash" : "airdash");
        }

        private void HornetOnDashSlash()
        {
            int dir = facingRight ? 1 : -1;
            Bounds b = body.bounds;
            PlayFx("G Dash Effect", "G Dash Effect", new Vector3(b.center.x - dir * 0.8f, b.min.y + 0.8f, 0f), dir, 1.0f, 0f, 0f);
            HornetSfx("G Dash");
            HornetSay("dashslash");
        }

        private void HornetOnSphere()
        {
            StartFollowFx("Sphere Ball", "Sphere Ball", 0.9f);
            HornetSfx("Sphere");
            HornetSay("sphere");
        }

        private void HornetOnQuakeLand()
        {
            StopFollowFx();
            Bounds b = body.bounds;
            int dir = facingRight ? 1 : -1;
            PlayFx("Flash Effect", "Flash", new Vector3(b.center.x, b.min.y + 0.3f, 0f), dir, 1.8f, 0f, 0f);
            PlayFx("G Dash Effect", "G Dash Effect", new Vector3(b.center.x, b.min.y + 0.8f, 0f), 1, 1.0f, 0f, 0f);
            PlayFx("G Dash Effect", "G Dash Effect", new Vector3(b.center.x, b.min.y + 0.8f, 0f), -1, 1.0f, 0f, 0f);
            HornetSfx("Hard Land");
        }

        // The needle throw (in place of Vengeful Spirit): her needle flies straight, goes through enemies and stops at
        // walls, using the clone's fireball code and a hitbox cloned from the Knight's spell hitbox.
        private void SpawnNeedle()
        {
            if (qFallDamage == null) return;
            int dir = facingRight ? 1 : -1;
            int layer = CompanionModMain.SlashLayer;
            Vector3 origin = transform.position + new Vector3(dir * 0.6f, 0f, 0f);

            PlayFx("Throw Effect", "Throw Effect", origin + new Vector3(dir * 0.5f, 0f, 0f), dir, 1f, 0f, 0f);

            GameObject needle = MakeFx("Needle");
            if (needle == null) return;
            needle.name = "CompanionNeedle";
            needle.layer = layer;
            needle.transform.position = origin;
            Vector3 needleOwn = needle.transform.localScale;
            needle.transform.localScale = new Vector3(dir > 0 ? -needleOwn.x : needleOwn.x, needleOwn.y, 1f);

            Rigidbody2D needleBody = needle.AddComponent<Rigidbody2D>();
            needleBody.bodyType = RigidbodyType2D.Kinematic;
            needleBody.gravityScale = 0f;
            needle.AddComponent<CompanionSpellMarker>();

            GameObject hit = Instantiate(qFallDamage.gameObject);
            hit.name = "NeedleHit";
            hit.transform.SetParent(needle.transform, false);
            hit.layer = layer;
            foreach (Collider2D c in hit.GetComponents<Collider2D>()) DestroyImmediate(c);
            CircleCollider2D col = hit.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.7f;

            PlayMakerFSM damageFsm = FSMUtility.LocateFSM(hit, "damages_enemy");
            if (damageFsm != null)
            {
                var damage = damageFsm.FsmVariables.FindFsmInt("damageDealt");
                var direction = damageFsm.FsmVariables.FindFsmFloat("direction");
                var magnitude = damageFsm.FsmVariables.FindFsmFloat("magnitudeMult");
                if (damage != null) damage.Value = NeedleDamage;
                if (direction != null) direction.Value = dir > 0 ? 0f : 180f;
                if (magnitude != null) magnitude.Value = 1f;
            }
            hit.SetActive(true);

            needle.SetActive(true);
            CompanionFireball flight = needle.AddComponent<CompanionFireball>();
            flight.Launch(dir, NeedleSpeed, FireballLife, 0.5f, "Needle", null, hit);
            HornetSfx("Throw");
        }

        private const int NeedleDamage = 15;
        private const float NeedleSpeed = 24f;

        // ---------------------------------------------------------------- her sounds

        private float nextVoiceTime;

        // A voice line for a move, from the matching state of her boss FSM. Not every time for the small moves.
        private void HornetSay(string what)
        {
            if (!IsHornet || Time.time < nextVoiceTime) return;

            string[] states;
            float chance;
            switch (what)
            {
                case "slash": states = new[] { "CA 1", "CA 2", "CA Antic" }; chance = 0.2f; break;
                case "dash": states = new[] { "GDash Antic" }; chance = 0.5f; break;
                case "airdash": states = new[] { "ADash Antic" }; chance = 0.5f; break;
                case "dashslash": states = new[] { "GDash Antic" }; chance = 1f; break;
                case "needle": states = new[] { "Throw Antic", "Throw" }; chance = 1f; break;
                case "sphere": states = new[] { "Sphere Antic G", "Sphere" }; chance = 1f; break;
                case "dive": states = new[] { "Sphere Antic A", "Sphere A" }; chance = 1f; break;
                case "dodge": states = new[] { "Evade Antic", "Evade" }; chance = 0.8f; break;
                case "hurt": states = new[] { "Stun Start", "Dmg Response" }; chance = 1f; break;
                case "jump": states = new[] { "Jump" }; chance = 0.12f; break;
                case "heal": states = new[] { "Flourish" }; chance = 1f; break;
                case "barb": states = new[] { "Barb Antic", "Barb Throw", "Barb?" }; chance = 1f; break;
                case "parry": states = new[] { "Counter Antic", "CA Antic" }; chance = 1f; break;
                default: return;
            }
            if (Random.value > chance) return;

            AudioClip clip = HornetVoice.PickVoice(states) ?? HornetVoice.AnyVoice();
            if (clip == null) return;
            nextVoiceTime = Time.time + 0.9f;
            PlayOnce(clip);
        }

        // A sound effect of hers (not a voice) for a move, in place of the Knight's.
        private void HornetSfx(params string[] states)
        {
            if (!IsHornet) return;
            AudioClip clip = HornetVoice.PickEffect(states);
            if (clip != null) PlayOnce(clip);
        }
    }
}
