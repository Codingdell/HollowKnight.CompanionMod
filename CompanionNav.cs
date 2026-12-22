using System.Collections.Generic;
using UnityEngine;

namespace CompanionMod
{
    internal enum NavEdge { Walk, Jump, Drop, Climb, Crystal }

    internal struct NavStep
    {
        public Vector2 Feet;   // where the companion's feet should end up
        public Vector2 From;   // where this step starts (the take-off point for jumps)
        public NavEdge Edge;   // how this step is travelled
    }

    // Finds a route over the room's floors for the companion: walking, stepping down, dropping off ledges,
    // jumping (single or double) between platforms, climbing walls by wall jumping (Mantis Claw) and flying across
    // gaps with Crystal Heart. The room is sampled on demand with physics queries, so it works in every room
    // without any prepared data.
    internal sealed class CompanionNav
    {
        private const int TerrainMask = (1 << 8) | (1 << 25);
        private const float Cell = 0.5f;          // horizontal sample spacing
        private const float StepUp = 0.75f;       // largest height difference that is simply walked
        private const int MaxExpand = 2500;
        private const int MaxColumns = 180;
        private const int DropColumns = 8;
        private const float MaxReach = 9f;
        private const int WallMask = 1 << 8;
        private const float MaxClimb = 18f;       // tallest wall the route finder will climb
        private const int ClimbColumns = 4;       // how far from the wall the ledge on top may be
        private const int CrystalColumns = 44;    // how far across a gap Crystal Heart is considered (22 units)

        private float w = 0.8f, h = 1.5f, speed = 8.3f, g = 30f;
        private float jumpH = 3.5f, doubleH = 2f, dashExtra;
        private bool canDouble, canWall, canCrystal;

        private readonly List<Vector2> pos = new List<Vector2>();
        private readonly List<int> col = new List<int>();
        private readonly Dictionary<int, List<int>> columns = new Dictionary<int, List<int>>();

        public string LastFailure = "";
        public float JumpHeight { get { return jumpH; } }
        public float DoubleJumpExtra { get { return doubleH; } }

        private struct Link
        {
            public int To;
            public float Cost;
            public NavEdge Kind;
        }

        public void Configure(Vector2 bodySize, float runSpeed, float jumpSpeed, int jumpSteps, float gravityScale,
                              bool doubleJump, int doubleJumpSteps, bool dash, float dashDistance,
                              bool wallJump, bool crystalHeart)
        {
            canWall = wallJump;
            canCrystal = crystalHeart;
            w = Mathf.Max(0.4f, bodySize.x);
            h = Mathf.Max(0.8f, bodySize.y);
            speed = Mathf.Max(3f, runSpeed);
            g = Mathf.Max(5f, Mathf.Abs(Physics2D.gravity.y) * gravityScale);

            float dt = Time.fixedDeltaTime;
            float hold = jumpSpeed * dt * (jumpSteps + 1);
            float coast = jumpSpeed * jumpSpeed / (2f * g);
            jumpH = Mathf.Clamp((hold + coast) * 0.85f, 2f, 8f);

            canDouble = doubleJump;
            float v2 = jumpSpeed * 1.1f;
            float extra = v2 * dt * Mathf.Max(1, doubleJumpSteps - 3) + v2 * v2 / (2f * g);
            doubleH = doubleJump ? Mathf.Clamp(extra * 0.65f, 0f, 6f) : 0f;
            dashExtra = dash ? dashDistance * 0.7f : 0f;
        }

        // Height of the body-sized box used for "is there room" checks, standing with the feet at y.
        private Vector2 BoxCenter(float x, float feetY)
        {
            return new Vector2(x, feetY + 0.25f + h * 0.4f);
        }

        private Vector2 BoxSize()
        {
            return new Vector2(w * 0.6f, h * 0.8f);
        }

