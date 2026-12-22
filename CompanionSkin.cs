using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace CompanionMod
{
    // Gives the companion its own skin from the Custom Knight mod's Skins folder.
    //
    // The clone shares its sprite atlases (materials) with the real Knight, and Custom Knight swaps the texture on
    // those shared materials. So the companion keeps the player's skin unless this component puts copies of the
    // materials on its own renderers, with the chosen skin's PNG as texture. Each frame (after the sprite
    // animator has chosen the material) the renderers under the companion are pointed at those copies.
    public class CompanionSkin : MonoBehaviour
    {
        // Skin PNGs matched to a game texture by the texture's name.
        private static readonly string[] NameStems = { "Knight", "Sprint", "Unn", "Shriek", "Wraiths", "VoidSpells", "VS" };
        // Skin PNGs that are also matched by exact size, because their size is unique among the files above.
        private static readonly string[] SizeStems = { "Knight", "Sprint", "Shriek" };

        // Which party slot this skin belongs to (0 to 3). Each slot has its own skin setting.
        public int Slot;

        private string applied;   // null until the first LateUpdate
        private bool active;
        private readonly Dictionary<Material, Material> toClone = new Dictionary<Material, Material>();
        private readonly Dictionary<Material, Material> toOriginal = new Dictionary<Material, Material>();
        private readonly HashSet<Material> unswapped = new HashSet<Material>();
        // Loaded skin textures are shared by every companion (a Knight sheet is 64 MB when loaded).
        private static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        private readonly Dictionary<string, string> files = new Dictionary<string, string>();
        private static readonly Dictionary<string, int[]> sizes = new Dictionary<string, int[]>();
        private readonly List<Renderer> buffer = new List<Renderer>();
        private readonly List<GameObject> tracked = new List<GameObject>();
        private readonly HashSet<string> logged = new HashSet<string>();
        private readonly Dictionary<Material, tk2dSpriteCollectionData> collections = new Dictionary<Material, tk2dSpriteCollectionData>();
        private static readonly Dictionary<string, string> layoutMatch = new Dictionary<string, string>();
        private float nextPrune;
        private static MethodInfo loadImage;

        // Skin folders found in Mods/Custom Knight/Skins (only folders with a Knight.png).
        internal static string SkinsRoot()
        {
            string mods = Path.Combine(Application.dataPath, "Managed/Mods");
            foreach (string folder in new[] { "Custom Knight", "CustomKnight" })
            {
                string path = Path.Combine(Path.Combine(mods, folder), "Skins");
                if (Directory.Exists(path)) return path;
            }
            return null;
        }

        internal static string[] ListSkins()
        {
            var names = new List<string>();
            try
            {
                string root = SkinsRoot();
                if (root != null)
                {
                    foreach (string dir in Directory.GetDirectories(root))
                    {
                        if (FindSkinFile(dir, "Knight") != null) names.Add(Path.GetFileName(dir));
                    }
                }
            }
            catch (System.Exception e)
            {
                CompanionModMain.Say("Could not list skins: " + e.Message);
            }
            names.Sort(System.StringComparer.OrdinalIgnoreCase);
            return names.ToArray();
        }

        // 1.3.1: the path of "<stem>.png" in a skin folder, whatever its capital letters ("knight.png" is found on Linux and
        // macOS too, where file names are case-sensitive). Null when the folder has no such file.
        internal static string FindSkinFile(string dir, string stem)
        {
            try
            {
                string exact = Path.Combine(dir, stem + ".png");
                if (File.Exists(exact)) return exact;
                foreach (string file in Directory.GetFiles(dir, "*.png"))
                {
                    if (string.Equals(Path.GetFileNameWithoutExtension(file), stem, System.StringComparison.OrdinalIgnoreCase))
                        return file;
                }
            }
            catch (System.Exception)
            {
            }
            return null;
        }

        // Frees the loaded skin textures (when the party is rebuilt) so edited skin files are read again.
        internal static void ClearCaches()
        {
            foreach (Texture2D tex in textures.Values)
            {
                if (tex != null) Destroy(tex);
            }
            textures.Clear();
            sizes.Clear();
            layoutMatch.Clear();
        }

        private void OnDestroy()
        {
            // The material copies belong to this companion.
            foreach (Material clone in toOriginal.Keys)
            {
                if (clone != null) Destroy(clone);
            }
        }

        // Effects the companion spawns outside its own hierarchy (fireballs, Crystal Heart effects) are handed
        // over here so they wear the skin too.
        internal void Track(GameObject go)
        {
            if (go == null) return;
            tracked.Add(go);
            if (tracked.Count > 80) tracked.RemoveRange(0, tracked.Count - 80);
        }

        private void LateUpdate()
        {
            string wanted = CompanionModMain.SkinFor(Slot);
            if (applied != wanted) Apply(wanted);

            Swap(gameObject);
            for (int i = tracked.Count - 1; i >= 0; i--)
            {
                if (tracked[i] == null) tracked.RemoveAt(i);
                else Swap(tracked[i]);
            }

            if (Time.time >= nextPrune)
            {
                nextPrune = Time.time + 5f;
                Prune();
            }
        }

        // Drops copies whose game material no longer exists (effects use per-object materials).
        private void Prune()
        {
            List<Material> dead = null;
            foreach (Material original in toClone.Keys)
            {
                if (original == null)
                {
                    if (dead == null) dead = new List<Material>();
                    dead.Add(original);
                }
            }
            if (dead != null)
            {
                foreach (Material original in dead)
                {
                    Material clone;
                    if (toClone.TryGetValue(original, out clone))
                    {
                        toClone.Remove(original);
                        toOriginal.Remove(clone);
                        if (clone != null) Destroy(clone);
                    }
                }
            }
            unswapped.RemoveWhere(m => m == null);

            List<Material> deadCollections = null;
            foreach (Material key in collections.Keys)
            {
                if (key == null)
                {
                    if (deadCollections == null) deadCollections = new List<Material>();
                    deadCollections.Add(key);
                }
            }
            if (deadCollections != null)
            {
                foreach (Material key in deadCollections) collections.Remove(key);
            }
        }

        private void Swap(GameObject root)
        {
            root.GetComponentsInChildren<Renderer>(true, buffer);
            for (int i = 0; i < buffer.Count; i++)
            {
                Renderer mr = buffer[i];
                Material current = mr != null ? mr.sharedMaterial : null;
                if (current == null) continue;

                if (active)
                {
                    Material clone, original;
                    if (toClone.TryGetValue(current, out clone))
                    {
                        // A shared game material: use the companion's copy.
                        mr.sharedMaterial = clone;
                    }
                    else if (toOriginal.TryGetValue(current, out original))
                    {
                        // Already a copy. Switch back only if the current skin no longer replaces that material.
                        Material valid;
                        if (!toClone.TryGetValue(original, out valid) || valid != current) mr.sharedMaterial = original;
                    }
                    else if (!unswapped.Contains(current))
                    {
                        clone = MakeClone(current, CollectionOf(mr));
                        if (clone != null) mr.sharedMaterial = clone;
                    }
                }
                else
                {
                    Material original;
                    if (toOriginal.TryGetValue(current, out original)) mr.sharedMaterial = original;
                }
            }
        }

        private void Apply(string skin)
        {
            applied = skin;
            files.Clear();
            sizes.Clear();
            unswapped.Clear();
            logged.Clear();

            string dir = null;
            if (skin.Length > 0)
            {
                string root = SkinsRoot();
                if (root != null) dir = Path.Combine(root, skin);
                if (dir == null || !Directory.Exists(dir))
                {
                    CompanionModMain.Say("Companion " + (Slot + 1) + " skin folder not found: " + skin);
                    dir = null;
                }
            }

            active = dir != null;
            if (active)
            {
                foreach (string stem in NameStems)
                {
                    string path = FindSkinFile(dir, stem);
                    if (path != null) files[stem] = path;
                }
                CompanionModMain.Say("Companion " + (Slot + 1) + " skin '" + skin + "': " + files.Count + " texture files (" +
                                     string.Join(", ", new List<string>(files.Keys).ToArray()) + ").");
            }
            else
            {
                CompanionModMain.Say("Companion " + (Slot + 1) + " uses the player's skin.");
            }

            // Re-point the copies that already exist. Materials the new skin has no file for go back to the shared
            // ones (their renderers are switched back in LateUpdate).
            var originals = new List<Material>(toClone.Keys);
            foreach (Material original in originals)
            {
                tk2dSpriteCollectionData coll;
                collections.TryGetValue(original, out coll);
                Texture2D tex = active ? Resolve(original, coll) : null;
                Material clone = toClone[original];
                if (tex != null)
                {
                    clone.mainTexture = tex;
                }
                else
                {
                    toClone.Remove(original);
                    if (active) unswapped.Add(original);
                }
            }
        }

        // The sprite collection the renderer draws from (null when it is not a tk2d sprite).
        private static tk2dSpriteCollectionData CollectionOf(Renderer r)
        {
            try
            {
                tk2dBaseSprite sprite = r != null ? r.GetComponent<tk2dBaseSprite>() : null;
                if (sprite != null) return sprite.Collection;
            }
            catch
            {
            }
            return null;
        }

        private static string NameOf(tk2dSpriteCollectionData coll)
        {
            return coll != null && coll.spriteCollectionName != null ? coll.spriteCollectionName : "";
        }

        private Material MakeClone(Material original, tk2dSpriteCollectionData coll)
        {
            collections[original] = coll;
            Texture2D tex = Resolve(original, coll);
            Texture t = original.mainTexture;
            string texName = (t != null ? t.name + " " + t.width + "x" + t.height : "none") + ", collection '" + NameOf(coll) + "'";
            if (tex == null)
            {
                unswapped.Add(original);
                if (logged.Add("keep " + original.name + " " + texName))
                    CompanionModMain.Say("Skin: material '" + original.name + "' (texture " + texName + ") keeps the player's look.");
                return null;
            }

            Material clone = new Material(original);
            clone.name = original.name + " (companion skin)";
            clone.mainTexture = tex;
            toClone[original] = clone;
            toOriginal[clone] = original;
            if (logged.Add("use " + original.name + " " + texName))
                CompanionModMain.Say("Skin: material '" + original.name + "' (texture " + texName + ") uses the companion skin.");
            return clone;
        }

        // The skin texture for a game material, or null when no skin file matches it.
        private Texture2D Resolve(Material material, tk2dSpriteCollectionData coll)
        {
            Texture t = material.mainTexture;
            if (t == null) return null;

            string name = t.name;
            int cut = name.IndexOf(" (Instance)", System.StringComparison.Ordinal);
            if (cut >= 0) name = name.Substring(0, cut);

            string path;
            foreach (string stem in NameStems)
            {
                if (string.Equals(stem, name, System.StringComparison.OrdinalIgnoreCase) && files.TryGetValue(stem, out path))
                    return LoadTexture(path);
            }

            // Several skin files share one size (VS, Wraiths, VoidSpells) and the game's texture has no name, so
            // work out which file it is from how the collection's sprites sit on the sheet.
            if (coll != null)
            {
                string stem = MatchLayout(material, coll);
                if (stem != null && files.TryGetValue(stem, out path)) return LoadTexture(path);
            }

            string found = null;
            int count = 0;
            foreach (string stem in SizeStems)
            {
                if (!files.TryGetValue(stem, out path)) continue;
                int[] size = ImageSize(path);
                if (size != null && size[0] == t.width && size[1] == t.height)
                {
                    found = stem;
                    count++;
                }
            }
            return count == 1 ? LoadTexture(files[found]) : null;
        }

        // Which skin file belongs to a sprite collection, judged from the sheet's layout. Every skin sheet keeps the
        // game's layout, and a collection's sprites are tight boxes around their pictures. So on the right file each
        // box is touched by pixels on all four inner edges and is clear just outside; on the wrong file it is not.
        // Returns the stem, or null when no file is clearly the right one.
        private string MatchLayout(Material material, tk2dSpriteCollectionData coll)
        {
            Texture t = material.mainTexture;
            if (t == null) return null;

            string key = applied + "|" + NameOf(coll) + "|" + t.width + "x" + t.height;
            string cached;
            if (layoutMatch.TryGetValue(key, out cached)) return cached.Length > 0 ? cached : null;

            string best = null;
            float bestScore = 0f, secondScore = 0f;
            var report = new List<string>();
            foreach (string stem in NameStems)
            {
                string path;
                if (!files.TryGetValue(stem, out path)) continue;
                int[] size = ImageSize(path);
                if (size == null || size[0] != t.width || size[1] != t.height) continue;
                Texture2D tex = LoadTexture(path);
                if (tex == null) continue;

                float score = LayoutScore(tex.GetPixels32(), tex.width, tex.height, coll);
                report.Add(stem + " " + score.ToString("0.00"));
                if (score > bestScore)
                {
                    secondScore = bestScore;
                    bestScore = score;
                    best = stem;
                }
                else if (score > secondScore)
                {
                    secondScore = score;
                }
            }

            string result = null;
            if (best != null && bestScore >= 0.65f && bestScore >= secondScore + 0.1f) result = best;
            string how = "box edges";

            // The spell sheets (VS, Wraiths, VoidSpells) are the same size and the box test cannot tell them apart.
            // Every skin sheet keeps the game's layout, so the shape of the picture itself decides: the file whose
            // opaque areas overlap the game's own sheet best is the right one.
            if (result == null && report.Count > 0)
            {
                var maskReport = new List<string>();
                string byMask = MatchMask(material, maskReport);
                if (maskReport.Count > 0) report.Add("shape: " + string.Join(", ", maskReport.ToArray()));
                if (byMask != null)
                {
                    result = byMask;
                    how = "shape overlap";
                }
            }

            layoutMatch[key] = result ?? "";
            if (report.Count > 0)
                CompanionModMain.Say("Skin: collection '" + NameOf(coll) + "' sheet scores: " +
                                     string.Join("; ", report.ToArray()) + " -> " +
                                     (result != null ? result + " (by " + how + ")" : "no clear match"));
            return result;
        }

        // Which skin file belongs to a game sheet, judged from where the sheet is opaque (see MatchLayout).
        private string MatchMask(Material material, List<string> report)
        {
            Texture t = material.mainTexture;
            if (t == null) return null;
            try
            {
                byte[] game = AlphaMask(t);
                if (game == null) return null;

                string best = null;
                float bestScore = 0f, secondScore = 0f;
                foreach (string stem in NameStems)
                {
                    string path;
                    if (!files.TryGetValue(stem, out path)) continue;
                    int[] size = ImageSize(path);
                    if (size == null || size[0] != t.width || size[1] != t.height) continue;
                    Texture2D tex = LoadTexture(path);
                    if (tex == null) continue;
                    byte[] mask = AlphaMask(tex);
                    if (mask == null) continue;

                    int inter = 0, union = 0;
                    for (int i = 0; i < game.Length; i++)
                    {
                        bool a = game[i] != 0, b = mask[i] != 0;
                        if (a || b) union++;
                        if (a && b) inter++;
                    }
                    float score = union > 0 ? (float)inter / union : 0f;
                    report.Add(stem + " " + score.ToString("0.00"));
                    if (score > bestScore)
                    {
                        secondScore = bestScore;
                        bestScore = score;
                        best = stem;
                    }
                    else if (score > secondScore)
                    {
                        secondScore = score;
                    }
                }
                return best != null && bestScore >= 0.4f && bestScore >= secondScore + 0.12f ? best : null;
            }
            catch (System.Exception e)
            {
                CompanionModMain.Say("Skin shape check failed: " + e.Message);
                return null;
            }
        }

        // A coarse picture of where a texture is opaque: 256 x 256, 1 = visible. The texture is shrunk on the GPU in
        // halving steps so thin lines are not lost.
        private static byte[] AlphaMask(Texture src)
        {
            const int N = 256;
            RenderTexture previous = RenderTexture.active;
            RenderTexture current = null;
            try
            {
                int size = Mathf.Max(src.width, src.height);
                Texture from = src;
                while (size > N)
                {
                    size = Mathf.Max(N, size / 2);
                    RenderTexture next = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32,
                                                                    RenderTextureReadWrite.Linear);
                    Graphics.Blit(from, next);
                    if (current != null) RenderTexture.ReleaseTemporary(current);
                    current = next;
                    from = next;
                }
                if (current == null)
                {
                    current = RenderTexture.GetTemporary(N, N, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                    Graphics.Blit(src, current);
                }

                RenderTexture.active = current;
                var read = new Texture2D(current.width, current.height, TextureFormat.RGBA32, false);
                read.ReadPixels(new Rect(0, 0, current.width, current.height), 0, 0);
                Color32[] px = read.GetPixels32();
                Destroy(read);

                var mask = new byte[px.Length];
                for (int i = 0; i < px.Length; i++) mask[i] = (byte)(px[i].a > 40 ? 1 : 0);
                return mask;
            }
            finally
            {
                RenderTexture.active = previous;
                if (current != null) RenderTexture.ReleaseTemporary(current);
            }
        }

        private static float LayoutScore(Color32[] px, int w, int h, tk2dSpriteCollectionData coll)
        {
            try
            {
                tk2dSpriteDefinition[] defs = coll.spriteDefinitions;
                if (defs == null || defs.Length == 0) return 0f;

                int stride = Mathf.Max(1, defs.Length / 80);
                int tested = 0;
                float total = 0f;
                for (int i = 0; i < defs.Length; i += stride)
                {
                    tk2dSpriteDefinition d = defs[i];
                    if (d == null || d.uvs == null || d.uvs.Length < 4) continue;

                    float minU = 1f, minV = 1f, maxU = 0f, maxV = 0f;
                    foreach (Vector2 uv in d.uvs)
                    {
                        if (uv.x < minU) minU = uv.x;
                        if (uv.x > maxU) maxU = uv.x;
                        if (uv.y < minV) minV = uv.y;
                        if (uv.y > maxV) maxV = uv.y;
                    }
                    int x0 = Mathf.RoundToInt(minU * w), x1 = Mathf.RoundToInt(maxU * w);
                    int y0 = Mathf.RoundToInt(minV * h), y1 = Mathf.RoundToInt(maxV * h);
                    if (x1 - x0 < 8 || y1 - y0 < 8) continue;   // too small to judge

                    tested++;
                    total += SpriteFit(px, w, h, x0, y0, x1, y1);
                }
                return tested > 0 ? total / tested : 0f;
            }
            catch (System.Exception e)
            {
                CompanionModMain.Say("Skin layout check failed: " + e.Message);
                return 0f;
            }
        }

        // 1 when the box looks like a tight box around a picture on this sheet, down to 0.
        private static float SpriteFit(Color32[] px, int w, int h, int x0, int y0, int x1, int y1)
        {
            int touched = 0;
            if (StripHasPixels(px, w, h, x0, y0, x1, y0 + 2)) touched++;       // bottom
            if (StripHasPixels(px, w, h, x0, y1 - 2, x1, y1)) touched++;       // top
            if (StripHasPixels(px, w, h, x0, y0, x0 + 2, y1)) touched++;       // left
            if (StripHasPixels(px, w, h, x1 - 2, y0, x1, y1)) touched++;       // right

            int samples = 0, opaque = 0;
            for (int x = x0; x < x1; x += 2)
            {
                samples += 2;
                if (OpaqueAt(px, w, h, x, y0 - 3)) opaque++;
                if (OpaqueAt(px, w, h, x, y1 + 2)) opaque++;
            }
            for (int y = y0; y < y1; y += 2)
            {
                samples += 2;
                if (OpaqueAt(px, w, h, x0 - 3, y)) opaque++;
                if (OpaqueAt(px, w, h, x1 + 2, y)) opaque++;
            }
            float outside = samples > 0 ? (float)opaque / samples : 0f;
            float clean = 1f - Mathf.Min(1f, outside * 2f);
            return (touched / 4f) * 0.6f + clean * 0.4f;
        }

        private static bool StripHasPixels(Color32[] px, int w, int h, int xa, int ya, int xb, int yb)
        {
            for (int y = ya; y < yb; y++)
            {
                for (int x = xa; x < xb; x += 1)
                {
                    if (OpaqueAt(px, w, h, x, y)) return true;
                }
            }
            return false;
        }

        private static bool OpaqueAt(Color32[] px, int w, int h, int x, int y)
        {
            if (x < 0 || y < 0 || x >= w || y >= h) return false;
            return px[y * w + x].a > 20;
        }

        // Width and height from the PNG header.
        private int[] ImageSize(string path)
        {
            int[] size;
            if (sizes.TryGetValue(path, out size)) return size;
            try
            {
                using (FileStream fs = File.OpenRead(path))
                {
                    byte[] header = new byte[24];
                    if (fs.Read(header, 0, 24) == 24)
                    {
                        int w = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
                        int h = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
                        size = new[] { w, h };
                    }
                }
            }
            catch
            {
                size = null;
            }
            sizes[path] = size;
            return size;
        }

        private Texture2D LoadTexture(string path)
        {
            Texture2D tex;
            if (textures.TryGetValue(path, out tex) && tex != null) return tex;

            try
            {
                if (loadImage == null)
                {
                    // ImageConversion lives in a Unity module this project does not reference.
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
                    CompanionModMain.Say("ImageConversion.LoadImage not found; skins disabled.");
                    return null;
                }

                tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                loadImage.Invoke(null, new object[] { tex, File.ReadAllBytes(path) });
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.name = Path.GetFileNameWithoutExtension(path) + " (companion)";
                textures[path] = tex;
                return tex;
            }
            catch (System.Exception e)
            {
                CompanionModMain.Say("Could not load skin texture " + path + ": " + e.Message);
                return null;
            }
        }
    }
}
