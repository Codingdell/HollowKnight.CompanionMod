using System;
using System.Collections.Generic;
using Modding;
using UnityEngine;

namespace CompanionMod
{
    public class CompanionModMain : Mod, IGlobalSettings<CompanionSettings>, IMenuMod
    {
        // Menu choices (Options > Mods > CompanionMod). The saved value is the index into these lists.
        internal static readonly int[] DamagePercents = { 25, 50, 75, 100, 150, 200, 300 };
        internal static readonly int[] HealthPercents = { 100, 150, 200, 300, 500 };
        private static readonly string[] SpeedChoices = { "Match player", "Always base speed" };

        internal static CompanionSettings Cfg = new CompanionSettings();
        private static readonly Dictionary<int, float> DamageCarry = new Dictionary<int, float>();

        public const int BodyLayer = 7;    // companion body: collides with terrain only
        public const int SlashLayer = 6;   // companion slashes: collide with enemies only

        internal static CompanionModMain Instance;
        internal static CompanionController Companion;
        internal static bool CompanionHitActive;

        private GameObject _holder;
        private GameObject _partial;
        private bool _spawnFailed;

        // Inactive parent used for cloning, also home of the fireball sprite templates.
        internal static GameObject Holder
        {
            get { return Instance != null ? Instance._holder : null; }
        }

        // The Knight's spell objects the companion keeps, and the damage each hitbox does (no charm bonuses).
        private static readonly string[] SpellChildren =
        {
            "Q Charge", "Q Flash Slam", "Q Flash Start", "Q Slam", "Q Trail", "Q Trail 2", "Q Slam 2",
            "Q Pillar", "Q Mega", "Q1 Pillar", "Q Fall Damage", "Scr Heads", "Scr Heads 2"
        };

        private static readonly Dictionary<string, int> SpellDamage = new Dictionary<string, int>
        {
            { "Q Fall Damage", 15 },
            { "Q Slam/Hit L", 20 }, { "Q Slam/Hit R", 20 },
            { "Q Slam 2/Hit L", 35 }, { "Q Slam 2/Hit R", 30 },
            { "Q Mega/Hit L", 15 }, { "Q Mega/Hit R", 15 },
            { "Scr Heads/Hit L", 13 }, { "Scr Heads/Hit R", 13 }, { "Scr Heads/Hit U", 13 },
            { "Scr Heads 2/Hit L", 20 }, { "Scr Heads 2/Hit R", 20 }, { "Scr Heads 2/Hit U", 20 }
        };

        public CompanionModMain() : base("CompanionMod")
        {
        }

        public override string GetVersion()
        {
            return "1.0.0.0";
        }

        // ---------------------------------------------------------------- settings and menu

        public void OnLoadGlobal(CompanionSettings s)
        {
            Cfg = s ?? new CompanionSettings();
            Cfg.CompanionDamage = Mathf.Clamp(Cfg.CompanionDamage, 0, DamagePercents.Length - 1);
            Cfg.EnemyHealth = Mathf.Clamp(Cfg.EnemyHealth, 0, HealthPercents.Length - 1);
            Cfg.Speed = Mathf.Clamp(Cfg.Speed, 0, SpeedChoices.Length - 1);
            if (Cfg.Skin == null) Cfg.Skin = "";
        }

        public CompanionSettings OnSaveGlobal()
        {
            return Cfg;
        }

        public bool ToggleButtonInsideMenu
        {
            get { return false; }
        }

        public List<IMenuMod.MenuEntry> GetMenuData(IMenuMod.MenuEntry? toggleButtonEntry)
        {
            // Skins are the folders in Mods/Custom Knight/Skins; "Same as player" keeps the player's current skin.
            string[] skins = CompanionSkin.ListSkins();
            string[] skinValues = new string[skins.Length + 1];
            skinValues[0] = "Same as player";
            Array.Copy(skins, 0, skinValues, 1, skins.Length);

            return new List<IMenuMod.MenuEntry>
            {
                new IMenuMod.MenuEntry
                {
                    Name = "Companion damage",
                    Description = "How hard the companion hits (nail, nail arts and spells).",
                    Values = PercentLabels(DamagePercents),
                    Saver = i => Cfg.CompanionDamage = i,
                    Loader = () => Cfg.CompanionDamage
                },
                new IMenuMod.MenuEntry
                {
                    Name = "Enemy health",
                    Description = "Enemies take less damage from everyone, so they last longer. Boss phases are not affected.",
                    Values = PercentLabels(HealthPercents),
                    Saver = i => Cfg.EnemyHealth = i,
                    Loader = () => Cfg.EnemyHealth
                },
                new IMenuMod.MenuEntry
                {
                    Name = "Companion speed",
                    Description = "Match the player's walking and running speed (Dirtmouth, Sprintmaster), or always use base speed.",
                    Values = SpeedChoices,
                    Saver = i => Cfg.Speed = i,
                    Loader = () => Cfg.Speed
                },
                new IMenuMod.MenuEntry
                {
                    Name = "Companion skin",
                    Description = "Skin from the Custom Knight mod's Skins folder, or the same skin as the player.",
                    Values = skinValues,
                    Saver = i => Cfg.Skin = (i <= 0 || i > skins.Length) ? "" : skins[i - 1],
                    Loader = () =>
                    {
                        int index = Array.IndexOf(skins, Cfg.Skin);
                        return index < 0 ? 0 : index + 1;
                    }
                }
            };
        }

