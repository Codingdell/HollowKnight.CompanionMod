using HutongGames.PlayMaker;
using UnityEngine;

namespace CompanionMod
{
    // Mortal mode (menu: Companion health). A mortal companion has as many masks as the player, loses them to enemy
    // hits, dodges incoming attacks, heals when it is safe, and dies at zero masks. A dead companion comes back
    // when the player rests at a bench. An immortal companion (the default) only staggers, as before.
    public partial class CompanionController
    {
        private const float DodgeRange = 3.2f;       // enemy attacks closer than this are dodged (a bit more in the Radiance fight)
        private const float DodgeChance = 0.75f;
        private const float DodgeCooldown = 1.1f;
        private const float HealCooldown = 1.2f;
        private const float HealSafeRange = 8f;      // nothing dangerous this close while healing
        private const float HealMaxPlayerDistance = 10f;
        private const float DeathTime = 1.4f;
        private const int AttackLayerMask = 1 << 17;                // enemy attacks and projectiles
        private const int ThreatLayerMask = (1 << 11) | (1 << 17);  // enemy bodies and attacks
        private static readonly Collider2D[] ThreatBuffer = new Collider2D[32];

        public int Health { get; private set; }
        public int MaxHealth { get; private set; }

        private bool dead;
        private float deathStart, nextDodgeTime, nextHealTime, healEnd;
        private bool wasAtBench;

        internal static bool MortalMode
        {
            get { return CompanionModMain.Cfg.Mortal == 1; }
        }

        internal static bool MortalModeOn
        {
            get { return MortalMode; }
        }

        private CompanionMasks masks;

        // Whether the mask row may be shown at all: the companion is here and alive.
        internal bool MaskRowAvailable
        {
            get { return !dead && !waitingForHero && MaxHealth > 0; }
        }

        // Just above the companion's head.
        internal Vector3 HeadPoint
        {
            get
            {
                Bounds b = body.bounds;
                return new Vector3(b.center.x, b.max.y, transform.position.z);
            }
        }

        private void FlashMasks()
        {
            if (masks != null) masks.Flash();
        }

        private void ResetHealth()
        {
            PlayerData pd = PlayerData.instance;
            MaxHealth = Mathf.Max(1, pd != null ? pd.maxHealth : 5);
            Health = MaxHealth;
        }

        // Called every frame (also while the companion is away or dead): a bench rest brings everyone back.
        private void UpdateBench()
        {
            if (MortalMode && MaxHealth <= 0) ResetHealth();
            if (masks == null && MortalMode) masks = gameObject.AddComponent<CompanionMasks>();

            PlayerData pd = PlayerData.instance;
            bool atBench = pd != null && pd.atBench;
            if ((atBench && !wasAtBench) || (dead && !MortalMode))
            {
                bool wasDead = dead;
                ResetHealth();
                dead = false;
                if (wasDead) CompanionModMain.Say("Companion " + (Slot + 1) + " is back (" + Health + " masks).");
                FlashMasks();
            }
            wasAtBench = atBench;
        }

        // Called by the hurtbox after a hit that landed (the stagger was not ignored).
        internal void TakeDamage(int damage)
        {
            if (!MortalMode || dead) return;
            if (MaxHealth <= 0) ResetHealth();
            int lost = Mathf.Max(1, damage);
            Health = Mathf.Max(0, Health - lost);
            FlashMasks();
            CompanionModMain.Say("Companion " + (Slot + 1) + " was hit: " + Health + "/" + MaxHealth + " masks.");
            if (Health <= 0) Die();
        }

        private void Die()
        {
            dead = true;
            deathStart = Time.time;
            CancelHeal();
            CancelCurrentAttack();
            CancelArt();
            CancelSpell(false);
            CancelSuperDash();
            bouncing = false;
            pendingDashSlash = false;
            jumping = false;
            doubleJumping = false;
            ResetWallState();
            target = null;
            targetHm = null;
            bossMode = false;
            navPath = null;
            trailActive = false;
            mode = Mode.Normal;
            rb.gravityScale = gravity;
            rb.velocity = Vector2.zero;
            StopFootsteps();
            if (sTakeHit != null && !IsHornet) sTakeHit.Play();
            nextVoiceTime = 0f;
            HornetSay("hurt");
            PlayAnim(FindClip("Death") != null ? "Death" : "Stun");
            CompanionModMain.Say("Companion " + (Slot + 1) + " died. It returns when you rest at a bench.");
        }

        // The death animation plays, then the companion leaves the scene (the normal "waiting" state, which only a
        // revival ends).
        private void StepDeath()
        {
            rb.velocity = new Vector2(0f, rb.velocity.y);
            if (Time.time - deathStart >= DeathTime) EnterWaiting();
        }

        // A hostile hitbox near a point. Returns where the closest one is.
        private static bool FindThreat(Vector2 center, float radius, int layers, out Vector2 where)
        {
            where = Vector2.zero;
            int count = Physics2D.OverlapCircleNonAlloc(center, radius, ThreatBuffer, layers);
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                Collider2D c = ThreatBuffer[i];
                if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) continue;
                if (ThreatDamage(c.gameObject) <= 0) continue;

