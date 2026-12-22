using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace CompanionMod
{
    // Small pictures of the Knight for the Appearance page: one of the skin the player wears now, one of each skin in the
    // Custom Knight skins folder. Each is the first frame of the "Idle" animation, cut out of the skin's Knight.png.
    // The place of that frame in the sheet is read from the Knight in the game (the sheet has the same layout in every
    // skin) and saved in Mods/CompanionMod/idle-frame.txt, so the pictures also work when the menu is opened from the
    // main menu, where there is no Knight. Everything here fails quietly: no picture is better than a broken menu.
    internal static class SkinIcons
    {
        private static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;
        private static bool known, savedThisRun;
        private static float minU, minV, maxU, maxV;
        private static string flip = "None";
        private static Material idleMaterial;
        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        private static MethodInfo loadImage;
        private static bool loggedMissing;

        private static string FramePath
        {
            get { return Path.Combine(Application.dataPath, "Managed/Mods/CompanionMod/idle-frame.txt"); }
        }

        // Reads where the idle frame is from the Knight in the game, when there is one.
        internal static void TryLearn()
        {
            if (savedThisRun) return;
            try
            {
                HeroController hc = HeroController.instance;
                if (hc == null) return;
                tk2dSpriteAnimator anim = hc.GetComponent<tk2dSpriteAnimator>();
                tk2dSpriteAnimationClip clip = anim != null ? anim.GetClipByName("Idle") : null;
                if (clip == null || clip.frames == null || clip.frames.Length == 0 || clip.frames[0].spriteCollection == null) return;
                tk2dSpriteDefinition def = clip.frames[0].spriteCollection.spriteDefinitions[clip.frames[0].spriteId];
                if (def == null || def.uvs == null || def.uvs.Length == 0) return;

                float a = float.MaxValue, b = float.MaxValue, c = float.MinValue, d = float.MinValue;
                foreach (Vector2 uv in def.uvs)
                {
                    a = Mathf.Min(a, uv.x);
                    b = Mathf.Min(b, uv.y);
                    c = Mathf.Max(c, uv.x);
                    d = Mathf.Max(d, uv.y);
                }
                minU = a; minV = b; maxU = c; maxV = d;
                flip = def.flipped.ToString();
                idleMaterial = def.material;
                known = true;
                savedThisRun = true;
                CompanionModMain.Say("Skin picture frame: u " + minU.ToString("0.000", Inv) + " to " + maxU.ToString("0.000", Inv) + ", v " +
                                     minV.ToString("0.000", Inv) + " to " + maxV.ToString("0.000", Inv) + ", turned: " + flip + ".");
                Directory.CreateDirectory(Path.GetDirectoryName(FramePath));
                File.WriteAllText(FramePath, string.Join(" ", new[]
                {
                    minU.ToString("R", Inv), minV.ToString("R", Inv), maxU.ToString("R", Inv), maxV.ToString("R", Inv), flip
                }));
            }
            catch (Exception e)
            {
                CompanionModMain.Say("Skin picture frame could not be read: " + e.Message);
                savedThisRun = true;   // do not try (and log) again every frame
            }
        }

        // Whether the place of the frame is known (from the game now, or from the file saved earlier).
        private static bool Ready()
        {
            if (known) return true;
            try
            {
                if (File.Exists(FramePath))
                {
                    string[] p = File.ReadAllText(FramePath).Split(' ');
                    if (p.Length >= 5)
                    {
                        minU = float.Parse(p[0], Inv);
                        minV = float.Parse(p[1], Inv);
                        maxU = float.Parse(p[2], Inv);
                        maxV = float.Parse(p[3], Inv);
                        flip = p[4];
                        known = true;
                        return true;
                    }
                }
            }
            catch (Exception)
            {
            }
            if (!loggedMissing)
            {
                loggedMissing = true;
                CompanionModMain.Say("Skin pictures: the place of the idle frame is not known yet. Open the menu once while playing.");
            }
            return false;
        }

        // The picture of the skin the player wears now (needs a Knight in the game).
        internal static Sprite ForPlayer()
        {
            try
            {
                TryLearn();
                if (!Ready() || idleMaterial == null) return null;
                Texture tex = idleMaterial.mainTexture;
                if (tex == null) return null;

                int w = Mathf.Max(8, Mathf.CeilToInt((maxU - minU) * tex.width));
                int h = Mathf.Max(8, Mathf.CeilToInt((maxV - minV) * tex.height));
                RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                RenderTexture previous = RenderTexture.active;
                Graphics.Blit(tex, rt, new Vector2(maxU - minU, maxV - minV), new Vector2(minU, minV));
                RenderTexture.active = rt;
                var copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                copy.Apply(false);
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                Color32[] px = copy.GetPixels32();
                UnityEngine.Object.Destroy(copy);
                return MakeSprite(px, w, h);
            }
            catch (Exception e)
            {
                CompanionModMain.Say("Skin picture of the player failed: " + e.Message);
                return null;
            }
        }

        // The picture of a skin folder in Mods/Custom Knight/Skins. Made once and kept until the file changes.
        internal static Sprite ForSkin(string folder)
        {
            try
            {
                if (!Ready()) return null;
                string root = CompanionSkin.SkinsRoot();
                if (root == null) return null;
                string path = CompanionSkin.FindSkinFile(Path.Combine(root, folder), "Knight");
                if (path == null) return null;

                string key = path + "|" + File.GetLastWriteTimeUtc(path).Ticks;
                Sprite cached;
                if (cache.TryGetValue(key, out cached) && cached != null) return cached;

                DateTime start = DateTime.UtcNow;
                Texture2D sheet = LoadSheet(path);
                if (sheet == null) return null;
                int W = sheet.width, H = sheet.height;
                int x0 = Mathf.Clamp(Mathf.FloorToInt(minU * W), 0, W - 1);
                int y0 = Mathf.Clamp(Mathf.FloorToInt(minV * H), 0, H - 1);
                int w = Mathf.Clamp(Mathf.CeilToInt((maxU - minU) * W), 1, W - x0);
                int h = Mathf.Clamp(Mathf.CeilToInt((maxV - minV) * H), 1, H - y0);
                Color[] region = sheet.GetPixels(x0, y0, w, h);
                UnityEngine.Object.Destroy(sheet);

                var px = new Color32[region.Length];
                for (int i = 0; i < region.Length; i++) px[i] = region[i];
                Sprite sprite = MakeSprite(px, w, h);
                cache[key] = sprite;
                CompanionModMain.Say("Skin picture of '" + folder + "' made (" + (int)(DateTime.UtcNow - start).TotalMilliseconds + " ms).");
                return sprite;
            }
            catch (Exception e)
            {
                CompanionModMain.Say("Skin picture of '" + folder + "' failed: " + e.Message);
                return null;
            }
        }

        // Reads a PNG. ImageConversion is in a Unity module this project does not reference, so it is called by reflection.
        private static Texture2D LoadSheet(string path)
        {
            if (loadImage == null)
            {
                foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type type = a.GetType("UnityEngine.ImageConversion");
                    if (type == null) continue;
                    loadImage = type.GetMethod("LoadImage", new[] { typeof(Texture2D), typeof(byte[]) });
                    if (loadImage != null) break;
                }
            }
            if (loadImage == null) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            loadImage.Invoke(null, new object[] { tex, File.ReadAllBytes(path) });
            return tex;
        }

        // The cut-out as a sprite. Frames the game keeps turned on their side in the sheet are turned back.
        private static Sprite MakeSprite(Color32[] px, int w, int h)
        {
            if (flip != "None")
            {
                bool clockwise = flip == "TPackerCW";
                px = Rotate(px, w, h, clockwise);
                int t = w; w = h; h = t;
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(px);
            tex.Apply(false);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        // Turns a picture a quarter turn (width and height swap).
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