        private static string[] PercentLabels(int[] percents)
        {
            string[] labels = new string[percents.Length];
            for (int i = 0; i < percents.Length; i++) labels[i] = percents[i] + "%";
            return labels;
        }

        public override void Initialize()
        {
            Instance = this;
            SetupLayers();

            ModHooks.HeroUpdateHook += OnHeroUpdate;
            ModHooks.SoulGainHook += OnSoulGain;
            On.HealthManager.Hit += OnHealthManagerHit;
            On.HeroController.RecoilLeft += OnRecoilLeft;
            On.HeroController.RecoilRight += OnRecoilRight;

            Log("CompanionMod initialized.");
        }

        internal static void Say(string message)
        {
            if (Instance != null) Instance.Log(message);
        }

        // ---------------------------------------------------------------- layers

        private static void SetupLayers()
        {
            for (int i = 0; i < 32; i++)
            {
                // Slashes only touch enemies (layer 11).
                Physics2D.IgnoreLayerCollision(SlashLayer, i, i != 11);
                // Body only touches Terrain (8) and Soft Terrain (25).
                Physics2D.IgnoreLayerCollision(BodyLayer, i, !(i == 8 || i == 25));
            }
        }

        // ---------------------------------------------------------------- lifecycle

        private void OnHeroUpdate()
        {
            if (Input.GetKeyDown(KeyCode.F8) || Input.GetKeyDown(KeyCode.F6))
            {
                Log("Respawn key pressed: destroying companion.");
                DestroyCompanion();
                return; // Respawn on the next HeroUpdate, after the old object is destroyed.
            }

            if (Companion != null || _spawnFailed) return;
            GameManager gm = GameManager.instance;
            if (gm == null || !gm.IsGameplayScene()) return;

            try
            {
                Spawn();
            }
            catch (Exception e)
            {
                _spawnFailed = true;
                LogError("Spawn failed: " + e);
                if (_partial != null) UnityEngine.Object.Destroy(_partial);
            }
        }

        private void DestroyCompanion()
        {
            if (Companion != null) UnityEngine.Object.Destroy(Companion.gameObject);
            Companion = null;
            _spawnFailed = false;
        }

        // ---------------------------------------------------------------- spawning

        private void Spawn()
        {
            HeroController hero = HeroController.SilentInstance;
            if (hero == null) return;

            if (_holder == null)
            {
                _holder = new GameObject("CompanionHolder");
                _holder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(_holder);
            }

            // Cloning under an inactive parent delays Awake until the clone is detached.
            GameObject root = UnityEngine.Object.Instantiate(hero.gameObject, _holder.transform);
            _partial = root;
            root.name = "Companion";
            root.tag = "Untagged";

            // Strip the Knight's control logic. Remove FSMs after their helper components.
            RemoveByName(root, "HeroController", "HeroAnimationController", "HeroAudioController",
                "InvulnerablePulse", "ConveyorMovementHero", "SpriteFlash", "SetZ",
                "PlayMakerFixedUpdate", "PlayMakerUnity2DProxy");
            RemoveByName(root, "PlayMakerFSM");

            // Keep only the attacks, sounds and spell objects.
            KeepOnlyChildren(root.transform, "Attacks", "Sounds", "Spells", "SuperDash Damage");

            Transform attacks = root.transform.Find("Attacks");
            if (attacks == null) throw new InvalidOperationException("Knight clone has no Attacks child.");
            RemoveByName(attacks.gameObject, "PlayMakerFixedUpdate", "PlayMakerUnity2DProxy");
            RemoveByName(attacks.gameObject, "PlayMakerFSM");
            KeepOnlyChildren(attacks, "Slash", "AltSlash", "UpSlash", "DownSlash",
                "Cyclone Slash", "Great Slash", "Dash Slash");
            foreach (Transform t in attacks.GetComponentsInChildren<Transform>(true))
            {
                if (t != attacks) t.gameObject.layer = SlashLayer;
            }

            PrepareSpells(root.transform.Find("Spells"));

            // Crystal Heart damage box: enemies-only layer, no "HeroBox" tag (enemies look that tag up), off until used.
            Transform sdDamage = root.transform.Find("SuperDash Damage");
            if (sdDamage != null)
            {
                sdDamage.gameObject.layer = SlashLayer;
                sdDamage.gameObject.tag = "Untagged";
                sdDamage.gameObject.SetActive(false);
            }

            Transform falling = root.transform.Find("Sounds/Falling");
            if (falling != null) UnityEngine.Object.DestroyImmediate(falling.gameObject);

            root.layer = BodyLayer;
            CompanionController controller = root.AddComponent<CompanionController>();
            root.AddComponent<CompanionSkin>();

            GameObject hurtbox = new GameObject("Hurtbox");
            hurtbox.layer = 20;
            hurtbox.transform.SetParent(root.transform, false);
            BoxCollider2D hb = hurtbox.AddComponent<BoxCollider2D>();
            hb.isTrigger = true;
            hb.offset = new Vector2(0f, -0.7f);
            hb.size = new Vector2(0.5f, 1.2f);
            hurtbox.AddComponent<CompanionHurtbox>().Owner = controller;

            root.transform.position = hero.transform.position;
            root.transform.SetParent(null, true);
            UnityEngine.Object.DontDestroyOnLoad(root);

            Companion = controller;
            _partial = null;

            Log("Companion spawned.");
        }

