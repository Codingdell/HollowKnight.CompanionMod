using UnityEngine;

namespace CompanionMod
{
    // Charms for the companions. Each companion has its own list (the Charms page of the menu), saved as a set of bits in
    // CompanionSettings.Charms. A charm only works while the player owns it, and there is no notch limit.
    // Choices so far: Quick Slash, Longnail, Mark of Pride, Fragile Strength, Fury of the Fallen, Quick Focus.
    internal static class CompanionCharms
    {
        internal const int QuickSlash = 0, Longnail = 1, MarkOfPride = 2, Strength = 3, Fury = 4, QuickFocus = 5;
        internal const int Count = 6;

        // The charm number in the game (PlayerData "gotCharm_N"), the name and a short description, by index.
        internal static readonly int[] GameNumbers = { 32, 18, 13, 25, 6, 7 };
        internal static readonly string[] Names =
        {
            "Quick Slash", "Longnail", "Mark of Pride", "Fragile Strength", "Fury of the Fallen", "Quick Focus"
        };
        internal static readonly string[] Descriptions =
        {
            "Slashes about 32% faster.",
            "Slashes reach 15% further.",
            "Slashes reach 25% further.",
            "Slashes hit 50% harder.",
            "Slashes hit 75% harder at 1 mask (mortal companions).",
            "Heals about a third faster."
        };

        private static int[] Bits
        {
            get
            {
                int[] b = CompanionModMain.Cfg.Charms;
                if (b == null || b.Length < CompanionModMain.TotalSlots)
                {
                    int[] fixedBits = new int[CompanionModMain.TotalSlots];
                    if (b != null) System.Array.Copy(b, fixedBits, System.Math.Min(b.Length, fixedBits.Length));
                    CompanionModMain.Cfg.Charms = b = fixedBits;
                }
                return b;
            }
        }

        // Whether the charm is switched on in the menu for this party slot (0 to 4).
        internal static bool Chosen(int slot, int charm)
        {
            if (slot < 0 || slot >= CompanionModMain.TotalSlots) return false;
            return (Bits[slot] & (1 << charm)) != 0;
        }

        internal static void Choose(int slot, int charm, bool on)
        {
            if (slot < 0 || slot >= CompanionModMain.TotalSlots) return;
            if (on) Bits[slot] |= 1 << charm;
            else Bits[slot] &= ~(1 << charm);
        }

        // Whether the charm works for this slot right now: switched on, and the player has found it.
        internal static bool Active(int slot, int charm)
        {
            if (!Chosen(slot, charm)) return false;
            PlayerData pd = PlayerData.instance;
            return pd != null && pd.GetBool("gotCharm_" + GameNumbers[charm]);
        }
    }
}
