using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace CompanionMod
{
    // 1.3.0: which mask a companion's health bar uses. Besides the five drawn in code (see CompanionMasks), any PNG picture
    // in Mods/CompanionMod/masks is a style of its own. A picture is the full mask; the empty one is made from it
    // (dimmed), or taken from a file of the same name ending in _empty.png. A picture on a plain white background works
    // too: the white around the mask is made see-through.
    //
    // A style is stored as its name: empty = the slot's own mask, "Deer", "Moose", "Beetle", "Rhino" or "Wasp" for the
    // drawn ones, and "file:<name>" for a picture.
    internal static class MaskStyles
    {
        internal static readonly string[] BuiltIn = { "Deer", "Moose", "Beetle", "Rhino", "Wasp" };
        internal const string FilePrefix = "file:";

        private const float PictureHeight = 0.5f;     // height of a picture mask in world units
        private const float PictureMaxWidth = 0.42f;  // masks are 0.46 apart, so a wider picture is made smaller

        private static readonly Dictionary<string, Sprite[]> pictures = new Dictionary<string, Sprite[]>();   // [0] full, [1] empty
        private static readonly HashSet<string> failed = new HashSet<string>();
        private static MethodInfo loadImage;

        internal static string Folder
        {
            get { return Path.Combine(Application.dataPath, "Managed/Mods/CompanionMod/masks"); }
        }

        // Hollow Knight's own plain mask (no horns): what every companion wears when nothing else is chosen. The five drawn
        // masks with horns are there to tell companions apart.
        internal const string Plain = "Hollow Knight";

        // The drawn mask a companion wears when nothing else is chosen.
        internal static string Default(int slot)
        {
            return Plain;
        }

        internal static int BuiltInIndex(string style)
        {
            return System.Array.IndexOf(BuiltIn, style);
        }

        // ---------------------------------------------------------------- menu

        // Makes the folder and a short explanation inside it.
        internal static void EnsureFolder()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                string note = Path.Combine(Folder, "README.txt");
                if (File.Exists(note) && File.ReadAllText(note).Contains("copies of the built-in")) return;
                File.WriteAllText(note,
                    "Your own health bar masks\r\n" +
                    "=========================\r\n" +
                    "Put a PNG picture of a mask in this folder. It then shows up in the menu, in each companion's\r\n" +
                    "'healthbar' setting, next to the built-in masks.\r\n\r\n" +
                    "- The picture is the FULL mask. The empty mask (a lost health point) is made from it, dimmed.\r\n" +
                    "  To draw the empty one yourself, save it next to it with _empty added: Mask.png and Mask_empty.png\r\n" +
                    "  (the same size as the first).\r\n" +
                    "- A see-through background is best. A plain white background works too: the white around the mask\r\n" +
                    "  is removed when the picture is loaded.\r\n" +
                    "- Any size works, it is scaled to about the height of the built-in masks. Tall pictures are fine.\r\n" +
                    "- The picture is read again each time you open the mod menu.\r\n\r\n" +
                    "The files named Deer, Moose, Beetle, Rhino, Wasp and Hollow Knight (each with an _empty copy) are copies of the\r\n" +
                    "built-in masks, written here as examples. They are not extra choices in the menu, and changing them changes\r\n" +
                    "nothing. To make your own from one, copy it and give the copy another name.\r\n",
                    new System.Text.UTF8Encoding(false));
            }
            catch (System.Exception e)
            {
                CompanionModMain.Say("Mask folder could not be made: " + e.Message);
            }
        }

        // The names (without .png) of the pictures in the folder, not counting the _empty ones.
        internal static string[] ListFiles()
        {
            var names = new List<string>();
            try
            {
                if (Directory.Exists(Folder))
                {
                    foreach (string file in Directory.GetFiles(Folder, "*.png"))
                    {
                        string name = Path.GetFileNameWithoutExtension(file);
                        if (name.EndsWith("_empty", System.StringComparison.OrdinalIgnoreCase)) continue;
                        if (IsBuiltInName(name)) continue;   // the copies of the built-in masks are examples, not extra choices
                        names.Add(name);
                    }
                }
            }
            catch (System.Exception e)
            {
                CompanionModMain.Say("Could not list masks: " + e.Message);
            }
            names.Sort(System.StringComparer.OrdinalIgnoreCase);
            return names.ToArray();
        }

        // The menu's choices: Default, the drawn masks, then the pictures.
        internal static string[] MenuValues(string[] files)
        {
            string[] values = new string[1 + BuiltIn.Length + files.Length];
            values[0] = Loc.T("Default");
            for (int i = 0; i < BuiltIn.Length; i++) values[1 + i] = Loc.T(BuiltIn[i]);
            for (int i = 0; i < files.Length; i++) values[1 + BuiltIn.Length + i] = Short(files[i]);
            return values;
        }

        private static string Short(string name)
        {
            const int Max = 10;
            return name.Length <= Max ? name : name.Substring(0, Max - 1).TrimEnd() + "...";
        }

        internal static string FromIndex(int index, string[] files)
        {
            if (index <= 0) return "";
            if (index <= BuiltIn.Length) return BuiltIn[index - 1];
            int file = index - 1 - BuiltIn.Length;
            return file < files.Length ? FilePrefix + files[file] : "";
        }

        internal static int ToIndex(string style, string[] files)
        {
            if (string.IsNullOrEmpty(style)) return 0;
            int built = BuiltInIndex(style);
            if (built >= 0) return 1 + built;
            if (style.StartsWith(FilePrefix, System.StringComparison.Ordinal))
            {
                int file = System.Array.IndexOf(files, style.Substring(FilePrefix.Length));
                if (file >= 0) return 1 + BuiltIn.Length + file;
            }
            return 0;
        }

        // ---------------------------------------------------------------- pictures

        // Forget the loaded pictures, so a changed file is read again.
        internal static void ClearPictures()
        {
            pictures.Clear();
            failed.Clear();
        }

        internal static bool TryGetPicture(string style, out Sprite full, out Sprite empty)
        {
            full = null;
            empty = null;
            if (failed.Contains(style)) return false;

            Sprite[] pair;
            if (!pictures.TryGetValue(style, out pair) || pair[0] == null || pair[1] == null)
            {
                pair = Build(style.Substring(FilePrefix.Length));
                if (pair == null)
                {
                    failed.Add(style);
                    return false;
                }
                pictures[style] = pair;
            }
            full = pair[0];
            empty = pair[1];
            return true;
        }

        private static Sprite[] Build(string name)
        {
            try
            {
                string path = Path.Combine(Folder, name + ".png");
                if (!File.Exists(path))
                {
                    CompanionModMain.Say("Mask picture '" + name + "' was not found; the usual mask is used.");
                    return null;
                }

                int w, h;
                Color32[] full = ReadPicture(path, out w, out h);
                if (full == null) return null;
                ClearWhiteBackground(full, w, h);

                // The empty mask: a file of its own if there is one (same size), else the full one dimmed.
                Color32[] emptyPx = null;
                string emptyPath = Path.Combine(Folder, name + "_empty.png");
                if (File.Exists(emptyPath))
                {
                    int ew, eh;
                    emptyPx = ReadPicture(emptyPath, out ew, out eh);
                    if (emptyPx != null && ew == w && eh == h) ClearWhiteBackground(emptyPx, ew, eh);
                    else
                    {
                        if (emptyPx != null)
                            CompanionModMain.Say("Mask picture '" + name + "_empty' is not the same size as '" + name + "'; it is dimmed from the full one instead.");
                        emptyPx = null;
                    }
                }
                return PairFrom(full, w, h, emptyPx, name);
            }
            catch (System.Exception e)
            {
                CompanionModMain.Say("Mask picture '" + name + "' could not be used: " + e.Message);
                return null;
            }
        }

        // The full and the empty sprite from the pixels of a full mask (and of an empty one of the same size, or null: dimmed).
        private static Sprite[] PairFrom(Color32[] full, int w, int h, Color32[] emptyPx, string label)
        {
            // Cut away the empty border, so the mask stands right on the head gap and in the middle of its place.
            int minX = w, minY = h, maxX = -1, maxY = -1;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (full[y * w + x].a <= 10) continue;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
            if (maxX < 0)
            {
                CompanionModMain.Say("Mask picture '" + label + "' is empty (nothing but see-through); the usual mask is used.");
                return null;
            }
            int cw = maxX - minX + 1, ch = maxY - minY + 1;
            Color32[] fullCut = Cut(full, w, minX, minY, cw, ch);
            Color32[] emptyCut = emptyPx != null ? Cut(emptyPx, w, minX, minY, cw, ch) : Dim(fullCut);

            float height = PictureHeight;
            float width = height * cw / ch;
            if (width > PictureMaxWidth)
            {
                width = PictureMaxWidth;
                height = width * ch / cw;
            }
            float pixelsPerUnit = ch / height;

            var pair = new Sprite[2];
            pair[0] = MakeSprite(fullCut, cw, ch, pixelsPerUnit);
            pair[1] = MakeSprite(emptyCut, cw, ch, pixelsPerUnit);
            CompanionModMain.Say("Mask picture '" + label + "' loaded (" + w + " x " + h + ", used at " + cw + " x " + ch + ").");
            return pair;
        }

        // ---------------------------------------------------------------- the game's own mask

        private static Sprite[] hudPair;
        private static float hudNextTry;
        private static int hudFails;

        // Hollow Knight's own health mask, taken from the game's HUD (the picture is the game's, used while the game runs; it
        // is not stored in the mod). It is looked for every few seconds until the HUD is there. False while it is not found
        // (then the plain drawn mask is used).
        internal static bool TryGetHudMask(out Sprite full, out Sprite empty)
        {
            full = null;
            empty = null;
            if (hudPair != null && hudPair[0] != null && hudPair[1] != null)
            {
                full = hudPair[0];
                empty = hudPair[1];
                return true;
            }
            if (hudFails >= 3 || Time.unscaledTime < hudNextTry) return false;
            hudNextTry = Time.unscaledTime + 3f;
            try
            {
                Color32[] fullPx, emptyPx;
                int w, h;
                int result = HudMask.Read(out fullPx, out emptyPx, out w, out h);
                if (result == HudMask.NotThere) return false;
                if (result == HudMask.Failed)
                {
                    hudFails++;
                    return false;
                }
                hudPair = PairFrom(fullPx, w, h, emptyPx, Plain + " (game)");
                if (hudPair == null)
                {
                    hudFails++;
                    return false;
                }
                full = hudPair[0];
                empty = hudPair[1];
                SaveCopy(hudPair[0].texture, Plain + ".png", true);
                SaveCopy(hudPair[1].texture, Plain + "_empty.png", true);
                return true;
            }
            catch (System.Exception e)
            {
                hudFails++;
                CompanionModMain.Say("The game's mask could not be read: " + e.Message);
                return false;
            }
        }

        // ---------------------------------------------------------------- copies of the built-in masks

        private static bool exported;
        private static MethodInfo encodePng;

        // Writes the drawn masks (Deer, Moose, ...) as PNG files into the masks folder, with their empty versions, once per
        // start and only when the file is not there yet. They are examples: copy one, give it another name and draw on it
        // to make your own. They are not in the menu list themselves (the built-in masks already are).
        internal static void ExportBuiltIns()
        {
            if (exported) return;
            exported = true;
            try
            {
                EnsureFolder();
                foreach (string style in BuiltIn)
                {
                    Sprite full, empty;
                    if (!CompanionMasks.GetSprites(style, out full, out empty)) continue;
                    SaveCopy(full.texture, style + ".png");
                    SaveCopy(empty.texture, style + "_empty.png");
                }
            }
            catch (System.Exception e)
            {
                CompanionModMain.Say("The mask copies could not be written: " + e.Message);
            }
        }

        private static bool IsBuiltInName(string name)
        {
            if (string.Equals(name, Plain, System.StringComparison.OrdinalIgnoreCase)) return true;
            foreach (string style in BuiltIn)
                if (string.Equals(name, style, System.StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static void SaveCopy(Texture2D tex, string fileName, bool overwrite = false)
        {
            try
            {
                string path = Path.Combine(Folder, fileName);
                if (tex == null || (!overwrite && File.Exists(path))) return;
                if (encodePng == null)
                {
                    foreach (Assembly a in System.AppDomain.CurrentDomain.GetAssemblies())
                    {
                        System.Type type = a.GetType("UnityEngine.ImageConversion");
                        if (type == null) continue;
                        encodePng = type.GetMethod("EncodeToPNG", new[] { typeof(Texture2D) });
                        if (encodePng != null) break;
                    }
                }
                if (encodePng == null) return;
                byte[] bytes = (byte[])encodePng.Invoke(null, new object[] { tex });
                if (bytes != null) File.WriteAllBytes(path, bytes);
            }
            catch (System.Exception e)
            {
                CompanionModMain.Say("Mask copy '" + fileName + "' could not be written: " + e.Message);
            }
        }

        private static Sprite MakeSprite(Color32[] px, int w, int h, float pixelsPerUnit)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(px);
            tex.Apply(false);
            // The bottom middle of the picture is the pivot, like the built-in masks.
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), pixelsPerUnit);
        }

        private static Color32[] Cut(Color32[] src, int width, int x0, int y0, int cw, int ch)
        {
            var result = new Color32[cw * ch];
            for (int y = 0; y < ch; y++)
            {
                for (int x = 0; x < cw; x++) result[y * cw + x] = src[(y0 + y) * width + x0 + x];
            }
            return result;
        }

        // Dark and a little see-through, the way the built-in empty masks look.
        private static Color32[] Dim(Color32[] src)
        {
            var result = new Color32[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                Color32 c = src[i];
                float lum = (0.3f * c.r + 0.59f * c.g + 0.11f * c.b) / 255f;
                byte v = (byte)Mathf.RoundToInt(35f + 70f * lum);
                result[i] = new Color32(v, v, v, (byte)Mathf.RoundToInt(c.a * 0.6f));
            }
            return result;
        }

        private static bool LightAndSolid(Color32 c)
        {
            return c.a > 200 && c.r > 225 && c.g > 225 && c.b > 225;
        }

        // A picture saved on a plain white background: the white that is connected to the border becomes see-through.
        // (The white inside the mask's outline stays.) Only done when all four corners are white.
        private static void ClearWhiteBackground(Color32[] px, int w, int h)
        {
            if (!LightAndSolid(px[0]) || !LightAndSolid(px[w - 1]) ||
                !LightAndSolid(px[(h - 1) * w]) || !LightAndSolid(px[h * w - 1])) return;

            var seen = new bool[px.Length];
            var stack = new Stack<int>();
            for (int x = 0; x < w; x++)
            {
                stack.Push(x);
                stack.Push((h - 1) * w + x);
            }
            for (int y = 0; y < h; y++)
            {
                stack.Push(y * w);
                stack.Push(y * w + w - 1);
            }

            while (stack.Count > 0)
            {
                int i = stack.Pop();
                if (seen[i]) continue;
                seen[i] = true;
                if (!LightAndSolid(px[i])) continue;

                px[i] = new Color32(px[i].r, px[i].g, px[i].b, 0);
                int x = i % w, y = i / w;
                if (x > 0 && !seen[i - 1]) stack.Push(i - 1);
                if (x < w - 1 && !seen[i + 1]) stack.Push(i + 1);
                if (y > 0 && !seen[i - w]) stack.Push(i - w);
                if (y < h - 1 && !seen[i + w]) stack.Push(i + w);
            }
        }

        // Reads a PNG. ImageConversion is in a Unity module this project does not reference, so it is called by reflection
        // (the skins do the same).
        private static Color32[] ReadPicture(string path, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (loadImage == null)
            {
                foreach (Assembly a in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    System.Type type = a.GetType("UnityEngine.ImageConversion");
                    if (type == null) continue;
                    loadImage = type.GetMethod("LoadImage", new[] { typeof(Texture2D), typeof(byte[]) });
                    if (loadImage != null) break;
                }
            }
            if (loadImage == null)
            {
                CompanionModMain.Say("ImageConversion.LoadImage not found; mask pictures are not available.");
                return null;
            }

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            loadImage.Invoke(null, new object[] { tex, File.ReadAllBytes(path) });
            width = tex.width;
            height = tex.height;
            Color32[] px = tex.GetPixels32();
            Object.Destroy(tex);
            return px;
        }
    }
}
