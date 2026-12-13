using UnityEngine;

namespace CompanionMod
{
    // Retreating to heal (mortal companions). A companion that is down to half its masks or less while enemies are around
    // does not stand where it is and heal under fire. It runs from the enemy (the boss, if there is one), as far as the
    // floor goes, up to a leash around the player, heals there when nothing dangerous is close, and goes back to
    // fighting once it is almost whole again. If it is cornered with the enemy right on top of it, it fights instead.
    public partial class CompanionController
    {
        private const float RetreatBelow = 0.5f;       // retreat when masks are at or under this share of the maximum
        private const float RetreatUntil = 0.9f;       // and go back to the fight at or over this share
        private const float RetreatSeek = 16f;         // enemies this close are what it runs from
        private const float RetreatFar = 18f;          // far enough from the enemy to start healing
        private const float RetreatLeash = 22f;        // never further than this from the player
        private const float RetreatMaxTime = 40f;

        private bool retreating, retreatArrived;
        private float retreatDir, retreatFromX, retreatStart, nextRetreatCheck, noRetreatUntil;

        internal bool Retreating
        {
            get { return retreating; }
        }

        // Returns true while the companion is retreating (it then ignores targets and follows retreatDir).
        private bool UpdateRetreat(Vector2 pos, Vector2 hp)
        {
            if (!MortalMode || dead || waitingForHero || MaxHealth <= 0)
            {
                StopRetreat();
                return false;
            }

            float now = Time.time;
            Vector2 from;
            if (retreating)
            {
                if (Health >= MaxHealth * RetreatUntil || now - retreatStart > RetreatMaxTime)
                {
                    StopRetreat();
                    return false;
                }
            }
            else
            {
                if (now < noRetreatUntil || Health <= 0 || Health > MaxHealth * RetreatBelow) return false;
                if (mode != Mode.Normal) return false;
                if (!FindDanger(pos, out from)) return false;

                retreating = true;
                retreatArrived = false;
                retreatStart = now;
                retreatFromX = from.x;
                CompanionModMain.Say("Companion " + (Slot + 1) + " retreats to heal (" + Health + "/" + MaxHealth + " masks).");
            }

            // Where the danger is now.
            if (now >= nextRetreatCheck)
            {
                nextRetreatCheck = now + 0.2f;
                if (FindDanger(pos, out from)) retreatFromX = from.x;
            }

            float away = pos.x >= retreatFromX ? 1f : -1f;
            float dist = Mathf.Abs(pos.x - retreatFromX);
            bool leashed = Mathf.Abs(pos.x - hp.x) > RetreatLeash && Mathf.Sign(pos.x - hp.x) == away;
            bool blocked = RetreatBlocked(away);

            if ((blocked || leashed) && dist < HealSafeRange + 1f)
            {
                // Nowhere left to run and the enemy is right here: fight on for a while.
                StopRetreat();
                noRetreatUntil = now + 6f;
                CompanionModMain.Say("Companion " + (Slot + 1) + " is cornered and fights on.");
                return false;
            }

            retreatArrived = dist >= RetreatFar || blocked || leashed;
            retreatDir = retreatArrived ? 0f : away;
            return true;
        }

        private void StopRetreat()
        {
            retreating = false;
            retreatArrived = false;
            retreatDir = 0f;
        }

        // The enemy to run from: the target (a boss, wherever it is), or the closest dangerous thing nearby.
        private bool FindDanger(Vector2 pos, out Vector2 from)
        {
            if (target != null && TargetValid())
            {
                from = TargetBounds().center;
                return true;
            }
            return FindThreat(pos, RetreatSeek, ThreatLayerMask, out from);
        }

        // A wall too tall to jump, or a drop, in the way of running.
        private bool RetreatBlocked(float away)
        {
            Bounds b = body.bounds;
            Vector2 d = new Vector2(away, 0f);
            float ahead = b.extents.x + 0.6f;
            if (Physics2D.Raycast(new Vector2(b.center.x, b.min.y + 1.7f), d, ahead, TerrainMask)) return true;

            Vector2 probe = new Vector2(b.center.x + away * (b.extents.x + 0.8f), b.min.y + 0.2f);
            return grounded && !Physics2D.Raycast(probe, Vector2.down, 6f, TerrainMask);
        }
    }
}
