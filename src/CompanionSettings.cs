namespace CompanionMod
{
    // Saved by the Modding API (global settings). Values are indexes into the menu lists in CompanionModMain.
    public class CompanionSettings
    {
        public int CompanionDamage = 3; // index into DamagePercents -> 100%
        public int EnemyHealth = 0;     // index into HealthPercents -> 100%
        public int Speed = 0;           // 0 = match the player's speed, 1 = always base speed
        public string Skin = "";        // folder name in Mods/Custom Knight/Skins; empty = same as the player
    }
}