        private void Build(float minX, float maxX, float yTop, float yBottom)
        {
            pos.Clear();
            col.Clear();
            columns.Clear();

            int c0 = Mathf.FloorToInt(minX / Cell);
            int c1 = Mathf.FloorToInt(maxX / Cell);
            float rayLength = yTop - yBottom;
            List<float> ys = new List<float>();

            for (int c = c0; c <= c1; c++)
            {
                float x = (c + 0.5f) * Cell;
                RaycastHit2D[] hits = Physics2D.RaycastAll(new Vector2(x, yTop), Vector2.down, rayLength, TerrainMask);
                if (hits == null || hits.Length == 0) continue;

                ys.Clear();
                foreach (RaycastHit2D hit in hits)
                {
                    if (hit.collider == null || hit.fraction <= 0.0001f) continue;   // the ray started inside it
                    if (hit.normal.y < 0.6f) continue;                               // too steep to stand on
                    float y = hit.point.y;
                    if (Physics2D.OverlapBox(BoxCenter(x, y), BoxSize(), 0f, TerrainMask) != null) continue;   // no room to stand
                    ys.Add(y);
                }
                if (ys.Count == 0) continue;
                ys.Sort();

                List<int> list = new List<int>();
                float last = float.MinValue;
                foreach (float y in ys)
                {
                    if (y - last < 0.2f) continue;   // the same floor reported twice
                    last = y;
                    list.Add(pos.Count);
                    pos.Add(new Vector2(x, y));
                    col.Add(c);
                }
                columns[c] = list;
            }
        }

        private int NearestNode(Vector2 feet)
        {
            int c = Mathf.FloorToInt(feet.x / Cell);
            int best = -1;
            float bestScore = float.MaxValue;
            for (int cc = c - 2; cc <= c + 2; cc++)
            {
                List<int> list;
                if (!columns.TryGetValue(cc, out list)) continue;
                foreach (int id in list)
                {
                    float below = feet.y - pos[id].y;
                    if (below < -0.7f) continue;   // a floor above the feet is not what the body stands on
                    float score = below + Mathf.Abs(pos[id].x - feet.x) * 1.5f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = id;
                    }
                }
            }
            return best;
        }

        // Route from the companion's feet to the player's feet. Returns null when there is none, or an empty list
        // when the two are already on the same spot.
        public List<NavStep> FindPath(Vector2 startFeet, Vector2 goalFeet)
        {
            LastFailure = "";
            float minX = Mathf.Min(startFeet.x, goalFeet.x) - 10f;
            float maxX = Mathf.Max(startFeet.x, goalFeet.x) + 10f;
            if ((maxX - minX) / Cell > MaxColumns)
            {
                LastFailure = "the player is too far away";
                return null;
            }

            float yTop = Mathf.Max(startFeet.y, goalFeet.y) + 9f;
            float yBottom = Mathf.Min(startFeet.y, goalFeet.y) - 14f;
            Build(minX, maxX, yTop, yBottom);

            int s = NearestNode(startFeet);
            int t = NearestNode(goalFeet);
            if (s < 0)
            {
                LastFailure = "no floor under the companion";
                return null;
            }
            if (t < 0)
            {
                LastFailure = "no floor under the player";
                return null;
            }
            if (s == t) return new List<NavStep>();

            int n = pos.Count;
            float[] gs = new float[n];
            int[] prev = new int[n];
            NavEdge[] prevEdge = new NavEdge[n];
            bool[] closed = new bool[n];
            for (int i = 0; i < n; i++)
            {
                gs[i] = float.MaxValue;
                prev[i] = -1;
            }

            List<int> open = new List<int>();
            List<Link> links = new List<Link>();
            gs[s] = 0f;
            open.Add(s);
            int expanded = 0;

            while (open.Count > 0 && expanded < MaxExpand)
            {
                int bestIndex = 0;
                float bestF = float.MaxValue;
                for (int k = 0; k < open.Count; k++)
                {
                    int id = open[k];
                    float f = gs[id] + Vector2.Distance(pos[id], pos[t]) / (speed * 1.2f);
                    if (f < bestF)
                    {
                        bestF = f;
                        bestIndex = k;
                    }
                }

                int cur = open[bestIndex];
                open[bestIndex] = open[open.Count - 1];
                open.RemoveAt(open.Count - 1);
                if (closed[cur]) continue;
                closed[cur] = true;
                expanded++;
                if (cur == t) break;

                Neighbors(cur, links);
                for (int k = 0; k < links.Count; k++)
                {
                    Link l = links[k];
                    if (closed[l.To]) continue;
                    float ng = gs[cur] + l.Cost;
                    if (ng < gs[l.To])
                    {
                        gs[l.To] = ng;
                        prev[l.To] = cur;
                        prevEdge[l.To] = l.Kind;
                        open.Add(l.To);
                    }
                }
            }

            if (prev[t] < 0)
            {
                LastFailure = "no route found (" + expanded + " places searched)";
                return null;
            }

            List<NavStep> steps = new List<NavStep>();
            int node = t;
            int guard = 0;
            while (node != s && node >= 0 && guard < 5000)
            {
                guard++;
                int p = prev[node];
                NavStep st = new NavStep();
                st.Feet = pos[node];
                st.From = p >= 0 ? pos[p] : pos[node];
                st.Edge = prevEdge[node];
                steps.Add(st);
                node = p;
            }
            steps.Reverse();
            return steps;
        }

