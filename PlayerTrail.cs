using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace CompanionMod
{
    internal enum TrailKind { Ground, Jump, Air, DoubleJump, Dash, WallSlide, WallJump }

    // One footprint of the player's route.
    internal struct TrailPoint
    {
        public Vector2 Feet;    // where the player's feet were
        public TrailKind Kind;
        public int Seq;         // numbers go up by one, so a point is found by its number
        public float Time;
        public int Dir;         // Jump / Dash: facing (+1 right, -1 left). WallSlide / WallJump: side of the wall.
        public int Steps;       // Jump: how long the jump button kept the jump going (0 = unknown)
        public bool Shadow;     // Dash: it was a shadow dash
    }

    // Records the route the player takes: where they walk, where they jump (and for how long), double jump, dash,
    // cling to a wall and wall jump. Companions replay these moves at the same places, so they get over the same
    // platforms the player did without having to work out how.
    internal sealed class PlayerTrail
    {
        private const int Capacity = 700;
        private const float MaxAge = 45f;
        private const float GroundSpacing = 0.7f;
        private const float AirInterval = 0.15f;
        private const float WarpDistance = 4f;     // moving this far in one physics step is a teleport, not a walk
        private const int WallMask = 1 << 8;

        private readonly List<TrailPoint> points = new List<TrailPoint>();
        private readonly Dictionary<string, FieldInfo> flagFields = new Dictionary<string, FieldInfo>();

        private int nextSeq = 1;
        private int ticks;

        private HeroController cachedHero;
        private BoxCollider2D heroBox;
        private Rigidbody2D heroBody;

        private string lastScene = "";
        private bool hasLast;
        private Vector2 lastFeet, lastRecorded;
        private float lastAirTime;
        private bool wasGround, wasJumping, wasDouble, wasDash, wasWall;
        private int jumpSeq, jumpTicks, wallSide;

        // Goes up each time the trail is thrown away (new room, teleport, Crystal Heart), so followers know their
        // place in it is gone.
        public int Epoch;

        // The player's Crystal Heart dashes, so companions can copy them (and only them) while exploring.
        public int SdCount;          // goes up each time the player starts a Crystal Heart dash
        public float SdTime;         // when the last one started
        public int SdDir;            // its direction (+1 right, -1 left)
        public float SdStartX;       // where it started
        public float SdEndX;         // where the player is / ended up
        public bool SdActive;        // the player is flying right now
        private bool wasSd;

        public int Latest
        {
            get { return points.Count > 0 ? points[points.Count - 1].Seq : 0; }
        }

        public bool TryGet(int seq, out TrailPoint p)
        {
            p = default(TrailPoint);
            if (points.Count == 0) return false;
            int i = seq - points[0].Seq;
            if (i < 0 || i >= points.Count) return false;
            p = points[i];
            return true;
        }

        // The point closest to a spot. Height counts three times as much as distance along the floor, so a floor
        // above or below is not mistaken for this one. Newer points win ties. Returns -1 when nothing is close.
        public int Nearest(Vector2 feet, bool standingOnly, float maxScore)
        {
            int best = -1;
            float bestScore = maxScore;
            for (int i = points.Count - 1; i >= 0; i--)
            {
                TrailPoint p = points[i];
                if (standingOnly && p.Kind != TrailKind.Ground && p.Kind != TrailKind.Jump) continue;
                float score = Mathf.Abs(p.Feet.x - feet.x) + Mathf.Abs(p.Feet.y - feet.y) * 3f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = p.Seq;
                }
            }
            return best;
        }

        // Is there anything but plain walking and falling from this point on? Moves older than notBefore (a time)
        // are too old to bother copying.
        public bool HasEventFrom(int seq, float notBefore)
        {
            if (points.Count == 0) return false;
            int i = Mathf.Max(0, seq - points[0].Seq);
            for (; i < points.Count; i++)
            {
                TrailKind k = points[i].Kind;
                if (k != TrailKind.Ground && k != TrailKind.Air && points[i].Time >= notBefore) return true;
            }
            return false;
        }

        public void Clear()
        {
            if (points.Count > 0 || hasLast) Epoch++;
            points.Clear();
            hasLast = false;
            jumpSeq = 0;
            jumpTicks = 0;
        }

        // Called every physics step.
        public void Record()
        {
            HeroController hero = HeroController.SilentInstance;
            GameManager gm = GameManager.instance;
            if (hero == null || gm == null) return;
            if (gm.gameState != GlobalEnums.GameState.PLAYING) return;   // paused or loading: just wait

            if (!gm.IsGameplayScene())
            {
                Clear();
                return;
            }
            if (gm.sceneName != lastScene)
            {
                lastScene = gm.sceneName;
                SdActive = false;
                wasSd = false;
                Clear();
            }
            if (hero.cState.transitioning)
            {
                Clear();
                return;
            }

            if (hero != cachedHero)
            {
                cachedHero = hero;
                heroBox = hero.GetComponent<BoxCollider2D>();
                heroBody = hero.GetComponent<Rigidbody2D>();
                flagFields.Clear();
            }
            if (heroBox == null || heroBody == null) return;

            float now = Time.time;
            Vector2 feet = new Vector2(heroBox.bounds.center.x, heroBox.bounds.min.y);
            bool ground = hero.cState.onGround;
            bool jumping = Flag(hero, "jumping");
            bool dbl = Flag(hero, "doubleJumping");
            bool shadow = Flag(hero, "shadowDashing");
            bool dashing = shadow || Flag(hero, "dashing");
            bool wall = Flag(hero, "wallSliding");
            float vy = heroBody.velocity.y;

            // Crystal Heart carries the player far away in a straight line: the trail is thrown away, but the start
            // and the end of the flight are kept for the companions that copy it.
            bool sd = Flag(hero, "superDashing");
            if (sd && !wasSd)
            {
                SdCount++;
                SdTime = now;
                SdDir = hero.cState.facingRight ? 1 : -1;
                SdStartX = feet.x;
            }
            if (sd) SdEndX = feet.x;
            SdActive = sd;
            wasSd = sd;
            if (sd)
            {
                Clear();
                return;
            }

            // A jump in one physics step this long is a respawn or a warp.
            if (hasLast && (feet - lastFeet).sqrMagnitude > WarpDistance * WarpDistance) Clear();

            if (!hasLast)
            {
                hasLast = true;
                lastFeet = feet;
                wasGround = ground;
                wasJumping = jumping;
                wasDouble = dbl;
                wasDash = dashing;
                wasWall = wall;
                Add(ground ? TrailKind.Ground : TrailKind.Air, feet, 0, 0, false);
                return;
            }

            int face = hero.cState.facingRight ? 1 : -1;

            // How long the jump button keeps the jump going (a short hop gives few steps).
            if (jumping)
            {
                jumpTicks++;
            }
            else if (wasJumping)
            {
                if (jumpSeq != 0) SetSteps(jumpSeq, jumpTicks);
                jumpSeq = 0;
                jumpTicks = 0;
            }

            bool skipSample = false;

            if (wasGround && !ground && vy > 1.5f)
            {
                // Take-off, recorded where the feet left the floor.
                int seq = AddAt(TrailKind.Jump, lastFeet, face, 0, false);
                jumpSeq = jumping ? seq : 0;
                skipSample = true;
            }

            if (wall && !wasWall)
            {
                wallSide = WallSide(hero);
                Add(TrailKind.WallSlide, feet, wallSide, 0, false);
                skipSample = true;
            }
            else if (!wall && wasWall && !ground && vy > 1f)
            {
                AddAt(TrailKind.WallJump, lastFeet, wallSide, 0, false);
                skipSample = true;
            }

            if (dbl && !wasDouble)
            {
                Add(TrailKind.DoubleJump, feet, face, 0, false);
                skipSample = true;
            }

            if (dashing && !wasDash)
            {
                Add(TrailKind.Dash, feet, face, 0, shadow);
                skipSample = true;
            }

            if (!skipSample && !dashing)
            {
                if (ground && !wasGround)
                {
                    Add(TrailKind.Ground, feet, 0, 0, false);   // landing
                }
                else if (ground)
                {
                    if (Vector2.Distance(feet, lastRecorded) >= GroundSpacing) Add(TrailKind.Ground, feet, 0, 0, false);
                }
                else if (!wall && now - lastAirTime >= AirInterval)
                {
                    Add(TrailKind.Air, feet, 0, 0, false);
                }
                else if (wall && !skipSample && now - lastAirTime >= AirInterval)
                {
                    Add(TrailKind.WallSlide, feet, wallSide, 0, false);   // the slide down the wall, point by point
                }
            }

            wasGround = ground;
            wasJumping = jumping;
            wasDouble = dbl;
            wasDash = dashing;
            wasWall = wall;
            lastFeet = feet;

            ticks++;
            if (ticks % 50 == 0) Trim(now);
        }

        private int Add(TrailKind kind, Vector2 feet, int dir, int steps, bool shadow)
        {
            return AddAt(kind, feet, dir, steps, shadow);
        }

        private int AddAt(TrailKind kind, Vector2 feet, int dir, int steps, bool shadow)
        {
            TrailPoint p = new TrailPoint();
            p.Feet = feet;
            p.Kind = kind;
            p.Seq = nextSeq++;
            p.Time = Time.time;
            p.Dir = dir;
            p.Steps = steps;
            p.Shadow = shadow;
            points.Add(p);
            lastRecorded = feet;
            lastAirTime = Time.time;
            return p.Seq;
        }

        private void SetSteps(int seq, int steps)
        {
            if (points.Count == 0) return;
            int i = seq - points[0].Seq;
            if (i < 0 || i >= points.Count) return;
            TrailPoint p = points[i];
            p.Steps = steps;
            points[i] = p;
        }

        private void Trim(float now)
        {
            int drop = 0;
            while (drop < points.Count && now - points[drop].Time > MaxAge) drop++;
            if (points.Count - drop > Capacity) drop = points.Count - Capacity;
            if (drop > 0) points.RemoveRange(0, drop);
        }

        // Which side the wall is on: look both ways from the body.
        private int WallSide(HeroController hero)
        {
            Bounds b = heroBox.bounds;
            Vector2 origin = new Vector2(b.center.x, b.center.y);
            float reach = b.extents.x + 0.4f;
            bool right = Physics2D.Raycast(origin, Vector2.right, reach, WallMask);
            bool left = Physics2D.Raycast(origin, Vector2.left, reach, WallMask);
            if (right && !left) return 1;
            if (left && !right) return -1;
            return hero.cState.facingRight ? 1 : -1;
        }

        // A true/false field of the Knight's state (jumping, dashing and so on), read by name so a missing field
        // only means "never true".
        private bool Flag(HeroController hero, string name)
        {
            FieldInfo f;
            if (!flagFields.TryGetValue(name, out f))
            {
                f = hero.cState.GetType().GetField(name,
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                flagFields[name] = f;
            }
            if (f == null) return false;
            try
            {
                return (bool)f.GetValue(hero.cState);
            }
            catch
            {
                return false;
            }
        }
    }

    // Drives PlayerTrail every physics step (lives on its own object that survives scene changes).
    internal sealed class TrailRecorder : MonoBehaviour
    {
        private void FixedUpdate()
        {
            PlayerTrail trail = CompanionModMain.Trail;
            if (trail != null) trail.Record();
        }
    }
}
