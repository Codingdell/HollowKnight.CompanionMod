using Modding.Converters;
using Newtonsoft.Json;

namespace CompanionMod
{
    // Saved by the Modding API (global settings). Values are indexes into the menu lists in CompanionModMain.
    public class CompanionSettings
    {
        public int CompanionDamage = 3; // before 1.4.0: index into { 25, 50, 75, 100, 150, 200, 300 } %. Only read once, to fill DamagePercent
        public int EnemyHealth = 0;     // before 1.4.0: index into { 100, 150, 200, 300, 500 } %. Only read once, to fill EnemyHealthPercent
        public int DamagePercent = 0;       // companion damage in percent (25 to 500, steps of 25); 0 = not set yet
        public int EnemyHealthPercent = 0;  // enemy health in percent (100 to 1000, steps of 50); 0 = not set yet
        public int Speed = 0;           // 0 = match the player's speed, 1 = always base speed
        public int Parry = 2;           // 0 = off, 1 = rare, 2 = normal, 3 = often
        // Keys and buttons (the Controls page). The converter saves the player's own bindings with the settings.
        [JsonConverter(typeof(PlayerActionSetConverter))]
        public CompanionKeys Keys = new CompanionKeys();

        // Charm choices of each party slot (0 to 4): one bit per charm, see CompanionCharms.
        public int[] Charms = new int[5];

        public int HealSeconds = 7;     // seconds for a mortal companion to heal from no masks to all masks (1 to 60)
        public int Mortal = 0;          // 0 = companions cannot die (they only stagger), 1 = they take damage and can die

        // Party slots. Slot type: 0 = off, 1 = Knight clone. Skin: folder name in Mods/Custom Knight/Skins;
        // empty = same as the player. "Skin" is the skin of slot 1 (it was the only skin setting before 1.1).
        public int Slot1 = 1;
        public int Slot2 = 0;
        public int Slot3 = 0;
        public int Slot4 = 0;
        public int ExtraHornet = 0;     // 1 = Hornet joins as a fifth companion, on top of the four slots
        public int ExtraRegret = 0;     // 1 = Regret (Experimental page) joins in a place of his own, on top of the others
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
        public string MaskRegret = "";  // Regret
    }
}
