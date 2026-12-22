using System.Collections.Generic;
using UnityEngine;

namespace CompanionMod
{
    // The row of masks over a mortal companion's head. It fades in when the companion is hurt or healed, or when the
    // player stands close, and fades out again. It lives on its own object (not under the companion, which is
    // flipped to face left or right) and follows the companion every frame.
    //
    // Each party slot has its own kind of mask, drawn in code: slot 1 Deer (branching antlers), slot 2 Moose
    // (broad palmate antlers), slot 3 Beetle (a forked horn and curved horns), slot 4 Rhino (one great horn),
    // and the extra Hornet Wasp (two long feelers and a needle).
    public class CompanionMasks : MonoBehaviour
    {
        private const float ShowAfterChange = 4f;     // seconds the row stays after a hit or a heal
        private const float ShowWhenNear = 5f;        // seconds the row stays after the player comes close
        private const float NearX = 3.5f;             // the player this close (sideways) shows the masks
        private const float NearY = 2.5f;
        private const float LeaveExtra = 1.5f;        // the player must go this much further away to count as gone
        private const float MovingSpeed = 1.0f;       // the player is moving above this speed (units per second)
        private const float IdleBeforeMove = 1.0f;    // standing still this long first makes the next step count
        private const float MaskSize = 0.28f;         // width of the mask itself (not its horns) in world units
        private const float Spacing = 0.46f;
        private const float HeadGap = 0.5f;           // above the top of the body
        private const float HornetExtraGap = 1.3f;    // extra height for Hornet, whose sprite is taller than the body
        private const float FadeSpeed = 4f;

        // Pictures are drawn on a 56 x 56 grid at twice the resolution.
        private const int Grid = 56;
        private const int Scale = 2;
        private const float FloorY = 2f;              // the bottom point of the mask on the grid
        private const float TopY = 34f;               // the top of the mask itself (horns go above)
        private const float HalfBody = 13f;           // half the mask's width on the grid

        // The drawn masks, made once each (by style name). Pictures from the masks folder are kept by MaskStyles.
        private static readonly Dictionary<string, Sprite> fullMasks = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Sprite> emptyMasks = new Dictionary<string, Sprite>();

        private CompanionController owner;
        private GameObject root;
        private readonly List<SpriteRenderer> masks = new List<SpriteRenderer>();
        private float showUntil;
        private float alpha;
        private bool playerNear;                      // the player is inside the near zone
        private float playerIdle;                     // how long the player has stood still
        private Vector3 lastHeroPos;
        private bool haveHeroPos;
        private int shownMax = -1;
        private string shownStyle = "";

        private void Awake()
        {
            owner = GetComponent<CompanionController>();
        }

        // Called when the companion's masks change.
        internal void Flash()
        {
            showUntil = Time.time + ShowAfterChange;
        }

        private void OnDestroy()
        {
            if (root != null) Destroy(root);
        }

        private void LateUpdate()
        {
            if (owner == null) return;

            bool wanted = CompanionController.MortalModeOn && owner.MaskRowAvailable;
            UpdateProximity();
            if (wanted) wanted = Time.time < showUntil;

            alpha = Mathf.MoveTowards(alpha, wanted ? 1f : 0f, FadeSpeed * Time.deltaTime);
            if (alpha <= 0.001f)
            {
                if (root != null && root.activeSelf) root.SetActive(false);
                return;
            }

            // The companion's chosen mask; if its picture cannot be used, the mask of its slot.
            string style = CompanionModMain.MaskStyleFor(owner.Slot);
            Sprite full, empty;
            if (!GetSprites(style, out full, out empty))
            {
                style = MaskStyles.Default(owner.Slot);
                if (!GetSprites(style, out full, out empty)) return;
            }
            if (!EnsureRow(style)) return;
            if (!root.activeSelf) root.SetActive(true);

            Vector3 top = owner.HeadPoint;
            float gap = owner.IsHornet ? HeadGap + HornetExtraGap : HeadGap;   // she is taller than the Knight
            root.transform.position = new Vector3(top.x, top.y + gap, top.z - 0.1f);

            for (int i = 0; i < masks.Count; i++)
            {
                SpriteRenderer sr = masks[i];
                sr.sprite = i < owner.Health ? full : empty;
                sr.color = new Color(1f, 1f, 1f, alpha);
            }
        }

