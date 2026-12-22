using System;
using System.Collections.Generic;
using Satchel.BetterMenus;
using UnityEngine;

namespace CompanionMod
{
    // The Appearance page: two columns side by side, "Companion skins" on the left (Custom Knight skins) and "Health bar
    // skins" on the right (mask styles). The first row picks which companion is being changed. Pressing an entry chooses
    // it for that companion; the chosen entry has a ">" in front. The page is built each time it is opened, so new skin
    // folders and new mask pictures show up without restarting the game.
    internal static class AppearancePage
    {
        private const float ColumnGap = 1000f;  // distance between the two columns
        private const float IconX = 330f;       // the picture of an entry sits this far right of the middle of its button
        private const float IconSize = 80f;

        private static int slot;   // 0 to 3 the four slots, 4 the extra Hornet
        private static string[] skins = new string[0];
        private static string[] maskFiles = new string[0];
        private static string[] skinNames = new string[0];
        private static string[] maskNames = new string[0];
        private static readonly List<MenuButton> skinButtons = new List<MenuButton>();
        private static readonly List<MenuButton> maskButtons = new List<MenuButton>();
        private static Sprite[] skinPictures = new Sprite[0];

        internal static Menu Build()
        {
            slot = 0;
            skinButtons.Clear();
            maskButtons.Clear();

            MaskStyles.EnsureFolder();
            MaskStyles.ExportBuiltIns();   // example copies of the built-in masks, once per start
            MaskStyles.ClearPictures();   // pictures that changed are read again
            maskFiles = MaskStyles.ListFiles();
            maskNames = MaskStyles.MenuValues(maskFiles);
            skins = CompanionSkin.ListSkins();
            skinNames = new string[skins.Length + 1];
            skinNames[0] = Loc.T("As player");
            for (int i = 0; i < skins.Length; i++) skinNames[i + 1] = ShortName(skins[i]);

            // The pictures after the names: the player's own skin, each skin folder, each mask.
            skinPictures = new Sprite[skinNames.Length];
            skinPictures[0] = SkinIcons.ForPlayer();
            for (int i = 0; i < skins.Length; i++) skinPictures[i + 1] = SkinIcons.ForSkin(skins[i]);

            var rows = new List<Element>();

            string[] who = new string[CompanionModMain.TotalSlots - 1];   // Regret (the last slot) is not listed: no skin or health bar choice
            for (int i = 0; i < CompanionModMain.MaxSlots; i++) who[i] = Loc.F("Companion {0}", i + 1);
            who[4] = Loc.T("Extra Hornet");
            rows.Add(new HorizontalOption(Loc.T("Companion"), Loc.T("Whose skin and health bar you are changing."), who,
                v =>
                {
                    slot = v;
                    RefreshMarks();
                },
                () => slot, "who"));

            rows.Add(new MenuRow(new List<Element>
            {
                new TextPanel(Loc.T("Companion skins"), 750f, 40, "head-skins"),
                new TextPanel(Loc.T("Health bar skins"), 750f, 40, "head-masks")
            }, "heads") { XDelta = ColumnGap });

            int count = Math.Max(skinNames.Length, maskNames.Length);
            for (int i = 0; i < count; i++)
            {
                int index = i;
                Element left, right;
                if (index < skinNames.Length)
                {
                    var b = new MenuButton(SkinLabel(index), "", _ => ChooseSkin(index), false, "skin" + index);
                    b.OnBuilt += () => SetPicture(b, skinPictures[index]);
                    skinButtons.Add(b);
                    left = b;
                }
                else left = new TextPanel(" ", 750f, 30, "padl" + index);
                if (index < maskNames.Length)
                {
                    var b = new MenuButton(MaskLabel(index), "", _ => ChooseMask(index), false, "mask" + index);
                    b.OnBuilt += () => SetPicture(b, MaskPicture(index));
                    maskButtons.Add(b);
                    right = b;
                }
                else right = new TextPanel(" ", 750f, 30, "padr" + index);
                rows.Add(new MenuRow(new List<Element> { left, right }, "row" + index) { XDelta = ColumnGap });
            }

            return new Menu(Loc.T("Appearance"), rows.ToArray());
        }

