using System;
using System.Collections.Generic;
using Modding;
using UnityEngine;

namespace CompanionMod
{
    public class CompanionModMain : Mod, IGlobalSettings<CompanionSettings>, ICustomMenuMod
    {
        // Menu choices (Options > Mods > CompanionMod). The saved value is the index into these lists.
        // Before 1.4.0 these were lists; the old saved numbers are indexes into them (read once, see OnLoadGlobal).
        private static readonly int[] OldDamagePercents = { 25, 50, 75, 100, 150, 200, 300 };
        private static readonly int[] OldHealthPercents = { 100, 150, 200, 300, 500 };
        internal static readonly string[] SpeedChoices = { "Match player", "Base speed" };
        internal static readonly string[] HealthChoices = { "Immortal", "Mortal" };
        internal static readonly string[] ParryChoices = { "Off", "Rare", "Normal", "Often", "Perfect" };
        internal static readonly string[] ExtraChoices = { "Off", "On" };
        private static readonly float[] ParryFactors = { 0f, 0.5f, 1f, 1.8f, 0f };   // "Perfect" does not use the guard: every hit is parried (see PerfectParryHit)

        // "Perfect" parry: every enemy hit that would land is parried instead, so companions never take enemy hits.
        internal static bool PerfectParry
        {
            get { return Cfg.Parry == ParryChoices.Length - 1; }
        }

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
        // The four party slots, plus a place for the extra Hornet (slot 4) and one for Regret (slot 5, Experimental page).
        public const int TotalSlots = 6;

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
            return "1.4.0.0";
        }

        // ---------------------------------------------------------------- settings and menu