        // The row shows for a few seconds when the player comes close, and again only when the player has left and come
        // back, or starts walking after standing still near the companion. It never stays up just because the player
        // is close.
        private void UpdateProximity()
        {
            Transform hero = HeroController.SilentInstance != null ? HeroController.SilentInstance.transform : null;
            if (hero == null)
            {
                playerNear = false;
                haveHeroPos = false;
                return;
            }

            Vector3 offset = hero.position - transform.position;
            float ax = Mathf.Abs(offset.x), ay = Mathf.Abs(offset.y);
            bool inside = ax < NearX && ay < NearY;
            bool outside = ax > NearX + LeaveExtra || ay > NearY + LeaveExtra;

            float speed = 0f;
            if (haveHeroPos && Time.deltaTime > 0f) speed = (hero.position - lastHeroPos).magnitude / Time.deltaTime;
            lastHeroPos = hero.position;
            haveHeroPos = true;

            bool moving = speed > MovingSpeed;
            bool shownNow = Time.time < showUntil;

            if (!playerNear)
            {
                if (inside)
                {
                    playerNear = true;
                    playerIdle = 0f;
                    showUntil = Mathf.Max(showUntil, Time.time + ShowWhenNear);   // the player came close
                }
                return;
            }

            if (outside)
            {
                playerNear = false;
                return;
            }

            if (moving)
            {
                // Walking again after standing still beside the companion shows the row once more.
                if (playerIdle >= IdleBeforeMove && !shownNow) showUntil = Time.time + ShowWhenNear;
                playerIdle = 0f;
            }
            else
            {
                playerIdle += Time.deltaTime;
            }
        }

        // Builds the row when the number of masks (or the kind of mask) changed. Returns false when the pictures
        // could not be made.
        private bool EnsureRow(string style)
        {
            int max = Mathf.Clamp(owner.MaxHealth, 1, 20);
            if (root != null && max == shownMax && style == shownStyle) return true;

            if (root == null)
            {
                root = new GameObject("Companion masks");
                root.transform.localScale = Vector3.one;
            }
            foreach (SpriteRenderer old in masks)
            {
                if (old != null) Destroy(old.gameObject);
            }
            masks.Clear();

            float start = -(max - 1) * Spacing * 0.5f;
            for (int i = 0; i < max; i++)
            {
                var go = new GameObject("Mask " + (i + 1));
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3(start + i * Spacing, 0f, 0f);
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 5000;
                masks.Add(sr);
            }
            shownMax = max;
            shownStyle = style;
            return true;
        }

        // The full and the empty picture of a style: drawn in code, or loaded from the masks folder.
        internal static bool GetSprites(string style, out Sprite full, out Sprite empty)
        {
            full = null;
            empty = null;
            if (style.StartsWith(MaskStyles.FilePrefix, System.StringComparison.Ordinal))
                return MaskStyles.TryGetPicture(style, out full, out empty);

            int kind;
            if (style == MaskStyles.Plain)
            {
                // Hollow Knight's own mask from the game's HUD; until it is found, the plain drawn one (kept under its own name).
                if (MaskStyles.TryGetHudMask(out full, out empty)) return true;
                style = MaskStyles.Plain + " (drawn)";
                kind = PlainKind;
            }
            else kind = MaskStyles.BuiltInIndex(style);
            if (kind < 0) return false;
            if (!fullMasks.TryGetValue(style, out full) || full == null || !emptyMasks.TryGetValue(style, out empty) || empty == null)
            {
                MakeSprites(style, kind);
                fullMasks.TryGetValue(style, out full);
                emptyMasks.TryGetValue(style, out empty);
            }
            return full != null && empty != null;
        }

        private static void MakeSprites(string style, int kind)
        {
            try
            {
                fullMasks[style] = Draw(kind, true);
                emptyMasks[style] = Draw(kind, false);
            }
            catch (System.Exception e)
            {
                CompanionModMain.Say("Mask sprites failed: " + e.Message);
            }
        }

