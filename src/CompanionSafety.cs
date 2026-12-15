using UnityEngine;

namespace CompanionMod
{
    // 1.3.0: for the Radiance fight, companions notice enemies higher up and lower down, dodge from every direction,
    // and are kept out of the void. Everywhere else the detection is the same as before 1.3.0.
    public partial class CompanionController
    {
        // ---------------------------------------------------------------- wider detection

        // In the Radiance fight enemies are noticed inside a box around the player and (for the chase) a box around
        // the companion. Both reach well above and below, since that fight is not only on the ground. Everywhere
        // else the old circles are used.
        private const float OldAggroRadius = 9f;
        private const float OldChaseLeash = 18f;
        private const float AggroX = 13f;
        private const float AggroUp = 12f;
        private const float AggroDown = 12f;
        private const float ChaseX = 24f;
        private const float ChaseUp = 18f;
        private const float ChaseDown = 18f;

        private static bool InBox(Vector2 from, Vector2 p, float x, float up, float down)
        {
            float dy = p.y - from.y;
            return Mathf.Abs(p.x - from.x) <= x && dy <= up && dy >= -down;
        }

        // Is an enemy close enough to the player to be noticed? (extra widens it a little for an enemy already chosen)
        private static bool InAggro(Vector2 hp, Vector2 center, float extra)
        {
            if (VoidScene) return InBox(hp, center, AggroX + extra, AggroUp + extra, AggroDown + extra);
            return Vector2.Distance(center, hp) <= OldAggroRadius + extra;
        }

        // Is it close enough to the companion to be chased? (dist is the straight distance)
        private static bool InChase(Vector2 pos, Vector2 center, float dist)
        {
            if (VoidScene) return InBox(pos, center, ChaseX, ChaseUp, ChaseDown);
            return dist <= OldChaseLeash;
        }

        // Extra distance counted against an enemy the companion can hardly get at, so a reachable enemy is picked
        // first. High above is fine for a companion that can throw something.
        private float ReachPenalty(Vector2 center)
        {
            if (!VoidScene) return 0f;
            PlayerData pd = PlayerData.instance;
            float dy = center.y - body.bounds.min.y;
            float up = (pd != null && HasDouble(pd)) ? 7f : 4.5f;
            bool ranged = IsHornet || (pd != null && FireballLevel(pd) > 0);
            if (dy > up) return ranged ? 3f : 14f;
            if (dy < -9f) return 14f;
            return 0f;
        }

        private float futileTime;

        // An ordinary enemy the companion stands next to but cannot reach (high above it) is dropped after a while,
        // so the companion looks for another one instead of staring up at it.
        private void CheckFutile(float gapX, float gapY, float dt)
        {
            if (!VoidScene || bossMode || attacking || target == null)
            {
                futileTime = 0f;
                return;
            }
            if (!(gapX <= EngageGap + 1.5f && gapY > 3.5f))
            {
                futileTime = 0f;
                return;
            }
            futileTime += dt;
            if (futileTime < 3f) return;

            futileTime = 0f;
            ignored = target;
            ignoreUntil = Time.time + 5f;
            target = null;
            targetHm = null;
        }

        // ---------------------------------------------------------------- void arenas

        private static string voidLoggedScene = "";

        // Arenas where falling off a platform means falling out of the arena. The scene name is logged once, so
        // other arenas can be added to this list from the log.
        internal static bool VoidScene
        {
            get
            {
                GameManager gm = GameManager.instance;
                string s = gm != null ? gm.sceneName : null;
                if (string.IsNullOrEmpty(s)) return false;

                bool isVoid = s.IndexOf("Radiance", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                              s.IndexOf("Dream_Final", System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (isVoid && voidLoggedScene != s)
                {
                    voidLoggedScene = s;
                    CompanionModMain.Say("Void arena '" + s + "': companions stop at edges and are brought back if they fall.");
                }
                return isVoid;
            }
        }

        // Is there nothing to stand on just past the companion's feet in this direction?
        private bool EdgeAhead(float dir, float lookAhead)
        {
            Bounds b = body.bounds;
            Vector2 origin = new Vector2(b.center.x + dir * (b.extents.x + lookAhead), b.min.y + 0.4f);
            return !Physics2D.Raycast(origin, Vector2.down, 3.5f, TerrainMask);
        }

        // A dash that would end over nothing is not taken in a void arena.
        private bool LandingSafe(Bounds b, float dir)
        {
            if (!VoidScene) return true;
            float dist = dashSpeed * dashTime;
            Vector2 origin = new Vector2(b.center.x + dir * dist, b.min.y + 0.4f);
            return Physics2D.Raycast(origin, Vector2.down, 6f, TerrainMask);
        }

        // The player is on the far side of the gap and about level: jumping across is the point.
        private bool PlayerAcross(float dir, Vector2 pos, Vector2 hp)
        {
            return target == null && Mathf.Sign(hp.x - pos.x) == dir && Mathf.Abs(hp.x - pos.x) > 2.5f && hp.y > pos.y - 2.5f;
        }

        // In a void arena a companion stops at an edge instead of walking off it. A planned route (the player's own
        // jumps, the route finder) is allowed to go to an edge on purpose.
        private bool StopAtEdge(float dir, Vector2 pos, Vector2 hp)
        {
            if (!VoidScene || dir == 0f || !grounded || jumping || mode != Mode.Normal) return false;
            if (navActive || trailActive) return false;
            return EdgeAhead(dir, 0.5f) && !PlayerAcross(dir, pos, hp);
        }

        private float nextRescueTime;

        // A companion falling with nothing to land on (the platforms went away, or it stepped off) is brought back to
        // the player. In a void arena it also counts as lost when it has dropped well below the player.
        private bool NeedsRescue(Vector2 pos, Vector2 hp)
        {
            if (Time.time < nextRescueTime) return false;
            if (grounded || rb.velocity.y > -5f) return false;
            if (hp.y - pos.y < 3f) return false;

            bool floor = Physics2D.Raycast(new Vector2(pos.x, body.bounds.min.y), Vector2.down, 40f, TerrainMask);
            if (!floor) return true;
            return VoidScene && hp.y - pos.y > 8f;
        }

        // Which way to dash away from an attack coming from straight above or below: toward the player when that
        // way is clear, otherwise the other way.
        private float DodgeSide(Vector2 pos)
        {
            float toward = (hero != null && hero.transform.position.x >= pos.x) ? 1f : -1f;
            if (DashPathClear(body.bounds, toward)) return toward;
            return -toward;
        }
    }
}
