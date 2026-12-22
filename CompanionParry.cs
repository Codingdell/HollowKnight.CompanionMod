using UnityEngine;

namespace CompanionMod
{
    // Parrying (all companions). When an enemy attack comes close, a companion sometimes stops, raises its guard and
    // meets the attack instead of dodging it. A hit that lands inside the guard does nothing, sparks, and counts as one
    // parry. How many hits in a row a guard can take is rolled each time: none (it cannot parry this one), one, two, or
    // all of them (a whole combo). When the guard is spent, or no more hits come, the companion answers at once with a
    // riposte that does double damage. A guard that nothing hits ends with a short moment of being open. The menu
    // setting "Companion parry" turns it off or changes how often a companion tries. The Knight clone swings its nail,
    // Hornet takes her own counter stance, and she is better at it.
    public partial class CompanionController
    {
        private const float ParryRange = 3.0f;          // enemy attacks closer than this can be parried
        private const float ParryChance = 0.3f;         // Knight clone, at the "Normal" setting
        private const float ParryChanceHornet = 0.6f;
        private const float ParryCooldown = 2.5f;
        private const float ParryWindow = 0.45f;        // seconds the guard waits for the first hit
        private const float ParryChainWindow = 0.7f;    // seconds it waits for the next hit of a combo
        private const float ParryAllMax = 4f;           // an "all hits" guard drops after this long
        private const float ParryRecover = 0.3f;        // seconds of being open after a guard that nothing hit
        private const float ParryGrace = 0.5f;          // after the last parry, the rest of that attack does nothing
        private const float ParryHitGap = 0.2f;         // one attack touches the hurtbox for several frames: one parry
        private const float RiposteTime = 1.0f;         // the riposte must start within this time to count double

        private float nextParryTime, parryStart, parryEnd, parryRecoverEnd, parryGraceUntil, riposteUntil;
        private bool parryInWindow, riposteQueued;
        private int parryChain, parrySuccesses, perfectParries;

        private static AudioClip tinkClip;
        private static bool tinkSearched;

        // True while the guard is up.
        private bool Guarding
        {
            get { return mode == Mode.Parry && parryInWindow; }
        }

        // How many hits in a row this guard can take. 0 = it cannot parry this time.
        private int RollParryChain()
        {
            float none = IsHornet ? 0.08f : (IsRegret ? 0.05f : 0.20f);
            float one = IsHornet ? 0.22f : (IsRegret ? 0.30f : 0.40f);
            float two = IsHornet ? 0.30f : (IsRegret ? 0.30f : 0.25f);
            float r = Random.value;
            if (r < none) return 0;
            r -= none;
            if (r < one) return 1;
            r -= one;
            if (r < two) return 2;
            return 99;
        }

        private bool TryParry(Vector2 pos)
        {
            float factor = CompanionModMain.ParryFactor;
            if (factor <= 0f) return false;
            if (waitingForHero || dead || mode != Mode.Normal) return false;
            if (attacking || !grounded || wallSliding || wallLocked || bouncing) return false;
            float now = Time.time;
            if (now < nextParryTime || now < invulUntil) return false;

            float range = IsHornet ? ParryRange * 1.3f : ParryRange;
            Vector2 where;
            if (!FindThreat(pos, range, AttackLayerMask, out where)) return false;

            float chance = Mathf.Min(0.9f, (IsHornet ? ParryChanceHornet : (IsRegret ? RegretParryChance : ParryChance)) * factor);
            int chain = Random.value > chance ? 0 : RollParryChain();
            if (chain <= 0)
            {
                nextParryTime = now + 0.8f;   // not this one; a dodge may still happen
                return false;
            }

            nextParryTime = now + (IsHornet ? ParryCooldown * 0.55f : ParryCooldown);
            CancelHeal();
            Face(where.x > pos.x);
            mode = Mode.Parry;
            parryInWindow = true;
            parryChain = chain;
            parrySuccesses = 0;
            parryStart = now;
            parryEnd = now + (IsHornet || IsRegret ? ParryWindow * 1.3f : ParryWindow);
            rb.velocity = new Vector2(0f, rb.velocity.y);
            StopFootsteps();
            PlayAnim(IsHornet ? "Parry" : "Slash");   // the nail swing for the Knight, the counter stance for Hornet
            return true;
        }