        // What each pixel of a picture is while it is being drawn.
        private const byte Nothing = 0, Outline = 1, Body = 2, Hole = 3;

        private static Sprite Draw(int kind, bool filled)
        {
            int size = Grid * Scale;
            var layer = new byte[size * size];

            // The horns first, so the mask covers their roots.
            DrawHorns(layer, size, kind);

            // The mask: round at the top, pointed at the bottom, with two oval eyes.
            for (int y = 0; y < size; y++)
            {
                float gy = (y + 0.5f) / Scale;
                float v = (gy - FloorY) / (TopY - FloorY);
                if (v < 0f || v > 1f) continue;
                float half = HalfWidth(v) * HalfBody;
                for (int x = 0; x < size; x++)
                {
                    float gx = (x + 0.5f) / Scale - Grid / 2f;
                    float inside = half - Mathf.Abs(gx);
                    if (inside <= 0f) continue;
                    byte value = inside < 1.1f ? Outline : Body;
                    if (value == Body && EyeHole(gx / HalfBody, v)) value = Hole;
                    layer[y * size + x] = value;
                }
            }

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 edge = filled ? new Color32(22, 24, 32, 255) : new Color32(205, 210, 222, 150);
            Color32 body = filled ? new Color32(244, 243, 235, 255) : new Color32(30, 34, 44, 150);
            Color32 hole = filled ? new Color32(14, 15, 20, 255) : new Color32(0, 0, 0, 0);

            var px = new Color32[size * size];
            for (int i = 0; i < px.Length; i++)
            {
                switch (layer[i])
                {
                    case Outline: px[i] = edge; break;
                    case Body: px[i] = body; break;
                    case Hole: px[i] = hole; break;
                    default: px[i] = clear; break;
                }
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(px);
            tex.Apply(false);

            // The bottom point of the mask is the pivot, so the row stands on the head gap.
            float pixelsPerUnit = HalfBody * 2f * Scale / MaskSize;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, FloorY / Grid), pixelsPerUnit);
        }

        // Half the mask's width at a height (0 = bottom point, 1 = top): round above, tapering to a point below.
        private static float HalfWidth(float v)
        {
            const float shoulder = 0.55f;
            if (v >= shoulder)
            {
                float t = (v - shoulder) / (1f - shoulder);
                return Mathf.Sqrt(Mathf.Max(0f, 1f - t * t));
            }
            return Mathf.Pow(Mathf.Max(0f, v / shoulder), 0.8f);
        }

        // Two slanted oval eyes, like the Knight's mask.
        private static bool EyeHole(float u, float v)
        {
            float au = Mathf.Abs(u);
            float du = au - 0.36f;
            float dv = v - 0.47f + du * 0.55f;
            float a = du / 0.21f, b = dv / 0.15f;
            return a * a + b * b < 1f;
        }

        // ------------------------------------------------------------ horns

        private const int PlainKind = 100;            // the plain Hollow Knight mask: no horns

        private static void DrawHorns(byte[] layer, int size, int kind)
        {
            switch (kind)
            {
                case PlainKind: break;
                case 0: Deer(layer, size); break;
                case 1: Moose(layer, size); break;
                case 2: Beetle(layer, size); break;
                case 3: Rhino(layer, size); break;
                default: Wasp(layer, size); break;
            }
        }

        // Branching antlers: a long curved beam with tines.
        private static void Deer(byte[] layer, int size)
        {
            Both(layer, size, 1.2f, 1.0f, 20, 31, 16, 37, 13, 44, 12, 51, 15, 55);
            Both(layer, size, 1.0f, 0.8f, 16, 37, 10, 40, 6, 46);
            Both(layer, size, 1.0f, 0.8f, 13, 44, 8, 47, 5, 52);
            Both(layer, size, 0.9f, 0.7f, 12, 50, 17, 52);
        }

        // Broad palmate antlers: a wide palm with fingers along its edge.
        private static void Moose(byte[] layer, int size)
        {
            Both(layer, size, 3.2f, 2.6f, 20, 33, 15, 39, 10, 45);
            Both(layer, size, 2.2f, 1.8f, 17, 40, 15, 46);
            Both(layer, size, 1.1f, 0.7f, 10, 45, 5, 49, 3, 53);
            Both(layer, size, 1.1f, 0.7f, 11, 46, 9, 52, 9, 55);
            Both(layer, size, 1.1f, 0.7f, 14, 45, 14, 55);
            Both(layer, size, 1.1f, 0.7f, 16, 43, 20, 51);
        }

