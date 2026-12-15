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
        private static readonly string[] SpeedChoices = { "Match player", "Base speed" };
        private static readonly string[] HealthChoices = { "Immortal", "Mortal" };
        private static readonly string[] ParryChoices = { "Off", "Rare", "Normal", "Often" };
        private static readonly string[] ExtraChoices = { "Off", "On" };
        private static readonly float[] ParryFactors = { 0f, 0.5f, 1f, 1.8f };

        // How often companions try to parry, as a multiplier of the normal chance (0 = never).
        internal static float ParryFactor
        {
            get { return ParryFactors[Mathf.Clamp(Cfg.Parry, 0, ParryFactors.Length - 1)]; }
        }

        // What a party slot can hold. The saved value is the index (0 = empty slot).
        internal static readonly string[] SlotChoices = { "Off", "Knight clone", "Hornet" };

        // Hollow Knight's Hornet (the Godhome copy), preloaded at start-up. The Hornet companion wears her sprites.
        internal static GameObject HornetPrefab;
        public const int MaxSlots = 4;
        // The four party slots, plus one more place for Hornet (menu: Extra Hornet).
        public const int TotalSlots = 5;

        internal static CompanionSettings Cfg = new CompanionSettings();
        private static readonly Dictionary<int, float> DamageCarry = new Dictionary<int, float>();

        public const int BodyLayer = 7;    // companion body: collides with terrain only
        public const int SlashLayer = 6;   // companion slashes: collide with enemies only

        internal static CompanionModMain Instance;
        internal static bool CompanionHitActive;

        // The companions that exist right now, in slot order. The place in this list is a companion's rank: the
        // first stands closest to the player.
        internal static readonly List<CompanionController> Party = new List<CompanionController>();
        // The player's recent route, copied by the companions.
        internal static PlayerTrail Trail;

        private GameObject _holder;
        private GameObject _partial;
        private GameObject _trailObject;
        private readonly bool[] _spawnFailed = new bool[TotalSlots];
        private readonly int[] _lastWanted = new int[TotalSlots];
        private static int _lastPlanFrame = -1;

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
            return "1.3.0.0";
        }

        // ---------------------------------------------------------------- settings and menu

        public void OnLoadGlobal(CompanionSettings s)
        {
            Cfg = s ?? new CompanionSettings();
            Cfg.CompanionDamage = Mathf.Clamp(Cfg.CompanionDamage, 0, DamagePercents.Length - 1);
            Cfg.EnemyHealth = Mathf.Clamp(Cfg.EnemyHealth, 0, HealthPercents.Length - 1);
            Cfg.Speed = Mathf.Clamp(Cfg.Speed, 0, SpeedChoices.Length - 1);
            Cfg.Mortal = Mathf.Clamp(Cfg.Mortal, 0, HealthChoices.Length - 1);
            Cfg.Parry = Mathf.Clamp(Cfg.Parry, 0, ParryChoices.Length - 1);
            Cfg.ExtraHornet = Mathf.Clamp(Cfg.ExtraHornet, 0, 1);
            for (int i = 0; i < MaxSlots; i++)
            {
                SetSlotType(i, SlotType(i));
                SetSkin(i, SkinFor(i));
            }
            for (int i = 0; i < TotalSlots; i++) SetMask(i, MaskFor(i));
        }

        // Slot settings by slot number (0 to 3).
        internal static int SlotType(int slot)
        {
            int v;
            switch (slot)
            {
                case 0: v = Cfg.Slot1; break;
                case 1: v = Cfg.Slot2; break;
                case 2: v = Cfg.Slot3; break;
                case 4: v = Cfg.ExtraHornet == 1 ? 2 : 0; break;   // the extra place is always Hornet
                default: v = Cfg.Slot4; break;
            }
            return Mathf.Clamp(v, 0, SlotChoices.Length - 1);
        }

        private static void SetSlotType(int slot, int value)
        {
            value = Mathf.Clamp(value, 0, SlotChoices.Length - 1);
            switch (slot)
            {
                case 0: Cfg.Slot1 = value; break;
                case 1: Cfg.Slot2 = value; break;
                case 2: Cfg.Slot3 = value; break;
                default: Cfg.Slot4 = value; break;
            }
        }

        // The skin folder chosen for a slot; empty means the same skin as the player.
        internal static string SkinFor(int slot)
        {
            string v;
            switch (slot)
            {
                case 0: v = Cfg.Skin; break;
                case 1: v = Cfg.Skin2; break;
                case 2: v = Cfg.Skin3; break;
                default: v = Cfg.Skin4; break;
            }
            return v ?? "";
        }

        private static void SetSkin(int slot, string value)
        {
            value = value ?? "";
            switch (slot)
            {
                case 0: Cfg.Skin = value; break;
                case 1: Cfg.Skin2 = value; break;
                case 2: Cfg.Skin3 = value; break;
                default: Cfg.Skin4 = value; break;
            }
        }

        // The health bar mask chosen for a party slot (0 to 4, 4 is the extra Hornet); empty means the slot's own.
        internal static string MaskFor(int slot)
        {
            string v;
            switch (slot)
            {
                case 0: v = Cfg.Mask1; break;
                case 1: v = Cfg.Mask2; break;
                case 2: v = Cfg.Mask3; break;
                case 3: v = Cfg.Mask4; break;
                default: v = Cfg.MaskExtra; break;
            }
            return v ?? "";
        }

        private static void SetMask(int slot, string value)
        {
            value = value ?? "";
            switch (slot)
            {
                case 0: Cfg.Mask1 = value; break;
                case 1: Cfg.Mask2 = value; break;
                case 2: Cfg.Mask3 = value; break;
                case 3: Cfg.Mask4 = value; break;
                default: Cfg.MaskExtra = value; break;
            }
        }

        // The mask style a companion's health bar uses right now: its choice, or the drawn mask of its slot.
        internal static string MaskStyleFor(int slot)
        {
            string v = MaskFor(slot);
            return v.Length > 0 ? v : MaskStyles.Default(slot);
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
            Loc.Reload();   // menu text in the game's language

            // Skins are the folders in Mods/Custom Knight/Skins; "Same as player" keeps the player's current skin.
            MaskStyles.EnsureFolder();
            MaskStyles.ClearPictures();   // pictures that changed are read again
            string[] maskFiles = MaskStyles.ListFiles();
            string[] maskValues = MaskStyles.MenuValues(maskFiles);
            string[] skins = CompanionSkin.ListSkins();
            string[] skinValues = new string[skins.Length + 1];
            skinValues[0] = Loc.T("As player");
            for (int i = 0; i < skins.Length; i++) skinValues[i + 1] = ShortName(skins[i]);

            var entries = new List<IMenuMod.MenuEntry>
            {
                new IMenuMod.MenuEntry
                {
                    Name = Loc.T("Companion damage"),
                    Description = Loc.T("How hard companions hit."),
                    Values = PercentLabels(DamagePercents),
                    Saver = i => Cfg.CompanionDamage = i,
                    Loader = () => Cfg.CompanionDamage
                },
                new IMenuMod.MenuEntry
                {
                    Name = Loc.T("Enemy health"),
                    Description = Loc.T("Enemies take less damage, so they last longer."),
                    Values = PercentLabels(HealthPercents),
                    Saver = i => Cfg.EnemyHealth = i,
                    Loader = () => Cfg.EnemyHealth
                },
                new IMenuMod.MenuEntry
                {
                    Name = Loc.T("Companion speed"),
                    Description = Loc.T("Match your running speed, or use base speed."),
                    Values = Loc.Map(SpeedChoices),
                    Saver = i => Cfg.Speed = i,
                    Loader = () => Cfg.Speed
                },
                new IMenuMod.MenuEntry
                {
                    Name = Loc.T("Companion health"),
                    Description = Loc.T("Mortal companions can die. They return at a bench."),
                    Values = Loc.Map(HealthChoices),
                    Saver = i => Cfg.Mortal = i,
                    Loader = () => Cfg.Mortal
                },
                new IMenuMod.MenuEntry
                {
                    Name = Loc.T("Companion parry"),
                    Description = Loc.T("How often companions parry attacks."),
                    Values = Loc.Map(ParryChoices),
                    Saver = i => Cfg.Parry = i,
                    Loader = () => Cfg.Parry
                }
            };

            // Four party slots. Each one picks who joins (or nobody) and the skin they wear.
            for (int i = 0; i < MaxSlots; i++)
            {
                int slot = i;
                entries.Add(new IMenuMod.MenuEntry
                {
                    Name = Loc.F("Companion {0}", slot + 1),
                    Description = Loc.T("Knight clone, Hornet, or nobody."),
                    Values = Loc.Map(SlotChoices),
                    Saver = v => SetSlotType(slot, v),
                    Loader = () => SlotType(slot)
                });
                entries.Add(new IMenuMod.MenuEntry
                {
                    Name = Loc.F("Companion {0} skin", slot + 1),
                    Description = Loc.T("Custom Knight skin. Hornet has no skins."),
                    Values = skinValues,
                    Saver = v => SetSkin(slot, (v <= 0 || v > skins.Length) ? "" : skins[v - 1]),
                    Loader = () =>
                    {
                        int index = Array.IndexOf(skins, SkinFor(slot));
                        return index < 0 ? 0 : index + 1;
                    }
                });
                entries.Add(MaskEntry(Loc.F("Companion {0} healthbar", slot + 1), slot, maskFiles, maskValues));
            }
            // One more Hornet on top of the four slots.
            entries.Add(new IMenuMod.MenuEntry
            {
                Name = Loc.T("Extra Hornet"),
                Description = Loc.T("Hornet joins as a fifth companion."),
                Values = Loc.Map(ExtraChoices),
                Saver = v => Cfg.ExtraHornet = v,
                Loader = () => Cfg.ExtraHornet
            });
            entries.Add(MaskEntry(Loc.T("Extra Hornet healthbar"), 4, maskFiles, maskValues));
            Loc.WriteTemplate();   // lang/template.txt, for translators
            return entries;
        }

        // One "healthbar" row: the mask a companion's health bar uses (the drawn ones, and any picture in the masks folder).
        private static IMenuMod.MenuEntry MaskEntry(string name, int slot, string[] files, string[] values)
        {
            return new IMenuMod.MenuEntry
            {
                Name = name,
                Description = Loc.T("Mask style. Your own PNGs in the masks folder are listed too."),
                Values = values,
                Saver = v => SetMask(slot, MaskStyles.FromIndex(v, files)),
                Loader = () => MaskStyles.ToIndex(MaskFor(slot), files)
            };
        }

        // Long skin folder names run into the label in the menu, so the menu shows a shortened name.
        private static string ShortName(string name)
        {
            const int Max = 10;
            return name.Length <= Max ? name : name.Substring(0, Max - 1).TrimEnd() + "...";
        }

        private static string[] PercentLabels(int[] percents)
        {
            string[] labels = new string[percents.Length];
            for (int i = 0; i < percents.Length; i++) labels[i] = percents[i] + "%";
            return labels;
        }

        // Hollow Knight's own Hornet is preloaded so her animations and moves can be studied (see HornetDump).
        public override List<(string, string)> GetPreloadNames()
        {
            return new List<(string, string)> { (HornetDump.Scene, HornetDump.Path) };
        }

        public override void Initialize(Dictionary<string, Dictionary<string, GameObject>> preloadedObjects)
        {
            try
            {
                Dictionary<string, GameObject> scene;
                GameObject hornet;
                if (preloadedObjects != null && preloadedObjects.TryGetValue(HornetDump.Scene, out scene) &&
                    scene.TryGetValue(HornetDump.Path, out hornet) && hornet != null)
                {
                    HornetPrefab = hornet;
                    HornetDump.Write(hornet);
                    HornetVoice.Build(hornet);
                }
                else
                    Log("Hornet was not preloaded; the Hornet companion is not available.");
            }
            catch (Exception e)
            {
                Log("Hornet dump failed: " + e.Message);
            }
            Initialize();
        }

        public override void Initialize()
        {
            Instance = this;
            MaskStyles.EnsureFolder();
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
            EnsureTrailRecorder();

            if (Input.GetKeyDown(KeyCode.F8) || Input.GetKeyDown(KeyCode.F6))
            {
                Log("Respawn key pressed: destroying all companions.");
                DestroyParty();
                return; // Respawn on the next HeroUpdate, after the old objects are destroyed.
            }

            GameManager gm = GameManager.instance;
            if (gm == null || !gm.IsGameplayScene()) return;

            // Bring the party in line with the menu: spawn the slots that are on, remove the ones that were
            // switched off. At most one spawn per update, so four companions do not hitch the game at once.
            for (int slot = 0; slot < TotalSlots; slot++)
            {
                int wanted = SlotType(slot);
                if (wanted != _lastWanted[slot])
                {
                    _lastWanted[slot] = wanted;
                    _spawnFailed[slot] = false;
                }

                CompanionController existing = PartyMember(slot);

                // Switching a slot between the Knight clone and Hornet replaces the companion.
                if (existing != null && wanted != 0 && existing.IsHornet != (wanted == 2))
                {
                    Party.Remove(existing);
                    UnityEngine.Object.Destroy(existing.gameObject);
                    existing = null;
                }
                if (wanted == 0)
                {
                    if (existing != null)
                    {
                        Party.Remove(existing);
                        UnityEngine.Object.Destroy(existing.gameObject);
                    }
                    continue;
                }
                if (existing != null || _spawnFailed[slot]) continue;

                try
                {
                    Spawn(slot);
                }
                catch (Exception e)
                {
                    _spawnFailed[slot] = true;
                    LogError("Spawn of companion " + (slot + 1) + " failed: " + e);
                    if (_partial != null) UnityEngine.Object.Destroy(_partial);
                    _partial = null;
                }
                break;
            }
        }

        private void EnsureTrailRecorder()
        {
            if (_trailObject != null) return;
            Trail = new PlayerTrail();
            _trailObject = new GameObject("CompanionTrail");
            UnityEngine.Object.DontDestroyOnLoad(_trailObject);
            _trailObject.AddComponent<TrailRecorder>();
            _trailObject.AddComponent<PlayerAnimLogger>();   // writes player-anims.txt
        }

        private static CompanionController PartyMember(int slot)
        {
            for (int i = 0; i < Party.Count; i++)
            {
                if (Party[i] != null && Party[i].Slot == slot) return Party[i];
            }
            return null;
        }

        private void DestroyParty()
        {
            foreach (CompanionController c in Party)
            {
                if (c != null) UnityEngine.Object.Destroy(c.gameObject);
            }
            Party.Clear();
            for (int i = 0; i < TotalSlots; i++) _spawnFailed[i] = false;
            CompanionSkin.ClearCaches();
        }

        // Where a companion stands in the party (0 = first, closest to the player).
        internal static int RankOf(CompanionController c)
        {
            int i = Party.IndexOf(c);
            return i < 0 ? 0 : i;
        }

        // How many other companions are already after this enemy.
        internal static int CountTargeting(HealthManager enemy, CompanionController except)
        {
            int n = 0;
            for (int i = 0; i < Party.Count; i++)
            {
                CompanionController c = Party[i];
                if (c != null && c != except && c.TargetEnemy == enemy) n++;
            }
            return n;
        }

        // Route finding is the heavy part of a companion's turn, so only one companion plans per frame.
        internal static bool ClaimPlan()
        {
            int frame = Time.frameCount;
            if (frame == _lastPlanFrame) return false;
            _lastPlanFrame = frame;
            return true;
        }

        // Is this object part of a companion (its body, slashes and spell objects, or its fireball)?
        internal static bool IsCompanionObject(GameObject go)
        {
            if (go == null) return false;
            Transform root = go.transform.root;
            for (int i = 0; i < Party.Count; i++)
            {
                if (Party[i] != null && Party[i].transform == root) return true;
            }
            return go.GetComponentInParent<CompanionSpellMarker>() != null;
        }

        // ---------------------------------------------------------------- spawning

        private void Spawn(int slot)
        {
            HeroController hero = HeroController.SilentInstance;
            if (hero == null) return;

            bool hornetSlot = SlotType(slot) == 2;
            if (hornetSlot && HornetPrefab == null)
                throw new InvalidOperationException("Hornet was not preloaded, so she cannot join.");

            if (_holder == null)
            {
                _holder = new GameObject("CompanionHolder");
                _holder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(_holder);
            }

            // Cloning under an inactive parent delays Awake until the clone is detached.
            GameObject root = UnityEngine.Object.Instantiate(hero.gameObject, _holder.transform);
            _partial = root;
            // The clone takes over the Knight's physics state of that moment. The ModLog showed Hornet's body as kinematic,
            // which gravity does not move, so she hovered. Companions always use normal physics.
            Rigidbody2D rootBody = root.GetComponent<Rigidbody2D>();
            if (rootBody != null) rootBody.bodyType = RigidbodyType2D.Dynamic;
            root.name = "Companion " + (slot + 1);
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
            controller.Slot = slot;
            controller.IsHornet = hornetSlot;
            if (!hornetSlot)
            {
                // Hornet has her own look; skins are made for the Knight's sprite sheets.
                CompanionSkin skin = root.AddComponent<CompanionSkin>();
                skin.Slot = slot;
            }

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

            Party.Add(controller);
            Party.Sort((a, b) => a.Slot.CompareTo(b.Slot));
            _partial = null;

            Log("Companion " + (slot + 1) + (hornetSlot ? " (Hornet)" : "") + " spawned.");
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
            // Slashes and the Knight-copied spell objects live under a companion; the fireball is a separate
            // object carrying a marker.
            CompanionHitActive = hitInstance.Source != null && IsCompanionObject(hitInstance.Source);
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