        private static void ChooseSkin(int index)
        {
            // Hornet and the extra Hornet have no skins.
            if (slot < CompanionModMain.MaxSlots && CompanionModMain.SlotType(slot) != 2)
                CompanionModMain.SetSkin(slot, index <= 0 || index > skins.Length ? "" : skins[index - 1]);
            RefreshMarks();
        }

        private static void ChooseMask(int index)
        {
            CompanionModMain.SetMask(slot, MaskStyles.FromIndex(index, maskFiles));
            RefreshMarks();
        }

        // Puts the ">" in front of what the chosen companion uses now.
        private static void RefreshMarks()
        {
            for (int i = 0; i < skinButtons.Count; i++)
            {
                skinButtons[i].Name = SkinLabel(i);
                skinButtons[i].Update();
            }
            for (int i = 0; i < maskButtons.Count; i++)
            {
                maskButtons[i].Name = MaskLabel(i);
                maskButtons[i].Update();
            }
            // "Default" is the drawn mask of the chosen companion's slot, so its picture changes with the companion.
            if (maskButtons.Count > 0) SetPicture(maskButtons[0], MaskPicture(0));
        }

        // The full health bar mask of an entry of the right column.
        private static Sprite MaskPicture(int index)
        {
            try
            {
                string style = MaskStyles.FromIndex(index, maskFiles);
                if (style.Length == 0) style = MaskStyles.Default(slot);
                Sprite full, empty;
                return CompanionMasks.GetSprites(style, out full, out empty) ? full : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        // Puts a picture on the right of a button (or takes it away when there is none).
        private static void SetPicture(MenuButton button, Sprite sprite)
        {
            try
            {
                if (button == null || button.gameObject == null) return;
                Transform host = button.gameObject.transform;
                Transform found = host.Find("Picture");
                UnityEngine.UI.Image image;
                if (found == null)
                {
                    var go = new GameObject("Picture", typeof(RectTransform));
                    go.transform.SetParent(host, false);
                    go.AddComponent<UnityEngine.UI.Image>();   // adds the CanvasRenderer it needs by itself
                    var rt = (RectTransform)go.transform;
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.sizeDelta = new Vector2(IconSize, IconSize);
                    rt.anchoredPosition = new Vector2(IconX, 0f);
                    image = go.GetComponent<UnityEngine.UI.Image>();
                    image.preserveAspect = true;
                    image.raycastTarget = false;
                }
                else image = found.GetComponent<UnityEngine.UI.Image>();
                image.sprite = sprite;
                image.enabled = sprite != null;
            }
            catch (Exception e)
            {
                CompanionModMain.Say("A picture on the Appearance page could not be shown: " + e.Message);
            }
        }

        private static string SkinLabel(int index)
        {
            bool chosen = false;
            if (slot < CompanionModMain.MaxSlots)
            {
                int now = Array.IndexOf(skins, CompanionModMain.SkinFor(slot));
                chosen = index == (now < 0 ? 0 : now + 1);
            }
            return Entry(index, skinNames[index], chosen);
        }

        private static string MaskLabel(int index)
        {
            bool chosen = MaskStyles.ToIndex(CompanionModMain.MaskFor(slot), maskFiles) == index;
            return Entry(index, maskNames[index], chosen);
        }

        private static string Entry(int index, string name, bool chosen)
        {
            return (chosen ? "> " : "") + (index + 1) + "  " + name;
        }

        // Long skin folder names run into the label in the menu, so the menu shows a shortened name.
        private static string ShortName(string name)
        {
            const int Max = 16;
            return name.Length <= Max ? name : name.Substring(0, Max - 1).TrimEnd() + "...";
        }
    }
}
