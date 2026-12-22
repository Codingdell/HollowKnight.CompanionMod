using InControl;

namespace CompanionMod
{
    // The keys and buttons of the mod, in the game's own input system so the Controls page of the menu can rebind them.
    // Saved with the other settings (see CompanionSettings.Keys).
    public class CompanionKeys : PlayerActionSet
    {
        public readonly PlayerAction TeleportKey;
        public readonly PlayerAction TeleportButton;

        public CompanionKeys()
        {
            TeleportKey = CreatePlayerAction("TeleportKey");
            TeleportButton = CreatePlayerAction("TeleportButton");
            TeleportKey.AddDefaultBinding(Key.T);   // the controller button has no default; bind it in the menu
        }

        // True on the frame the key or the button went down.
        public bool TeleportPressed
        {
            get { return TeleportKey.WasPressed || TeleportButton.WasPressed; }
        }
    }
}