        // A forked horn in the middle and two curved horns, with small spikes at the sides.
        private static void Beetle(byte[] layer, int size)
        {
            Stroke(layer, size, 1.6f, 1.1f, 28, 33, 28, 41, 28, 47);
            Stroke(layer, size, 1.1f, 0.8f, 28, 47, 25, 52);
            Stroke(layer, size, 1.1f, 0.8f, 28, 47, 31, 52);
            Both(layer, size, 1.7f, 1.0f, 19, 32, 12, 37, 9, 45, 12, 53);
            Both(layer, size, 1.4f, 0.8f, 16, 22, 8, 26, 3, 32);
        }

        // One great curved horn on the left and a small one on the right.
        private static void Rhino(byte[] layer, int size)
        {
            Stroke(layer, size, 2.6f, 0.8f, 21, 31, 15, 38, 13, 46, 17, 54);
            Stroke(layer, size, 1.7f, 0.8f, 34, 30, 38, 34, 37, 40);
        }

        // Two long thin feelers that curve outward, and a short needle in the middle (the extra Hornet).
        private static void Wasp(byte[] layer, int size)
        {
            Both(layer, size, 1.3f, 0.6f, 22, 32, 17, 41, 14, 49, 17, 55);
            Stroke(layer, size, 1.2f, 0.5f, 28, 33, 28, 42, 28, 50);
        }

        // The same horn on both sides of the mask.
        private static void Both(byte[] layer, int size, float r0, float r1, params float[] p)
        {
            Stroke(layer, size, r0, r1, p);
            var mirrored = new float[p.Length];
            for (int i = 0; i < p.Length; i += 2)
            {
                mirrored[i] = Grid - p[i];
                mirrored[i + 1] = p[i + 1];
            }
            Stroke(layer, size, r0, r1, mirrored);
        }

        // A tapering line through the points (x, y pairs on the grid), drawn with an outline.
        private static void Stroke(byte[] layer, int size, float r0, float r1, params float[] p)
        {
            Paint(layer, size, r0, r1, p, Outline, 1.0f);
            Paint(layer, size, r0, r1, p, Body, 0f);
        }

        private static void Paint(byte[] layer, int size, float r0, float r1, float[] p, byte value, float grow)
        {
            float total = 0f;
            for (int i = 2; i < p.Length; i += 2) total += Vector2.Distance(new Vector2(p[i - 2], p[i - 1]), new Vector2(p[i], p[i + 1]));
            if (total <= 0f) return;

            float walked = 0f;
            for (int i = 2; i < p.Length; i += 2)
            {
                Vector2 a = new Vector2(p[i - 2], p[i - 1]), b = new Vector2(p[i], p[i + 1]);
                float len = Vector2.Distance(a, b);
                int steps = Mathf.Max(1, Mathf.CeilToInt(len * Scale * 2f));
                for (int s = 0; s <= steps; s++)
                {
                    float t = (float)s / steps;
                    Vector2 c = Vector2.Lerp(a, b, t);
                    float radius = Mathf.Lerp(r0, r1, (walked + len * t) / total) + grow;
                    Disc(layer, size, c.x, c.y, radius, value);
                }
                walked += len;
            }
        }

        private static void Disc(byte[] layer, int size, float gx, float gy, float radius, byte value)
        {
            float cx = gx * Scale, cy = gy * Scale, r = radius * Scale;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r)), x1 = Mathf.Min(size - 1, Mathf.CeilToInt(cx + r));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r)), y1 = Mathf.Min(size - 1, Mathf.CeilToInt(cy + r));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    if (dx * dx + dy * dy > r * r) continue;
                    int i = y * size + x;
                    // An outline never covers a body drawn earlier; a body covers anything.
                    if (value == Outline && layer[i] == Body) continue;
                    layer[i] = value;
                }
            }
        }
    }
}
