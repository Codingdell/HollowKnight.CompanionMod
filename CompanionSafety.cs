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

        // ---------------------------------------------------------------- 1.3.1: companions that keep falling

        // Reported on a new game: the companions "won't stop falling" in the first room. The cause could not be seen from the
        // report, so this is a set of safeguards that hold whatever the cause is, and a log line that shows it next time:
        //  - companions come out when the player is standing (or hanging on a wall) or has the floor a few units below him,
        //    not while he is still high up in a drop into the room (after 6 seconds they come out anyway);
        //  - they are put down where there is ground, not over a gap;
        //  - one that has been falling for 5 seconds while the player stands, or 15 seconds whatever he does, is brought back;
        // The Radiance arenas keep their own rescue and are not touched by the last point.
        private const float SettleLimit = 6f;
        private const float FallRescueSeconds = 5f;
        private const float FallRescueMax = 15f;

        private float settleStart = -1f;
        private float fallSince = -1f;
        private bool fallLogged;

        private bool HeroSettled()
        {
            if (hero.cState.onGround || hero.cState.wallSliding) return true;
            if (PlayerPose() != null) return true;
            // Still in the air but the floor is a few units below: they come out now and land with him, so a long drop into
            // a room does not keep them hidden until he lands.
            if (Physics2D.Raycast(hero.transform.position, Vector2.down, 4f, TerrainMask).collider != null) return true;
            return settleStart >= 0f && Time.time - settleStart > SettleLimit;
        }

        // Behind the player as before, but only where there is ground a few units down; otherwise nearer, and in the end
        // at the player's own spot.
        private Vector3 SafeSpot(Vector3 hp, float side, float away)
        {
            float[] tries = { away, away * 0.5f, 0.3f };
            for (int i = 0; i < tries.Length; i++)
            {
                float x = hp.x + side * tries[i];
                RaycastHit2D ground = Physics2D.Raycast(new Vector2(x, hp.y + 0.3f), Vector2.down, 4f, TerrainMask);
                if (ground.collider != null) return new Vector3(x, hp.y + 0.3f, hp.z + 0.01f);
            }
            return new Vector3(hp.x, hp.y + 0.3f, hp.z + 0.01f);
        }

        // True when the companion was brought back, and the rest of the physics step is skipped.
        private bool TrackFall(Vector2 hp)
        {
            bool falling = mode == Mode.Normal && !attacking && !grounded && !wallSliding && rb.velocity.y < -3f;
            if (!falling)
            {
                fallSince = -1f;
                fallLogged = false;
                return false;
            }
            if (fallSince < 0f)
            {
                fallSince = Time.time;
                return false;
            }

            float t = Time.time - fallSince;
            if (t > 2.5f && !fallLogged)
            {
                fallLogged = true;
                LogFall(t, hp);
            }
            if (VoidScene) return false;

            bool playerStanding = hero.cState.onGround;
            if (!((playerStanding && t > FallRescueSeconds) || t > FallRescueMax)) return false;

            nextRescueTime = Time.time + 1f;
            CompanionModMain.Say("Companion " + (Slot + 1) + " had been falling for " + t.ToString("0.0") + " s and is brought back.");
            Teleport();
            return true;
        }

        private void LogFall(float t, Vector2 hp)
        {
            GameManager gm = GameManager.instance;
            Rigidbody2D hrb = hero.GetComponent<Rigidbody2D>();
            Vector2 c = body.bounds.center;
            RaycastHit2D below = Physics2D.Raycast(new Vector2(c.x, body.bounds.min.y), Vector2.down, 80f, TerrainMask);
            CompanionModMain.Say("Companion " + (Slot + 1) + (IsHornet ? " (Hornet)" : "") + " has been falling for " + t.ToString("0.0") +
                                 " s in " + (gm != null ? gm.sceneName : "?") + ": at " + c + ", speed " + rb.velocity.y.ToString("0.0") +
                                 ", gravity " + rb.gravityScale.ToString("0.00") + ", simulated " + rb.simulated + ", body " + rb.bodyType +
                                 ", ground below " + (below.collider != null ? below.distance.ToString("0.0") + " (" + below.collider.name + ")" : "none within 80") +
                                 ". Player at " + hp + ", on ground " + hero.cState.onGround + ", transitioning " + hero.cState.transitioning +
                                 ", accepting input " + hero.acceptingInput + ", speed " + (hrb != null ? hrb.velocity.y.ToString("0.0") : "?") + ".");
        }

        // Reported with a picture: companions standing on the floor in their fall pose. The pose comes from the "grounded"
        // flag, which is set in the physics step; when that flag is wrong (or not updated) the pose is wrong with it. So the
        // body is looked at directly: not moving up or down, ground within 0.2 units under the feet, for a quarter of a
        // second -> it is standing, whatever the flag says, and the pose is the standing one. What the flags said at that
        // moment is written to ModLog.txt once. (Hornet has her own check, see TrackStuckPose.)
        private float restSince = -1f;
        private bool restingOnGround;
        private bool rawGrounded;
        private bool restLogged;

        private void TrackResting()
        {
            bool candidate = !IsHornet && !rawGrounded && mode == Mode.Normal && !attacking && !wallSliding &&
                             Mathf.Abs(rb.velocity.y) < 0.3f;
            if (!candidate)
            {
                restSince = -1f;
                restingOnGround = false;
                return;
            }

            Bounds b = body.bounds;
            RaycastHit2D under = Physics2D.BoxCast(new Vector2(b.center.x, b.min.y + 0.03f), new Vector2(b.size.x * 0.8f, 0.06f),
                                                   0f, Vector2.down, 0.2f, TerrainMask);
            if (under.collider == null)
            {
                restSince = -1f;
                restingOnGround = false;
                return;
            }
            if (restSince < 0f) restSince = Time.time;
            if (Time.time - restSince < 0.25f) return;

            restingOnGround = true;
            if (!restLogged)
            {
                restLogged = true;
                GameManager gm = GameManager.instance;
                CompanionModMain.Say("Companion " + (Slot + 1) + " stood on the ground in its fall pose in " + (gm != null ? gm.sceneName : "?") +
                                     ": game state " + (gm != null ? gm.gameState.ToString() : "?") + ", grounded flag " + grounded +
                                     ", jumping " + jumping + ", ground " + under.distance.ToString("0.00") + " under the feet (" + under.collider.name +
                                     "), speed " + rb.velocity + ", gravity " + rb.gravityScale.ToString("0.00") + ", clip " +
                                     (anim != null && anim.CurrentClip != null ? anim.CurrentClip.name : "none") + ". Standing pose shown.");
            }
        }

        // Written when a companion comes out while the player is in the air (he never landed within 6 seconds, or he is in a
        // pose that lets them out): the first few times in a session, to see what the room was like.
        private static int releaseLogs;

        private void LogRelease()
        {
            if (hero.cState.onGround || releaseLogs >= 6) return;
            releaseLogs++;
            GameManager gm = GameManager.instance;
            Rigidbody2D hrb = hero.GetComponent<Rigidbody2D>();
            CompanionModMain.Say("Companion " + (Slot + 1) + " came out while the player was not on the ground, in " + (gm != null ? gm.sceneName : "?") +
                                 ": player at " + (Vector2)hero.transform.position + ", speed " + (hrb != null ? hrb.velocity.y.ToString("0.0") : "?") +
                                 ", accepting input " + hero.acceptingInput + ", game state " + (gm != null ? gm.gameState.ToString() : "?") + ".");
        }

    }
}
