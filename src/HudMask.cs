using System;
using System.Collections.Generic;
using UnityEngine;

namespace CompanionMod
{
    // Reads Hollow Knight's own health mask from the game's HUD. The HUD object "Health 1" holds many pictures (masks, soul,
    // coins, frames). The full mask is the first frame of its clip "Health Idle" and the empty mask the first frame of
    // "Health Empty" (names taken from the ModLog of the game); the brightness is checked too, so a wrong picture is never
    // used. The picture belongs to the game and is only used while the game runs. What was found is written to the ModLog.
    // Everything fails quietly: the drawn plain mask is used instead.
    internal static class HudMask
    {
        internal const int NotThere = 0, Ok = 1, Failed = 2;
        private static bool listed;

        private sealed class Candidate
        {
            internal string Label;
            internal Color32[] Px;
            internal int W, H, Area;
            internal float Lum;   // average brightness of the solid pixels, 0 to 1
        }

        internal static int Read(out Color32[] full, out Color32[] empty, out int w, out int h)
        {
            full = null;
            empty = null;
            w = 0;
            h = 0;

            var objects = new List<GameObject>();
            var seen = new List<string>();
            foreach (tk2dSpriteAnimator a in Resources.FindObjectsOfTypeAll<tk2dSpriteAnimator>())
            {
                if (a == null || a.gameObject == null) continue;
                string n = a.gameObject.name;
                if (n.IndexOf("Health", StringComparison.OrdinalIgnoreCase) >= 0 && seen.Count < 24) seen.Add(n);
                if (n == "Health 1" && a.Library != null && a.Library.clips != null) objects.Add(a.gameObject);
            }
            if (objects.Count == 0)
            {
                if (!listed)
                {
                    listed = true;
                    CompanionModMain.Say("Game mask: no HUD object 'Health 1' yet. Objects with 'Health' in the name and an animator: " +
                                         (seen.Count == 0 ? "none" : string.Join(", ", seen.ToArray())) + ".");
                }
                return NotThere;
            }

            // The game's names (seen in the ModLog): the clip "Health Idle" is the full mask, "Health Empty" the empty one. The
            // animator holds many other clips (soul, coins, frames); only these two are used. The brightness is checked too, so
            // a wrong picture is never used: the full mask is bright, the empty one darker.
            var candidates = new List<Candidate>();
            var done = new HashSet<tk2dSpriteDefinition>();
            Candidate fullC = null, emptyC = null;
            foreach (GameObject go in objects)
            {
                tk2dSpriteAnimator animator = go.GetComponent<tk2dSpriteAnimator>();
                foreach (tk2dSpriteAnimationClip clip in animator.Library.clips)
                {
                    if (clip == null || clip.frames == null || clip.frames.Length == 0) continue;
                    bool wantFull = fullC == null && (clip.name == "Health Idle" || clip.name == "Idle");
                    bool wantEmpty = emptyC == null && (clip.name == "Health Empty" || clip.name == "Empty");
                    if (!wantFull && !wantEmpty) continue;
                    tk2dSpriteAnimationFrame frame = clip.frames[0];
                    if (frame == null || frame.spriteCollection == null) continue;
                    tk2dSpriteDefinition def = frame.spriteCollection.spriteDefinitions[frame.spriteId];
                    Candidate c = Make(def, go.name + " clip '" + clip.name + "' frame 1");
                    if (c == null) continue;
                    candidates.Add(c);
                    if (wantFull) fullC = c;
                    else emptyC = c;
                }
            }

            if (!listed)
            {
                listed = true;
                foreach (Candidate c in candidates)
                    CompanionModMain.Say("Game mask picture: " + c.Label + ", " + c.W + " x " + c.H + ", solid " + c.Area + ", brightness " + c.Lum.ToString("0.00"));
            }
            if (fullC == null)
            {
                CompanionModMain.Say("Game mask: no 'Health Idle' picture found; the drawn mask is used.");
                return Failed;
            }
            if (emptyC != null && emptyC.Lum > fullC.Lum)
            {
                Candidate t = fullC;   // the two were the wrong way round
                fullC = emptyC;
                emptyC = t;
            }
            if (fullC.Lum < 0.5f || fullC.Area < 150)
            {
                CompanionModMain.Say("Game mask: the 'Health Idle' picture is not a bright mask (brightness " + fullC.Lum.ToString("0.00") + "); the drawn mask is used.");
                return Failed;
            }

            CompanionModMain.Say("Game mask: full = " + fullC.Label + "; empty = " + (emptyC != null ? emptyC.Label : "none (dimmed from the full one)") + ".");
            full = fullC.Px;
            w = fullC.W;
            h = fullC.H;
            if (emptyC != null && emptyC.W == w && emptyC.H == h) empty = emptyC.Px;
            return Ok;
        }

        private static Candidate Make(tk2dSpriteDefinition def, string label)
        {
            if (def == null) return null;
            Color32[] px;
            int w, h;
            if (!Cut(def, out px, out w, out h)) return null;
            int area = 0;
            float sum = 0f;
            for (int i = 0; i < px.Length; i++)
            {
                if (px[i].a <= 128) continue;
                area++;
                sum += (0.299f * px[i].r + 0.587f * px[i].g + 0.114f * px[i].b) / 255f;
            }
            return new Candidate { Label = label + ", picture '" + def.name + "'", Px = px, W = w, H = h, Area = area, Lum = area > 0 ? sum / area : 0f };
        }

        // The picture of one sprite definition, cut out of the sprite sheet it is on.
        private static bool Cut(tk2dSpriteDefinition def, out Color32[] px, out int w, out int h)
        {
            px = null;
            w = 0;
            h = 0;
            if (def == null || def.uvs == null || def.uvs.Length == 0 || def.material == null) return false;
            Texture tex = def.material.mainTexture;
            if (tex == null) return false;

            float minU = float.MaxValue, minV = float.MaxValue, maxU = float.MinValue, maxV = float.MinValue;
            foreach (Vector2 uv in def.uvs)
            {
                minU = Mathf.Min(minU, uv.x);
                minV = Mathf.Min(minV, uv.y);
                maxU = Mathf.Max(maxU, uv.x);
                maxV = Mathf.Max(maxV, uv.y);
            }
            int cw = Mathf.Max(8, Mathf.CeilToInt((maxU - minU) * tex.width));
            int ch = Mathf.Max(8, Mathf.CeilToInt((maxV - minV) * tex.height));

            RenderTexture rt = RenderTexture.GetTemporary(cw, ch, 0, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            Texture2D copy = null;
            try
            {
                Graphics.Blit(tex, rt, new Vector2(maxU - minU, maxV - minV), new Vector2(minU, minV));
                RenderTexture.active = rt;
                copy = new Texture2D(cw, ch, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, cw, ch), 0, 0);
                copy.Apply(false);
                px = copy.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                if (copy != null) UnityEngine.Object.Destroy(copy);
            }

            w = cw;
            h = ch;
            string flip = def.flipped.ToString();
            if (flip != "None")
            {
                px = Rotate(px, w, h, flip == "TPackerCW");   // the sheet keeps this picture on its side
                int t = w;
                w = h;
                h = t;
            }
            return true;
        }

        private static Color32[] Rotate(Color32[] src, int w, int h, bool clockwise)
        {
            var result = new Color32[src.Length];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int nx = clockwise ? y : h - 1 - y;
                    int ny = clockwise ? w - 1 - x : x;
                    result[ny * h + nx] = src[y * w + x];
                }
            }
            return result;
        }
    }
}