        private void Neighbors(int i, List<Link> outLinks)
        {
            outLinks.Clear();
            Vector2 p = pos[i];
            int c = col[i];

            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                // Walking to the next column.
                bool walked = false;
                List<int> next;
                if (columns.TryGetValue(c + sgn, out next))
                {
                    foreach (int m in next)
                    {
                        float dy = pos[m].y - p.y;
                        if (dy > StepUp || dy < -StepUp) continue;
                        Link l = new Link();
                        l.To = m;
                        l.Cost = Cell / speed * (1f + Mathf.Abs(dy));
                        l.Kind = NavEdge.Walk;
                        outLinks.Add(l);
                        walked = true;
                    }
                }

                // Dropping off the ledge: walk out, then fall to the first floor below.
                if (!walked)
                {
                    for (int k = 1; k <= DropColumns; k++)
                    {
                        float dist = k * Cell;
                        // The way out along the ledge must be free; if it is blocked, so is everything further.
                        if (Physics2D.BoxCast(BoxCenter(p.x, p.y), BoxSize(), 0f, new Vector2(sgn, 0f), dist, TerrainMask).collider != null)
                            break;

                        List<int> list;
                        if (!columns.TryGetValue(c + sgn * k, out list)) continue;
                        int best = -1;
                        for (int j = list.Count - 1; j >= 0; j--)
                        {
                            if (pos[list[j]].y < p.y - StepUp)
                            {
                                best = list[j];
                                break;
                            }
                        }
                        if (best < 0) continue;

                        Vector2 q = pos[best];
                        float fall = p.y - q.y;
                        if (Physics2D.BoxCast(BoxCenter(q.x, p.y), BoxSize(), 0f, Vector2.down, fall, TerrainMask).collider != null)
                            continue;

                        Link l = new Link();
                        l.To = best;
                        l.Cost = dist / speed + Mathf.Sqrt(2f * fall / g) + 0.2f;
                        l.Kind = NavEdge.Drop;
                        outLinks.Add(l);
                    }
                }

                // Jumping: up onto a higher floor, or across a gap from the edge of the floor.
                int maxCols = Mathf.CeilToInt(MaxReach / Cell);
                for (int k = 1; k <= maxCols; k++)
                {
                    List<int> list;
                    if (!columns.TryGetValue(c + sgn * k, out list)) continue;
                    float dxw = k * Cell;
                    foreach (int m in list)
                    {
                        Vector2 q = pos[m];
                        float dy = q.y - p.y;
                        bool up = dy > StepUp;
                        bool gap = !walked && k >= 2 && Mathf.Abs(dy) <= StepUp;
                        if (!up && !gap) continue;
                        if (up && dy > jumpH + doubleH) continue;

                        float reach = Reach(dy);
                        if (gap) reach += dashExtra;
                        if (dxw > Mathf.Min(reach, MaxReach)) continue;
                        if (!JumpClear(p, q)) continue;

                        Link l = new Link();
                        l.To = m;
                        l.Cost = 1f + dxw / speed + Mathf.Max(0f, dy) * 0.2f + (dy > jumpH ? 0.8f : 0f);
                        l.Kind = NavEdge.Jump;
                        outLinks.Add(l);
                    }
                }

                // Climbing: up the wall beside this floor to a ledge too high to jump to.
                if (canWall) AddClimbLinks(i, sgn, outLinks);

                // Crystal Heart: from the edge of a floor, across a gap to the next floor at about the same height.
                if (canCrystal && !walked) AddCrystalLinks(i, sgn, outLinks);
            }
        }

        private void AddClimbLinks(int i, int sgn, List<Link> outLinks)
        {
            Vector2 p = pos[i];
            int c = col[i];
            Vector2 side = new Vector2(sgn, 0f);

            RaycastHit2D wallHit = Physics2D.Raycast(new Vector2(p.x, p.y + 0.8f), side, 0.9f, WallMask);
            if (wallHit.collider == null || wallHit.collider.isTrigger || wallHit.collider.GetComponent<NonSlider>() != null)
                return;

            float tall = jumpH + doubleH;
            for (int k = 1; k <= ClimbColumns; k++)
            {
                List<int> list;
                if (!columns.TryGetValue(c + sgn * k, out list)) continue;
                foreach (int m in list)
                {
                    float dy = pos[m].y - p.y;
                    if (dy <= tall * 0.9f || dy > MaxClimb) continue;   // low ledges are jumped to
                    if (!WallClimbable(p, side, pos[m].y)) continue;

                    Link l = new Link();
                    l.To = m;
                    l.Cost = 3f + dy * 0.8f;
                    l.Kind = NavEdge.Climb;
                    outLinks.Add(l);
                }
            }
        }

        // A wall all the way up to the ledge that can be clung to, and open air beside it to climb in.
        private bool WallClimbable(Vector2 p, Vector2 side, float topY)
        {
            for (float y = p.y + 0.8f; y < topY - 0.4f; y += 1.5f)
            {
                RaycastHit2D h = Physics2D.Raycast(new Vector2(p.x, y), side, 1.0f, WallMask);
                if (h.collider == null || h.collider.isTrigger || h.collider.GetComponent<NonSlider>() != null) return false;
            }
            float rise = topY - p.y;
            return Physics2D.BoxCast(BoxCenter(p.x, p.y), BoxSize(), 0f, Vector2.up, rise, TerrainMask).collider == null;
        }

        private void AddCrystalLinks(int i, int sgn, List<Link> outLinks)
        {
            Vector2 p = pos[i];
            int c = col[i];

            for (int k = 2; k <= CrystalColumns; k++)
            {
                List<int> list;
                if (!columns.TryGetValue(c + sgn * k, out list)) continue;
                int found = -1;
                foreach (int m in list)
                {
                    if (Mathf.Abs(pos[m].y - p.y) <= StepUp)
                    {
                        found = m;
                        break;
                    }
                }
                if (found < 0) continue;

                // Only the first floor across the gap, and only if the flight there is clear.
                float dist = Mathf.Abs(pos[found].x - p.x);
                if (Physics2D.BoxCast(BoxCenter(p.x, p.y + 0.3f), BoxSize(), 0f, new Vector2(sgn, 0f), dist, TerrainMask).collider == null)
                {
                    Link l = new Link();
                    l.To = found;
                    l.Cost = 12f + dist / 30f;   // dearer than any jump, so it is only used when nothing else works
                    l.Kind = NavEdge.Crystal;
                    outLinks.Add(l);
                }
                break;
            }
        }

        // How far a jump can carry the body sideways while it rises or falls dy from the take-off.
        private float Reach(float dy)
        {
            float peak = dy > jumpH * 0.9f ? jumpH + doubleH : jumpH;
            if (dy > peak) return 0f;
            float up = Mathf.Sqrt(2f * peak / g);
            float down = Mathf.Sqrt(2f * Mathf.Max(0f, peak - dy) / g);
            float extraTime = peak > jumpH ? 0.25f : 0f;   // the double jump adds hang time
            return speed * (up + down + extraTime) * 0.8f;
        }

        // Straight up from the take-off, then across at the height of the landing, then down: all must be free.
        private bool JumpClear(Vector2 from, Vector2 to)
        {
            float top = Mathf.Max(from.y, to.y) + 0.35f;
            Vector2 size = BoxSize();

            float rise = top - from.y;
            if (rise > 0.01f &&
                Physics2D.BoxCast(BoxCenter(from.x, from.y), size, 0f, Vector2.up, rise, TerrainMask).collider != null)
                return false;

            Vector2 across = new Vector2(Mathf.Sign(to.x - from.x), 0f);
            float dist = Mathf.Abs(to.x - from.x);
            if (Physics2D.BoxCast(BoxCenter(from.x, top), size, 0f, across, dist, TerrainMask).collider != null)
                return false;

            float down = top - to.y;
            if (down > 0.01f &&
                Physics2D.BoxCast(BoxCenter(to.x, top), size, 0f, Vector2.down, down, TerrainMask).collider != null)
                return false;

            return true;
        }
    }
}
