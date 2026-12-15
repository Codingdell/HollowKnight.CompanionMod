namespace CompanionMod
{
    // Saved by the Modding API (global settings). Values are indexes into the menu lists in CompanionModMain.
    public class CompanionSettings
    {
        public int CompanionDamage = 3; // index into DamagePercents -> 100%
        public int EnemyHealth = 0;     // index into HealthPercents -> 100%
        public int Speed = 0;           // 0 = match the player's speed, 1 = always base speed
        public int Parry = 2;           // 0 = off, 1 = rare, 2 = normal, 3 = often
        public int Mortal = 0;          // 0 = companions cannot die (they only stagger), 1 = they take damage and can die

        // Party slots. Slot type: 0 = off, 1 = Knight clone. Skin: folder name in Mods/Custom Knight/Skins;
        // empty = same as the player. "Skin" is the skin of slot 1 (it was the only skin setting before 1.1).
        public int Slot1 = 1;
        public int Slot2 = 0;
        public int Slot3 = 0;
        public int Slot4 = 0;
        public int ExtraHornet = 0;     // 1 = Hornet joins as a fifth companion, on top of the four slots
        public string Skin = "";
        public string Skin2 = "";
        public string Skin3 = "";
        public string Skin4 = "";

        // Health bar mask of each companion (mortal companions). Empty = the slot's own drawn mask, "Deer", "Moose",
        // "Beetle", "Rhino", "Wasp", or "file:<name>" for a picture in Mods/CompanionMod/masks.
        public string Mask1 = "";
        public string Mask2 = "";
        public string Mask3 = "";
        public string Mask4 = "";
        public string MaskExtra = "";   // the extra Hornet
    }
}