        public void OnLoadGlobal(CompanionSettings s)
        {
            Cfg = s ?? new CompanionSettings();
            // Settings saved before 1.4.0 hold an index; the sliders hold the percent itself.
            if (Cfg.DamagePercent <= 0)
                Cfg.DamagePercent = OldDamagePercents[Mathf.Clamp(Cfg.CompanionDamage, 0, OldDamagePercents.Length - 1)];
            if (Cfg.EnemyHealthPercent <= 0)
                Cfg.EnemyHealthPercent = OldHealthPercents[Mathf.Clamp(Cfg.EnemyHealth, 0, OldHealthPercents.Length - 1)];
            Cfg.DamagePercent = Mathf.Clamp(Cfg.DamagePercent, 25, 500);
            Cfg.EnemyHealthPercent = Mathf.Clamp(Cfg.EnemyHealthPercent, 100, 1000);
            Cfg.Speed = Mathf.Clamp(Cfg.Speed, 0, SpeedChoices.Length - 1);
            Cfg.Mortal = Mathf.Clamp(Cfg.Mortal, 0, HealthChoices.Length - 1);
            Cfg.HealSeconds = Mathf.Clamp(Cfg.HealSeconds, 1, 60);
            if (Cfg.Charms == null || Cfg.Charms.Length < TotalSlots)
            {
                int[] bits = new int[TotalSlots];
                if (Cfg.Charms != null) Array.Copy(Cfg.Charms, bits, Math.Min(Cfg.Charms.Length, bits.Length));
                Cfg.Charms = bits;
            }
            Cfg.Parry = Mathf.Clamp(Cfg.Parry, 0, ParryChoices.Length - 1);
            Cfg.ExtraHornet = Mathf.Clamp(Cfg.ExtraHornet, 0, 1);
            // Test builds could put Regret (type 3) in a normal slot. He has a place of his own now: move him there.
            if (Cfg.Slot1 == RegretType || Cfg.Slot2 == RegretType || Cfg.Slot3 == RegretType || Cfg.Slot4 == RegretType)
            {
                if (Cfg.Slot1 == RegretType) Cfg.Slot1 = 0;
                if (Cfg.Slot2 == RegretType) Cfg.Slot2 = 0;
                if (Cfg.Slot3 == RegretType) Cfg.Slot3 = 0;
                if (Cfg.Slot4 == RegretType) Cfg.Slot4 = 0;
                Cfg.ExtraRegret = 1;
            }
            Cfg.ExtraRegret = Mathf.Clamp(Cfg.ExtraRegret, 0, 1);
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
                case 5: return Cfg.ExtraRegret == 1 ? RegretType : 0;   // Regret's own place holds nobody else
                default: v = Cfg.Slot4; break;
            }
            return Mathf.Clamp(v, 0, SlotChoices.Length - 1);
        }

        // Slot type 3 is Regret (Experimental). Only slot 5 can hold him; it is switched on in the Experimental page.
        internal const int RegretType = 3;

        internal static void SetSlotType(int slot, int value)
        {
            value = Mathf.Clamp(value, 0, SlotChoices.Length - 1);
            switch (slot)
            {
                case 0: Cfg.Slot1 = value; break;
                case 1: Cfg.Slot2 = value; break;
                case 2: Cfg.Slot3 = value; break;
                case 3: Cfg.Slot4 = value; break;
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

        internal static void SetSkin(int slot, string value)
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

        // The health bar mask chosen for a party slot (0 to 5, 4 is the extra Hornet, 5 is Regret); empty means the default.
        internal static string MaskFor(int slot)
        {
            string v;
            switch (slot)
            {
                case 0: v = Cfg.Mask1; break;
                case 1: v = Cfg.Mask2; break;
                case 2: v = Cfg.Mask3; break;
                case 3: v = Cfg.Mask4; break;
                case 4: v = Cfg.MaskExtra; break;
                default: v = Cfg.MaskRegret; break;
            }
            return v ?? "";
        }

        internal static void SetMask(int slot, string value)
        {
            value = value ?? "";
            switch (slot)
            {
                case 0: Cfg.Mask1 = value; break;
                case 1: Cfg.Mask2 = value; break;
                case 2: Cfg.Mask3 = value; break;
                case 3: Cfg.Mask4 = value; break;
                case 4: Cfg.MaskExtra = value; break;
                default: Cfg.MaskRegret = value; break;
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

        // The mod's menu: a main page with the Companions, Appearance and Combat pages (see CompanionMenu).
        public MenuScreen GetMenuScreen(MenuScreen modListMenu, ModToggleDelegates? toggleDelegates)
        {
            try
            {
                return CompanionMenu.Build(modListMenu);
            }
            catch (Exception e)
            {
                Log("The menu could not be built (is the Satchel mod installed?): " + e);
                throw;
            }
        }

        // Hollow Knight's own Hornet is preloaded for the Hornet companion and her voice (see HornetSource).
        public override List<(string, string)> GetPreloadNames()
        {
            return new List<(string, string)> { (HornetSource.Scene, HornetSource.Path) };
        }

        public override void Initialize(Dictionary<string, Dictionary<string, GameObject>> preloadedObjects)
        {
            try
            {
                Dictionary<string, GameObject> scene;
                GameObject hornet;
                if (preloadedObjects != null && preloadedObjects.TryGetValue(HornetSource.Scene, out scene) &&
                    scene.TryGetValue(HornetSource.Path, out hornet) && hornet != null)
                {
                    HornetPrefab = hornet;
                    HornetVoice.Build(hornet);
                }
                else
                    Log("Hornet was not preloaded; the Hornet companion is not available.");
            }
            catch (Exception e)
            {
                Log("Hornet could not be set up: " + e.Message);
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

        private static float nextTeleportKey;

        // The teleport key: every living companion that is out in the world is put next to the player. One second between uses.
        private static void TeleportParty()
        {
            if (Time.unscaledTime < nextTeleportKey) return;
            nextTeleportKey = Time.unscaledTime + 1f;
            int moved = 0;
            foreach (CompanionController member in Party)
                if (member != null && member.BringToPlayer()) moved++;
            Say("Teleport key: " + moved + " companion" + (moved == 1 ? "" : "s") + " brought to the player.");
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
            SkinIcons.TryLearn();   // where the idle frame is in the Knight sheet (for the pictures on the Appearance page)

            if (Input.GetKeyDown(KeyCode.F8) || Input.GetKeyDown(KeyCode.F6))
            {
                Log("Respawn key pressed: destroying all companions.");
                DestroyParty();
                return; // Respawn on the next HeroUpdate, after the old objects are destroyed.
            }

            GameManager gm = GameManager.instance;
            if (gm == null || !gm.IsGameplayScene()) return;

            // The teleport key (T unless rebound) brings the companions next to the player. Not while paused or in a menu.
            if (gm.gameState == GlobalEnums.GameState.PLAYING && Cfg.Keys != null && Cfg.Keys.TeleportPressed)
                TeleportParty();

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
                if (existing != null && wanted != 0 && (existing.IsHornet != (wanted == 2) || existing.IsRegret != (wanted == 3)))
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
            bool regretSlot = SlotType(slot) == 3;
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
            controller.IsRegret = regretSlot;
            if (!hornetSlot && !regretSlot)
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

            Log("Companion " + (slot + 1) + (hornetSlot ? " (Hornet)" : "") + (regretSlot ? " (Regret)" : "") + " spawned.");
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
            float factor = CompanionHitActive ? Mathf.Clamp(Cfg.DamagePercent, 25, 500) / 100f : 1f;
            factor /= Mathf.Clamp(Cfg.EnemyHealthPercent, 100, 1000) / 100f;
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