        // Keeps only the spell effect objects the companion uses, moves them onto the enemies-only layer, and
        // replaces the Knight's "Set Damage" FSMs (which add charm bonuses) with fixed base damage.
        private static void PrepareSpells(Transform spells)
        {
            if (spells == null) return;

            KeepOnlyChildren(spells, SpellChildren);
            foreach (Transform t in spells.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = SlashLayer;

            foreach (KeyValuePair<string, int> entry in SpellDamage)
            {
                Transform t = spells.Find(entry.Key);
                if (t == null) continue;

                foreach (PlayMakerFSM fsm in t.GetComponents<PlayMakerFSM>())
                {
                    if (fsm.FsmName == "Set Damage") UnityEngine.Object.DestroyImmediate(fsm);
                }

                PlayMakerFSM damageFsm = FSMUtility.LocateFSM(t.gameObject, "damages_enemy");
                if (damageFsm == null) continue;
                var damage = damageFsm.FsmVariables.FindFsmInt("damageDealt");
                if (damage != null) damage.Value = entry.Value;
            }
        }

        private static void RemoveByName(GameObject go, params string[] typeNames)
        {
            foreach (Component c in go.GetComponents<Component>())
            {
                if (c != null && Array.IndexOf(typeNames, c.GetType().Name) >= 0)
                    UnityEngine.Object.DestroyImmediate(c);
            }
        }

        private static void KeepOnlyChildren(Transform parent, params string[] keep)
        {
            var doomed = new List<GameObject>();
            foreach (Transform child in parent)
            {
                if (Array.IndexOf(keep, child.name) < 0) doomed.Add(child.gameObject);
            }
            foreach (GameObject go in doomed) UnityEngine.Object.DestroyImmediate(go);
        }

        // ---------------------------------------------------------------- keep companion hits from affecting the player

        private int OnSoulGain(int amount)
        {
            return CompanionHitActive ? 0 : amount;
        }

        private void OnHealthManagerHit(On.HealthManager.orig_Hit orig, HealthManager self, HitInstance hitInstance)
        {
            // Slashes and the Knight-copied spell objects live under the companion; the fireball is a separate
            // object carrying a marker.
            CompanionHitActive = Companion != null && hitInstance.Source != null &&
                                 (hitInstance.Source.transform.root == Companion.transform ||
                                  hitInstance.Source.GetComponentInParent<CompanionSpellMarker>() != null);
            // Menu settings: companion damage, and "enemy health" (enemies take proportionally less damage,
            // which keeps boss phase thresholds working).
            float factor = DamagePercents[Cfg.CompanionDamage] > 0 && CompanionHitActive
                ? DamagePercents[Cfg.CompanionDamage] / 100f
                : 1f;
            factor /= HealthPercents[Cfg.EnemyHealth] / 100f;
            if (hitInstance.DamageDealt > 0 && Mathf.Abs(factor - 1f) > 0.001f)
                hitInstance.DamageDealt = ScaleDamage(self, hitInstance.DamageDealt, factor);

            try
            {
                orig(self, hitInstance);
            }
            finally
            {
                CompanionHitActive = false;
            }
        }

        // Scales damage, carrying the fraction to the next hit on the same enemy so small hits still add up.
        private static int ScaleDamage(HealthManager enemy, int damage, float factor)
        {
            if (DamageCarry.Count > 256) DamageCarry.Clear();

            int id = enemy != null ? enemy.GetInstanceID() : 0;
            float carry;
            DamageCarry.TryGetValue(id, out carry);

            float scaled = damage * factor + carry;
            int result = Mathf.Max(0, Mathf.FloorToInt(scaled));
            DamageCarry[id] = scaled - result;
            return result;
        }

        private void OnRecoilLeft(On.HeroController.orig_RecoilLeft orig, HeroController self)
        {
            if (!CompanionHitActive) orig(self);
        }

        private void OnRecoilRight(On.HeroController.orig_RecoilRight orig, HeroController self)
        {
            if (!CompanionHitActive) orig(self);
        }
    }
}