        private void StepParry()
        {
            rb.velocity = new Vector2(0f, rb.velocity.y);
            if (!grounded)
            {
                EndParry();
                return;
            }

            float now = Time.time;
            if (parryInWindow)
            {
                if (now < parryEnd && now - parryStart < ParryAllMax) return;
                if (parrySuccesses > 0)
                {
                    FinishParry();                     // no more hits came: answer the ones that were parried
                    return;
                }
                parryInWindow = false;                 // nothing came: a moment of being open
                parryRecoverEnd = now + ParryRecover;
                PlayAnim("Idle");
                return;
            }
            if (now >= parryRecoverEnd) EndParry();
        }

        private void EndParry()
        {
            if (mode == Mode.Parry) mode = Mode.Normal;
            parryInWindow = false;
        }

        // The guard is over after at least one parry: the other hits of the attack do nothing for a moment, then the riposte.
        private void FinishParry()
        {
            parryGraceUntil = Time.time + ParryGrace;
            riposteUntil = Time.time + RiposteTime;
            riposteQueued = true;
            EndParry();
        }

        // Called when the companion is hit while guarding. The hit does nothing.
        private void OnParried(bool attackerOnRight)
        {
            Face(attackerOnRight);
            Vector3 c = body.bounds.center;
            int dir = attackerOnRight ? 1 : -1;
            PlayFx("Counter Flash", "Hornet Flash", c + new Vector3(dir * 0.9f, 0.2f, 0f), dir, 1.2f, 0f, 0f);

            AudioClip tink = TinkClip();
            if (tink != null) PlayOnce(tink);
            HornetSay("parry");

            parrySuccesses++;
            parryChain--;
            RegretParryHeal();
            CompanionModMain.Say("Companion " + (Slot + 1) + " parried an attack (" + parrySuccesses + " so far" +
                                 (parryChain > 0 && parryChain < 50 ? ", can take " + parryChain + " more" : "") + ").");

            if (parryChain > 0 && Time.time - parryStart < ParryAllMax)
            {
                // The guard holds for the next hit of the combo. Frames of this same hit do not count again.
                parryGraceUntil = Time.time + ParryHitGap;
                parryEnd = Time.time + ParryChainWindow;
                return;
            }
            FinishParry();
        }

        // The "Perfect" parry setting: an enemy hit that would land is parried instead. The companion is not staggered and
        // keeps doing what it was doing; there is a spark and a tink, the rest of that attack does nothing, and a riposte
        // follows when the companion is free to swing.
        private void PerfectParryHit(bool attackerOnRight)
        {
            float now = Time.time;
            Vector3 c = body.bounds.center;
            int dir = attackerOnRight ? 1 : -1;
            if (mode == Mode.Normal && !attacking) Face(attackerOnRight);
            PlayFx("Counter Flash", "Hornet Flash", c + new Vector3(dir * 0.9f, 0.2f, 0f), dir, 1.2f, 0f, 0f);

            AudioClip tink = TinkClip();
            if (tink != null) PlayOnce(tink);
            HornetSay("parry");

            parryGraceUntil = now + ParryGrace;
            if (!attacking)
            {
                riposteUntil = now + RiposteTime;
                riposteQueued = true;
            }

            perfectParries++;
            RegretParryHeal();
            if (perfectParries <= 3 || perfectParries % 10 == 0)
                CompanionModMain.Say("Companion " + (Slot + 1) + " parried an attack perfectly (" + perfectParries + " so far).");
        }

        // The slash that answers a parry (started from the normal update, not from the physics callback of the hit).
        private bool TryRiposte()
        {
            if (!riposteQueued) return false;
            riposteQueued = false;
            if (dead || mode != Mode.Normal) return false;
            nextAttackTime = 0f;
            StartAttack(AttackKind.Side);
            return true;
        }

        // A metal "tink" for a parry: the first sound the game has with that in its name. What was found is logged once.
        private static AudioClip TinkClip()
        {
            if (!tinkSearched)
            {
                tinkSearched = true;
                AudioClip best = null, clash = null;
                string seen = "";
                foreach (AudioClip c in Resources.FindObjectsOfTypeAll<AudioClip>())
                {
                    if (c == null) continue;
                    string n = c.name.ToLowerInvariant();
                    bool tink = n.Contains("tink");
                    bool clashName = n.Contains("nail_clash") || n.Contains("clash");
                    if (!tink && !clashName) continue;
                    if (seen.Length < 400) seen += " " + c.name;
                    if (tink && best == null) best = c;
                    else if (clashName && clash == null) clash = c;
                }
                tinkClip = best != null ? best : clash;
                CompanionModMain.Say("Parry sound: " + (tinkClip != null ? tinkClip.name : "none found") + " (candidates:" + seen + ").");
            }
            return tinkClip;
        }
    }
}