                Vector2 p = c.bounds.center;
                float d = (p - center).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    where = p;
                    found = true;
                }
            }
            return found;
        }

        // Damage an object would do to the Knight (0 for spikes, acid and other hazards, and for harmless objects).
        private static int ThreatDamage(GameObject go)
        {
            int damage, hazard;
            if (FSMUtility.ContainsFSM(go, "damages_hero"))
            {
                PlayMakerFSM fsm = FSMUtility.LocateFSM(go, "damages_hero");
                damage = FSMUtility.GetInt(fsm, "damageDealt");
                hazard = FSMUtility.GetInt(fsm, "hazardType");
            }
            else
            {
                DamageHero dh = go.GetComponent<DamageHero>();
                if (dh == null) return 0;
                damage = dh.damageDealt;
                hazard = dh.hazardType;
            }
            return hazard > 1 ? 0 : damage;
        }

        // Dodging: an enemy attack close by is avoided with a dash (a Shade Cloak dash passes through it) or, for a
        // low attack, a jump. Enemy bodies are not dodged, or the companion could never fight up close.
        private bool TryDodge(PlayerData pd, Vector2 pos)
        {
            // Hornet dodges whether the companions are mortal or not, from further away, almost every time, and
            // again sooner.
            bool hornet = IsHornet;
            if ((!MortalMode && !hornet) || dead || mode != Mode.Normal) return false;
            float now = Time.time;
            if (now < nextDodgeTime || now < invulUntil || wallSliding || wallLocked || bouncing) return false;

            float cooldown = hornet ? DodgeCooldown * 0.4f : DodgeCooldown;
            Vector2 where;
            if (!FindThreat(pos, (DodgeRange + (VoidScene ? 0.8f : 0f)) * (hornet ? 1.5f : 1f), AttackLayerMask, out where))
            {
                nextDodgeTime = now + 0.1f;
                return false;
            }
            if (Random.value > (hornet ? 0.95f : DodgeChance))
            {
                nextDodgeTime = now + 0.5f;
                return false;
            }

            float away = where.x >= pos.x ? -1f : 1f;
            // From straight above or below: the side is picked, toward the player when that way is clear.
            if (VoidScene && Mathf.Abs(where.x - pos.x) < 0.9f) away = DodgeSide(pos);
            if (HasDash(pd) && now >= nextDashTime && (grounded || !airDashed) && DashPathClear(body.bounds, away))
            {
                nextDodgeTime = now + cooldown;
                bool shadow = HasShadow(pd) && now >= nextShadowTime;
                HornetSay("dodge");
                StartDash(away, shadow, false);
                return true;
            }

            nextDodgeTime = now + cooldown;
            if (grounded && !jumping && where.y < pos.y + 0.8f) StartJump();   // hop over a low attack
            return false;
        }

        // Healing: stand still and focus for one mask when hurt, nothing dangerous is close and the player is near.
        private bool TryHeal(PlayerData pd, Vector2 pos, Vector2 hp)
        {
            if (!MortalMode || dead || mode != Mode.Normal) return false;
            if (MaxHealth <= 0) ResetHealth();
            if (Health >= MaxHealth) return false;
            float now = Time.time;
            if (now < nextHealTime || now < invulUntil) return false;
            if (!grounded || attacking || wallSliding || wallLocked || bouncing) return false;
            if (retreating && !retreatArrived) return false;   // run first, heal when far from the enemy
            if (Vector2.Distance(pos, hp) > (retreating ? RetreatLeash + 6f : HealMaxPlayerDistance)) return false;

            Vector2 where;
            if (FindThreat(pos, HealSafeRange, ThreatLayerMask, out where))
            {
                nextHealTime = now + 0.5f;
                return false;
            }

            mode = Mode.Heal;
            HornetSay("heal");
            healEnd = now + HealStep;
            rb.velocity = new Vector2(0f, rb.velocity.y);
            StopFootsteps();
            PlayAnim(FindClip("Focus") != null ? "Focus" : "Idle");
            return true;
        }

        private void StepHeal()
        {
            rb.velocity = new Vector2(0f, rb.velocity.y);
            if (!grounded)
            {
                CancelHeal();
                return;
            }
            if (Time.time < healEnd)
            {
                // The focus pose repeats for as long as the heal takes.
                if (FindClip("Focus") != null && !IsAnim("Focus")) PlayAnim("Focus");
                return;
            }

            Health = Mathf.Min(MaxHealth, Health + 1);
            FlashMasks();
            CompanionModMain.Say("Companion " + (Slot + 1) + " healed: " + Health + "/" + MaxHealth + " masks.");

            // One focus keeps going mask after mask until the companion is whole, something dangerous shows up, or
            // the player leaves.
            Vector2 where;
            Vector2 pos = transform.position;
            Transform heroT = HeroController.SilentInstance != null ? HeroController.SilentInstance.transform : null;
            bool playerNear = heroT != null && Vector2.Distance(pos, heroT.position) <= (retreating ? RetreatLeash + 6f : HealMaxPlayerDistance);
            bool safe = !FindThreat(pos, HealSafeRange, ThreatLayerMask, out where);
            if (Health < MaxHealth && playerNear && safe)
            {
                healEnd = Time.time + HealStep;
                return;
            }

            mode = Mode.Normal;
            nextHealTime = Time.time + (Health < MaxHealth ? 1f : HealCooldown);
            PlayAnim("Idle");
        }

        // Time for one mask, so that a full heal takes the "Heal time" of the menu (7 seconds by default) whatever the
        // number of masks is.
        private float HealStep
        {
            get
            {
                float full = Mathf.Clamp(CompanionModMain.Cfg.HealSeconds, 1, 60);
                if (CompanionCharms.Active(Slot, CompanionCharms.QuickFocus)) full *= 0.66f;   // Quick Focus
                return full / (float)Mathf.Max(1, MaxHealth);
            }
        }

        // Stops a focus (a hit, a fall, a scene change).
        private void CancelHeal()
        {
            if (mode != Mode.Heal) return;
            mode = Mode.Normal;
            nextHealTime = Time.time + 2f;
        }
    }
}
