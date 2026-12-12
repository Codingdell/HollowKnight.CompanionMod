using System.Collections.Generic;
using System.Reflection;
using HutongGames.PlayMaker;
using UnityEngine;

namespace CompanionMod
{
    public class CompanionController : MonoBehaviour
    {
        private enum Mode { Normal, Frozen, Recoiling, Dashing, Art, Spell, SuperDash }
        private enum SdPhase { None, Charge, Dash, Brake, Wall }
        private enum AttackKind { None, Side, Up, Down }
        private enum Art { None, Charge, Great, DashSlash, CycloneStart, CycloneSpin, CycloneEnd }
        private enum SpellKind { None, Fireball, Quake, Scream }
        private enum SpellPhase { None, Antic, Cast, Fall, Land, Hold, End }

        // Tunables (world units).
        private const float FollowStart = 3.5f;
        private const float FollowStop = 1.8f;
        private const float CatchUpDistance = 10f;
        private const float TeleportDistance = 28f;
        private const float AggroRadius = 9f;
        private const float ChaseLeash = 18f;
        private const float EngageGap = 1.0f;
        private const float DashInGap = 6f;
        private const float SideReachX = 1.7f;
        private const float SideReachY = 0.9f;
        private const float VertReachX = 0.9f;
        private const float VertReachUp = 2.0f;
        private const float VertReachDown = 1.8f;
        private const float StepHeight = 0.55f;
        private const float BumpVelocity = 4f;
        private const float MaxWallSlideTime = 4f;

        // Nail arts.
        private const float ArtCooldown = 4f;
        private const float ArtRollInterval = 0.5f;
        private const float ArtChance = 0.35f;
        private const float ChargeTimeFallback = 1.35f;
        private const float GreatReachX = 4.0f;
        private const float GreatReachY = 1.6f;
        private const float CycloneReachX = 2.2f;
        private const float CycloneReachY = 1.5f;
        private const float DashSlashReachX = 5f;
        private const float DashSlashSpeed = 20f;
        private const float CycloneHoverFloor = -4f;

        // Spells. Costs: none. The companion's hits never give the player soul.
        private const float SpellGlobalCooldown = 2.5f;
        private const float SpellRollInterval = 0.5f;
        private const float SpellChance = 0.4f;
        private const float SpellTimeout = 6f;
        private const float FireballCooldown = 3f;
        private const float QuakeCooldown = 8f;
        private const float ScreamCooldown = 6f;
        private const float FireballMinGap = 2.5f;
        private const float FireballMaxGap = 11f;
        private const float FireballReachY = 1.8f;
        private const float FireballSpeed = 40f;
        private const float FireballLife = 1.1f;
        private const float FireballRecoilSpeed = 4f;
        private const float FireballScale1 = 2f;
        private const float FireballScale2 = 3f;
        private const float QuakeReachX = 3.0f;
        private const float QuakeReachY = 1.6f;
        private const float QuakeAirReachX = 1.8f;
        private const float QuakeFallSpeed = 50f;
        private const float QuakeGroundRise = 11f;
        private const float ScreamReachX = 3.2f;
        private const float ScreamReachUp = 4.5f;
        private const float ScreamReachDown = 1.0f;
        private const bool SpellFlashes = true;   // big white flashes around the dive, as on the Knight

        // Crystal Heart (Super Dash). Charge time and speed are the Knight's own Superdash FSM values.
        private const float SdChargeTime = 0.8f;
        private const float SdSpeed = 30f;
        private const float SdMaxTime = 1.3f;
        private const int SdDamage = 10;
        private const float SdRollInterval = 0.5f;
        private const float SdCombatMinGap = 6f;
        private const float SdCombatMaxGap = 16f;
        private const float SdCombatChance = 0.5f;
        private const float SdCombatCooldown = 10f;
        private const float SdCatchUpDistance = 14f;
        private const float SdCatchUpCooldown = 5f;
        private const float SdOvershoot = 2.5f;

        // Pogo. The bounce box reaches from just above the feet to about 1.2 units below them.
        private const int PogoMask = (1 << 11) | (1 << 17) | (1 << 19);
        private const float PogoWidth = 1.4f;
        private const float PogoTopOffset = 0.25f;
        private const float PogoReach = 1.2f;
        private const float PogoSpikeScan = 2.2f;

        // Bosses: anything with at least this much health is fought on its own, anywhere within BossRange.
        private const int BossHealth = 150;
        private const float BossRange = 45f;

        // Lost detection.
        private const float LostDistance = 9f;
        private const float LostHeight = 4f;
        private const float LostTime = 4f;

        // Route finding: used when the player is on a different level, or the plain walk toward them has stalled.
        private const float NavMinHeight = 2f;
        private const float NavMinDistance = 6f;
        private const float NavStallNaive = 1.5f;
        private const float NavStallStep = 3.5f;
        private const float NavReplanInterval = 1.2f;
        private const float NavReplanShift = 3f;

        private const int TerrainMask = (1 << 8) | (1 << 25);
        private const int WallMask = 1 << 8;
        private const int EnemyMask = 1 << 11;
        private const int EnemyLayer = 11;

        private static readonly FieldInfo SlashAngleField =
            typeof(NailSlash).GetField("slashAngle", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly Collider2D[] ScanBuffer = new Collider2D[48];
        private static readonly Collider2D[] PogoBuffer = new Collider2D[24];
        private static readonly List<Collider2D> ColliderBuffer = new List<Collider2D>();
        private static readonly List<SpellKind> SpellOptions = new List<SpellKind>();
        private static readonly string[] SpellClipNames =
        {
            "hero_fireball", "hero_quake_spell_prepare", "hero_quake_spell_dash", "hero_quake_spell_impact",
            "hero_void_quake_impact", "hero_scream_spell", "hero_void_scream_spell"
        };
        private static readonly string[] SdClipNames =
        {
            "hero_super_dash_charge", "hero_super_dash_loop", "hero_super_dash_ready", "hero_super_dash_burst",
            "hero_super_dash_impact_wall", "hero_super_dash_air_brake", "crystal_break_1", "crystal_break_2"
        };

        // References.
        private HeroController hero;
        private Rigidbody2D rb;
        private BoxCollider2D body;
        private tk2dSpriteAnimator anim;
        private MeshRenderer meshRenderer;
        private AudioSource rootAudio;
        private NailSlash slash, altSlash, upSlash, downSlash, currentSlash;
        private AudioSource sJump, sLanding, sTakeHit, sFootsteps, sFootstepsWalk, sDash, sWallslide, sWalljump;
        private FieldInfo walkZoneField;
        private float walkSpeed, runSpeedCharm, runSpeedCombo;
        private AudioClip shadowDashClip, doubleJumpClip, greatClip, cycloneClip;
        private Transform attacksRoot, cycloneObj, greatObj, dashSlashObj;
        private Vector3 cyclonePos, cycloneScale, greatPos, greatScale, dashSlashPos, dashSlashScale;

        // Spell objects (children of "Spells", kept by CompanionModMain.Spawn) and fireball templates.
        private Transform spellsRoot, qCharge, qFlashSlam, qFlashStart, qSlam, qSlam2, qTrail, qTrail2;
        private Transform qPillar, qMega, q1Pillar, qFallDamage, scrHeads, scrHeads2;
        private GameObject fireballBlast1, fireballBlast2;
        private readonly Dictionary<string, AudioClip> spellClips = new Dictionary<string, AudioClip>();
        private bool fireballOk, quakeOk, screamOk;

        // Crystal Heart objects: the damage box kept by CompanionModMain.Spawn and effect templates cloned from the Knight.
        private Transform sdDamage;
        private GameObject sdChargeTpl, sdBlingTpl, sdTrailTpl, sdBurstTpl;
        private GameObject sdChargeObj, sdTrailObj;
        private AudioSource sdChargeSrc, sdLoopSrc;
        private bool sdOk;
        private SdPhase sdPhase = SdPhase.None;
        private float sdDir, sdStopX, sdPhaseStart, sdPhaseEnd, nextSdTime, nextSdRoll;
        private int sdSteps;
        private bool sdCombat;

        // Crystals that grow out of the ground on both sides during the charge.
        private GameObject sdCrystalTpl;
        private readonly List<GameObject> sdCrystals = new List<GameObject>();
        private float sdNextCrystal, sdCrystalScale, sdOriginX;
        private bool sdLeftDone, sdRightDone;
        private GameObject sdShardLeftTpl, sdShardRightTpl;

        // Lost detection: no enemy, far from the player and not getting closer for a while -> teleport.
        private float lostTimer, lostBest;
        private bool lostActive;

        private CompanionSkin skinComp;

        // Route finding state.
        private CompanionNav nav;
        private List<NavStep> navPath;
        private int navIndex, navLastIndex = -1;
        private float navNextPlan, navStallTimer, navNaiveTimer, navLogTime = -10f;
        private float navBestDist = float.MaxValue;
        private Vector2 navGoal;
        private bool navActive, navTeleportNow;

        // Spike hit spark, taken from the spike's own TinkEffect the first time one is hit.
        private static GameObject tinkEffectCache;
        private static bool tinkWarned;

        // Pogo.
        private float bounceVelocity, bounceTime, shroomVelocity;
        private bool bouncing, pogoDone;
        private float bounceEnd, bounceSpeed, attackStart;

        // Knight tuning copied at spawn.
        private float runSpeed, jumpSpeed, maxFall, gravity;
        private float attackDuration, attackCooldown, altReset;
        private float recoilVelocity, recoilDuration, freezeTime, invulTime;
        private float dashSpeed, dashTime, dashCooldown, shadowCooldown;
        private float wallSlideFloor, wjKickoff, chargeTime, cycloneSpeed;
        private int jumpSteps, doubleJumpSteps, wallLockLong, wallSticky;

        // State.
        private Mode mode = Mode.Normal;
        private float modeTimer;
        private Vector2 recoilVector;
        private float invulUntil;

        private bool facingRight;
        private bool turnPending;
        private bool grounded, wasGrounded;
        private bool jumping;
        private int jumpStepCount;
        private float lastJumpTime = -10f;

        private bool doubleJumped, doubleJumping;
        private int doubleJumpStepCount;

        private float dashDir, dashEnd, nextDashTime, nextShadowTime;
        private int dashSteps;
        private bool dashShadow, airDashed, pendingDashSlash;

        private bool wallSliding, wallLocked;
        private int wallSide, wallJumpDir, wallLockSteps, wallUnstick;
        private float wallSlideStart, currentWalljumpSpeed, walljumpSpeedDecel;

        private Art art = Art.None;
        private Art chosenArt;
        private float artStart, artEnd, artDashEnd, artDir, spinStart, nextExtend;
        private float nextArtTime, nextArtRoll;

        private SpellKind spellKind = SpellKind.None;
        private SpellPhase spellPhase = SpellPhase.None;
        private int spellLevel;
        private float spellStart, spellPhaseStart, spellPhaseEnd, quakeRise;
        private bool pillarShown;
        private float nextSpellTime, nextSpellRoll, nextFireballTime, nextQuakeTime, nextScreamTime;

        private bool attacking, altAttack;
        private float attackEnd, nextAttackTime, lastAttackTime;

        private Collider2D target, ignored;
        private HealthManager targetHm;
        private bool bossMode;
        private readonly HashSet<int> loggedUnusable = new HashSet<int>();
        private float ignoreUntil, nextScan;
        private bool following;
        private float stuckTimer;

        private bool waitingForHero = true;
        private string lastScene = "";

        // Setup.
        private void Start()
        {
            hero = HeroController.SilentInstance;
            rb = GetComponent<Rigidbody2D>();
            body = GetComponent<BoxCollider2D>();
            anim = GetComponent<tk2dSpriteAnimator>();
            meshRenderer = GetComponent<MeshRenderer>();
            rootAudio = GetComponent<AudioSource>();

            attacksRoot = transform.Find("Attacks");
            slash = attacksRoot.Find("Slash").GetComponent<NailSlash>();
            altSlash = attacksRoot.Find("AltSlash").GetComponent<NailSlash>();
            upSlash = attacksRoot.Find("UpSlash").GetComponent<NailSlash>();
            downSlash = attacksRoot.Find("DownSlash").GetComponent<NailSlash>();

            // Nail-art attack objects are preserved by CompanionModMain.Spawn.
            cycloneObj = attacksRoot.Find("Cyclone Slash");
            greatObj = attacksRoot.Find("Great Slash");
            dashSlashObj = attacksRoot.Find("Dash Slash");
            if (cycloneObj != null) { cyclonePos = cycloneObj.localPosition; cycloneScale = cycloneObj.localScale; }
            if (greatObj != null) { greatPos = greatObj.localPosition; greatScale = greatObj.localScale; }
            if (dashSlashObj != null) { dashSlashPos = dashSlashObj.localPosition; dashSlashScale = dashSlashObj.localScale; }

            sJump = FindSound("Jump");
            sLanding = FindSound("Landing");
            sTakeHit = FindSound("TakeHit");
            sFootsteps = FindSound("FootstepsRun");
            sFootstepsWalk = FindSound("FootstepsWalk");
            sDash = FindSound("Dash");
            sWallslide = FindSound("Wallslide");
            sWalljump = FindSound("Walljump");

            runSpeed = hero.RUN_SPEED;
            jumpSpeed = hero.JUMP_SPEED;
            jumpSteps = hero.JUMP_STEPS;
            maxFall = hero.MAX_FALL_VELOCITY;
            gravity = hero.DEFAULT_GRAVITY;
            attackDuration = hero.ATTACK_DURATION;
            attackCooldown = hero.ATTACK_COOLDOWN_TIME;
            altReset = hero.ALT_ATTACK_RESET;
            recoilVelocity = hero.RECOIL_VELOCITY;
            recoilDuration = hero.RECOIL_DURATION;
            freezeTime = hero.DAMAGE_FREEZE_WAIT;
            invulTime = hero.INVUL_TIME;

            // Ground speeds the Knight uses: slow walk in walk zones (Dirtmouth), faster with Sprintmaster
            // (charm 37), fastest with Sprintmaster + Dashmaster (charm 31).
            walkSpeed = ReadHeroField("WALK_SPEED", 6f);
            runSpeedCharm = ReadHeroField("RUN_SPEED_CH", 10f);
            runSpeedCombo = ReadHeroField("RUN_SPEED_CH_COMBO", 11.5f);
            walkZoneField = hero.cState.GetType().GetField("inWalkZone",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (walkZoneField == null) CompanionModMain.Say("cState.inWalkZone not found; walk zones will use run speed.");

            // Prefer matching game values; use Claude's decompiled/tuned values as fallbacks.
            dashSpeed = ReadHeroField("DASH_SPEED", 20f);
            dashTime = ReadHeroField("DASH_TIME", 0.25f);
            dashCooldown = ReadHeroField("DASH_COOLDOWN", 0.6f);
            shadowCooldown = ReadHeroField("SHADOW_DASH_COOLDOWN", 1.5f);
            doubleJumpSteps = ReadHeroField("DOUBLE_JUMP_STEPS", 9);
            wallSlideFloor = ReadHeroField("WALLSLIDE_SPEED", -8f);
            wjKickoff = ReadHeroField("WJ_KICKOFF_SPEED", 16f);
            wallLockLong = ReadHeroField("WJLOCK_STEPS_LONG", 10);
            wallSticky = ReadHeroField("WALL_STICKY_STEPS", 4);
            chargeTime = ReadHeroField("NAIL_CHARGE_TIME_DEFAULT", ChargeTimeFallback);
            if (chargeTime <= 0f) chargeTime = ChargeTimeFallback;
            cycloneSpeed = ReadHeroField("CYCLONE_HORIZONTAL_SPEED", 6f);
            if (cycloneSpeed <= 0f) cycloneSpeed = 6f;
            shadowDashClip = ReadHeroField<AudioClip>("shadowDashClip", null);
            doubleJumpClip = ReadHeroField<AudioClip>("doubleJumpClip", null);
            bounceVelocity = ReadHeroField("BOUNCE_VELOCITY", 12f);
            bounceTime = ReadHeroField("BOUNCE_TIME", 0.25f);
            shroomVelocity = ReadHeroField("SHROOM_BOUNCE_VELOCITY", 25f);

            // The Dash Slash art object carries the Great Slash audio on this game build.
            if (dashSlashObj != null)
            {
                AudioSource artAudio = dashSlashObj.GetComponent<AudioSource>();
                if (artAudio != null) greatClip = artAudio.clip;
            }
            foreach (AudioClip clip in Resources.FindObjectsOfTypeAll<AudioClip>())
            {
                if (clip != null && clip.name == "hero_nail_art_cyclone_slash_long")
                {
                    cycloneClip = clip;
                    break;
                }
            }

            try
            {
                BuildSpells();
            }
            catch (System.Exception e)
            {
                CompanionModMain.Say("Spell setup failed: " + e);
                fireballOk = quakeOk = screamOk = false;
            }

            try
            {
                BuildSuperDash();
            }
            catch (System.Exception e)
            {
                CompanionModMain.Say("Crystal Heart setup failed: " + e);
                sdOk = false;
            }

            nav = new CompanionNav();

            rb.gravityScale = gravity;
            anim.AnimationCompleted = OnAnimCompleted;
            EnterWaiting();
        }

        // Matches the player's current ground speed (menu option "Companion speed").
        private bool IsWalkZone()
        {
            if (CompanionModMain.Cfg.Speed != 0 || walkZoneField == null || hero == null) return false;
            try
            {
                return (bool)walkZoneField.GetValue(hero.cState);
            }
            catch
            {
                return false;
            }
        }

        private float CurrentRunSpeed(PlayerData pd)
        {
            if (CompanionModMain.Cfg.Speed != 0) return runSpeed;
            if (IsWalkZone()) return walkSpeed;
            if (grounded && pd.GetBool("equippedCharm_37"))
                return pd.GetBool("equippedCharm_31") ? runSpeedCombo : runSpeedCharm;
            return runSpeed;
        }

        // Spells.
        private Transform Sp(string childName)
        {
            return spellsRoot != null ? spellsRoot.Find(childName) : null;
        }

        private void BuildSpells()
        {
            spellsRoot = transform.Find("Spells");
            qCharge = Sp("Q Charge");
            qFlashSlam = Sp("Q Flash Slam");
            qFlashStart = Sp("Q Flash Start");
            qSlam = Sp("Q Slam");
            qSlam2 = Sp("Q Slam 2");
            qTrail = Sp("Q Trail");
            qTrail2 = Sp("Q Trail 2");
            qPillar = Sp("Q Pillar");
            qMega = Sp("Q Mega");
            q1Pillar = Sp("Q1 Pillar");
            qFallDamage = Sp("Q Fall Damage");
            scrHeads = Sp("Scr Heads");
            scrHeads2 = Sp("Scr Heads 2");

            // Spell sounds, found by name like the cyclone clip.
            foreach (AudioClip clip in Resources.FindObjectsOfTypeAll<AudioClip>())
            {
                if (clip != null && System.Array.IndexOf(SpellClipNames, clip.name) >= 0 &&
                    !spellClips.ContainsKey(clip.name))
                    spellClips.Add(clip.name, clip);
            }
            foreach (string clipName in SpellClipNames)
            {
                if (!spellClips.ContainsKey(clipName)) CompanionModMain.Say("Spell sound not found: " + clipName);
            }

            // Fireball visuals come from the Knight's own spell prefabs (the "Blast" sprite child).
            PlayMakerFSM spellFsm = FSMUtility.LocateFSM(hero.gameObject, "Spell Control");
            if (spellFsm != null)
            {
                fireballBlast1 = ExtractBlast(FindSpawnedPrefab(spellFsm, "Fireball 1"), "Fireball Blast");
                fireballBlast2 = ExtractBlast(FindSpawnedPrefab(spellFsm, "Fireball 2"), "Fireball2 Blast");
            }
            if (fireballBlast1 == null) CompanionModMain.Say("Fireball visual template not found; Vengeful Spirit disabled.");
            if (fireballBlast2 == null) CompanionModMain.Say("Fireball 2 visual template not found; Shade Soul uses level 1 look.");

            fireballOk = fireballBlast1 != null && qFallDamage != null &&
                         HasClips("Fireball Antic", "Fireball1 Cast");
            quakeOk = qSlam != null && qFallDamage != null && qCharge != null &&
                      HasClips("Quake Antic", "Quake Fall", "Quake Land");
            screamOk = scrHeads != null && HasClips("Scream Start", "Scream", "Scream End");

            CompanionModMain.Say("Spells ready: fireball=" + fireballOk + ", quake=" + quakeOk + ", scream=" + screamOk);
        }

        // Crystal Heart setup: damage box (kept from the Knight), effect templates, sounds and audio sources.
        private void BuildSuperDash()
        {
            sdDamage = transform.Find("SuperDash Damage");

            foreach (AudioClip clip in Resources.FindObjectsOfTypeAll<AudioClip>())
            {
                if (clip != null && System.Array.IndexOf(SdClipNames, clip.name) >= 0 &&
                    !spellClips.ContainsKey(clip.name))
                    spellClips.Add(clip.name, clip);
            }
            foreach (string clipName in SdClipNames)
            {
                if (!spellClips.ContainsKey(clipName)) CompanionModMain.Say("Crystal Heart sound not found: " + clipName);
            }

            Transform effects = hero.transform.Find("Effects");
            sdChargeTpl = ExtractFx(effects, "SD Charge");
            sdBlingTpl = ExtractFx(effects, "SD Bling");
            sdTrailTpl = ExtractFx(effects, "SD Trail");
            sdBurstTpl = ExtractFx(effects, "SD Burst");
            sdShardLeftTpl = ExtractFx(effects, "SD Crystal Burst GL");
            sdShardRightTpl = ExtractFx(effects, "SD Crystal Burst GR");

            // The ground crystals are a pooled prefab ("SD Crystal") spawned by the Knight's crystal generators.
            Transform gen = effects != null ? effects.Find("SD Crystal Gen G1") : null;
            PlayMakerFSM genSpawn = gen != null ? FSMUtility.LocateFSM(gen.gameObject, "Spawn") : null;
            GameObject crystalPrefab = genSpawn != null ? FindSpawnedPrefab(genSpawn, "Gen") : null;
            sdCrystalTpl = ExtractCrystal(crystalPrefab);
            if (sdCrystalTpl == null) CompanionModMain.Say("SD Crystal prefab not found; no ground crystals.");

            sdChargeSrc = MakeSdSource("SD Charge Audio", false);
            sdLoopSrc = MakeSdSource("SD Loop Audio", true);
            AudioClip loopClip;
            if (spellClips.TryGetValue("hero_super_dash_loop", out loopClip)) sdLoopSrc.clip = loopClip;

            if (sdDamage == null) CompanionModMain.Say("SuperDash Damage object missing; Crystal Heart disabled.");
            sdOk = sdDamage != null && HasClips("SD Charge Ground", "SD Dash", "SD Hit Wall", "SD Air Brake");
            CompanionModMain.Say("Crystal Heart ready: " + sdOk + " (effects: charge=" + (sdChargeTpl != null) +
                                 ", trail=" + (sdTrailTpl != null) + ", burst=" + (sdBurstTpl != null) + ")");
        }

        // Copies an effect object under the inactive holder (no Awake) and strips its FSMs and colliders.
        private static GameObject ExtractFx(Transform effects, string childName)
        {
            GameObject holder = CompanionModMain.Holder;
            if (effects == null || holder == null) return null;
            Transform src = effects.Find(childName);
            if (src == null)
            {
                CompanionModMain.Say("Crystal Heart effect not found: " + childName);
                return null;
            }

            GameObject copy = Instantiate(src.gameObject, holder.transform);
            copy.name = childName + " (companion template)";
            foreach (PlayMakerFSM f in copy.GetComponentsInChildren<PlayMakerFSM>(true)) DestroyImmediate(f);
            foreach (Collider2D c in copy.GetComponentsInChildren<Collider2D>(true)) DestroyImmediate(c);
            return copy;
        }

        private static GameObject ExtractCrystal(GameObject prefab)
        {
            GameObject holder = CompanionModMain.Holder;
            if (prefab == null || holder == null) return null;

            GameObject copy = Instantiate(prefab, holder.transform);
            copy.name = "SD Crystal (companion template)";
            foreach (PlayMakerFSM f in copy.GetComponentsInChildren<PlayMakerFSM>(true)) DestroyImmediate(f);
            foreach (Collider2D c in copy.GetComponentsInChildren<Collider2D>(true)) DestroyImmediate(c);
            foreach (MonoBehaviour m in copy.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (m == null) continue;
                string typeName = m.GetType().Name;
                if (typeName.IndexOf("Recycle", System.StringComparison.Ordinal) >= 0 ||
                    typeName.StartsWith("DeactivateAfter", System.StringComparison.Ordinal))
                    DestroyImmediate(m);
            }

            var names = new List<string>();
            foreach (Component comp in copy.GetComponentsInChildren<Component>(true))
            {
                if (comp != null) names.Add(comp.GetType().Name);
            }
            CompanionModMain.Say("SD Crystal template components: " + string.Join(", ", names.ToArray()));
            return copy;
        }

        private AudioSource MakeSdSource(string sourceName, bool loop)
        {
            GameObject go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.volume = 1f;
            if (rootAudio != null)
            {
                src.outputAudioMixerGroup = rootAudio.outputAudioMixerGroup;
                src.spatialBlend = rootAudio.spatialBlend;
                src.minDistance = rootAudio.minDistance;
                src.maxDistance = rootAudio.maxDistance;
                src.rolloffMode = rootAudio.rolloffMode;
            }
            return src;
        }

        private bool HasClips(params string[] names)
        {
            foreach (string clipName in names)
            {
                if (anim.GetClipByName(clipName) == null)
                {
                    CompanionModMain.Say("Missing animation clip: " + clipName);
                    return false;
                }
            }
            return true;
        }

        private static GameObject FindSpawnedPrefab(PlayMakerFSM fsm, string stateName)
        {
            foreach (FsmState state in fsm.Fsm.States)
            {
                if (state.Name != stateName) continue;
                foreach (FsmStateAction action in state.Actions)
                {
                    if (action.GetType().Name != "SpawnObjectFromGlobalPool") continue;
                    FieldInfo field = action.GetType().GetField("gameObject", BindingFlags.Public | BindingFlags.Instance);
                    FsmGameObject fgo = field != null ? field.GetValue(action) as FsmGameObject : null;
                    if (fgo != null && fgo.Value != null) return fgo.Value;
                }
            }
            return null;
        }

        // Copies the prefab under the inactive holder (so none of its FSMs run) and returns the blast child.
        private static GameObject ExtractBlast(GameObject prefab, string childName)
        {
            GameObject holder = CompanionModMain.Holder;
            if (prefab == null || holder == null) return null;
            GameObject copy = Instantiate(prefab, holder.transform);
            copy.name = prefab.name + " (companion template)";
            Transform blast = copy.transform.Find(childName);
            return blast != null ? blast.gameObject : null;
        }

        private T ReadHeroField<T>(string fieldName, T fallback)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic |
                                       BindingFlags.Instance | BindingFlags.Static;
            FieldInfo field = typeof(HeroController).GetField(fieldName, flags);
            if (field == null)
            {
                CompanionModMain.Say("HeroController field '" + fieldName + "' not found; using fallback value.");
                return fallback;
            }

            try
            {
                object value = field.GetValue(field.IsStatic ? null : (object)hero);
                return value is T ? (T)value : fallback;
            }
            catch
            {
                return fallback;
            }
        }

        private void OnDestroy()
        {
            if (CompanionModMain.Companion == this) CompanionModMain.Companion = null;
        }

        private AudioSource FindSound(string soundName)
        {
            Transform t = transform.Find("Sounds/" + soundName);
            return t != null ? t.GetComponent<AudioSource>() : null;
        }

        // Per-frame updates.
        private void Update()
        {
            if (hero == null)
            {
                Destroy(gameObject);
                return;
            }

            GameManager gm = GameManager.instance;
            if (gm != null)
            {
                if (gm.sceneName != lastScene)
                {
                    lastScene = gm.sceneName;
                    EnterWaiting();
                }

                bool ok = gm.IsGameplayScene() && !hero.cState.transitioning;
                if (!ok) EnterWaiting();
                else if (waitingForHero && hero.acceptingInput && gm.gameState == GlobalEnums.GameState.PLAYING)
                    LeaveWaiting();
            }

            if (waitingForHero) return;
            UpdateAnimation();
            UpdateBlink();
        }

        private void EnterWaiting()
        {
            if (waitingForHero && !rb.simulated) return;
            waitingForHero = true;
            CancelCurrentAttack();
            CancelArt();
            CancelSpell(true);
            CancelSuperDash();
            bouncing = false;
            pendingDashSlash = false;
            rb.velocity = Vector2.zero;
            rb.simulated = false;
            meshRenderer.enabled = false;
            StopFootsteps();
            mode = Mode.Normal;
            rb.gravityScale = gravity;
            jumping = false;
            doubleJumping = false;
            ResetWallState();
            invulUntil = 0f;
        }

        private void LeaveWaiting()
        {
            Teleport();
            rb.simulated = true;
            meshRenderer.enabled = true;
            waitingForHero = false;
            anim.Play("Idle");
        }

        private void Teleport()
        {
            CancelArt();
            CancelSpell(true);
            CancelSuperDash();
            bouncing = false;
            pendingDashSlash = false;
            navPath = null;
            navActive = false;
            navNaiveTimer = 0f;
            navBestDist = float.MaxValue;
            Vector3 hp = hero.transform.position;
            float side = hero.cState.facingRight ? -1f : 1f;
            Vector3 p = new Vector3(hp.x + side * 1.2f, hp.y + 0.3f, hp.z + 0.01f);
            transform.position = p;
            rb.position = new Vector2(p.x, p.y);
            rb.velocity = Vector2.zero;
            mode = Mode.Normal;
            rb.gravityScale = gravity;
            Face(hero.cState.facingRight);
            turnPending = false;
            target = null;
            targetHm = null;
            bossMode = false;
            jumping = false;
            doubleJumping = false;
            ResetWallState();
            stuckTimer = 0f;
            lastJumpTime = -10f;
        }

        // Physics step.
        private void FixedUpdate()
        {
            if (waitingForHero || hero == null) return;
            GameManager gm = GameManager.instance;
            if (gm == null || gm.gameState != GlobalEnums.GameState.PLAYING) return;

            float dt = Time.fixedDeltaTime;
            PlayerData pd = PlayerData.instance;
            UpdateGrounded();
            Vector2 pos = body.bounds.center;
            Vector2 hp = hero.transform.position;

            if (Vector2.Distance(pos, hp) > (bossMode ? TeleportDistance * 2f : TeleportDistance) || pos.y < hp.y - 20f)
            {
                Teleport();
                return;
            }

            // Stagger: freeze, then knockback.
            if (mode == Mode.Frozen)
            {
                rb.velocity = Vector2.zero;
                modeTimer -= dt;
                if (modeTimer <= 0f)
                {
                    mode = Mode.Recoiling;
                    modeTimer = recoilDuration;
                }
                return;
            }
            if (mode == Mode.Recoiling)
            {
                rb.velocity = recoilVector;
                modeTimer -= dt;
                if (modeTimer <= 0f)
                {
                    mode = Mode.Normal;
                    rb.gravityScale = gravity;
                }
                return;
            }

            // Dash motion.
            if (mode == Mode.Dashing)
            {
                dashSteps++;
                bool blocked = dashSteps > 3 && Mathf.Abs(rb.velocity.x) < 2f;
                if (Time.time >= dashEnd || blocked) EndDash();
                else rb.velocity = new Vector2(dashDir * dashSpeed, 0f);
                return;
            }

            if (mode == Mode.Art)
            {
                StepArt();
                return;
            }

            if (mode == Mode.Spell)
            {
                StepSpell();
                return;
            }

            if (mode == Mode.SuperDash)
            {
                StepSuperDash();
                return;
            }

            if (attacking && Time.time >= attackEnd) attacking = false;

            // Pogo: a down slash that reaches an enemy, spikes or a bounce mushroom bounces the companion.
            if (attacking && currentSlash == downSlash && !pogoDone && Time.time - attackStart > 0.03f)
                CheckPogo();
            float actualVx = rb.velocity.x;

            ChooseTarget(pos, hp);
            if (target != null)
            {
                navPath = null;
                navActive = false;
            }
            if (navPath == null && CheckLost(pos, hp, dt)) return;
            float goalX = target != null ? TargetBounds().center.x : hp.x;
            float goalY = target != null ? TargetBounds().center.y : hp.y;

            float dir = 0f;
            if (target != null)
            {
                Bounds tb = TargetBounds();
                float dx = tb.center.x - pos.x;
                float gapX = Mathf.Max(0f, Mathf.Abs(dx) - tb.extents.x);
                float gapY = Mathf.Max(0f, Mathf.Abs(tb.center.y - pos.y) - tb.extents.y);

                if (gapX > EngageGap) dir = Mathf.Sign(dx);

                if (!attacking && !wallSliding && !wallLocked && Time.time >= nextAttackTime)
                {
                    AttackKind kind = AttackKind.None;
                    if (gapX < SideReachX && gapY < SideReachY) kind = AttackKind.Side;
                    else if (gapX < VertReachX && tb.center.y > pos.y + 0.8f && gapY < VertReachUp) kind = AttackKind.Up;
                    else if (!grounded && gapX < VertReachX && tb.center.y < pos.y - 0.8f && gapY < VertReachDown) kind = AttackKind.Down;

                    if (kind != AttackKind.None)
                    {
                        if (kind == AttackKind.Side) Face(dx > 0f);
                        StartAttack(kind);
                    }
                }
            }
            else if (UpdateNav(pd, pos, hp, dt, ref dir, ref goalX, ref goalY))
            {
                // A route to the player drives the movement this step.
            }
            else if (navTeleportNow)
            {
                navTeleportNow = false;
                Teleport();
                return;
            }
            else
            {
                float dx = hp.x - pos.x;
                float adx = Mathf.Abs(dx);
                if (following) { if (adx < FollowStop) following = false; }
                else if (adx > FollowStart) following = true;
                if (following) dir = Mathf.Sign(dx);
            }

            // Falling onto spikes: swing the nail down and bounce off them, like the Knight does.
            if (!attacking && !grounded && !wallSliding && !wallLocked && !bouncing &&
                Time.time >= nextAttackTime && rb.velocity.y < 2f && SpikesBelow())
                StartAttack(AttackKind.Down);

            if (dir != 0f && !attacking && !wallSliding && !wallLocked) Face(dir > 0f);

            // Nail arts first, then dash / double jump. Both use the current save's unlock flags.
            if (TryStartArt(pd, pos)) return;
            if (TryStartSpell(pd, pos)) return;
            if (TryStartSuperDash(pd, pos, hp)) return;
            if (TryAbilities(pd, dir, goalX, goalY, target != null)) return;

            // Wall-jump kick or wall cling takes priority over ordinary horizontal movement.
            bool handled = false;
            if (wallLocked)
            {
                rb.velocity = new Vector2(wallJumpDir * currentWalljumpSpeed, rb.velocity.y);
                currentWalljumpSpeed -= walljumpSpeedDecel;
                wallLockSteps++;
                if (wallLockSteps > wallLockLong) wallLocked = false;
                handled = true;
            }
            else if (UpdateWallSlide(pd, dir, goalY, pos))
            {
                handled = true;
            }

            if (!handled)
            {
                float speed = CurrentRunSpeed(pd);
                if (target == null && (following || navActive) && Mathf.Abs(hp.x - pos.x) > CatchUpDistance) speed *= 1.25f;
                rb.velocity = new Vector2(dir * speed, rb.velocity.y);

                // Obstacles: steps, walls, gaps and ledges above.
                if (dir != 0f && grounded && !jumping && Time.time - lastJumpTime > 0.25f)
                {
                    Bounds b = body.bounds;
                    float feetY = b.min.y;
                    float ahead = b.extents.x + 0.25f;
                    Vector2 d = new Vector2(dir, 0f);

                    bool lowHit = Physics2D.Raycast(new Vector2(b.center.x, feetY + 0.12f), d, ahead, TerrainMask);
                    bool stepHit = Physics2D.Raycast(new Vector2(b.center.x, feetY + StepHeight), d, ahead, TerrainMask);
                    bool midHit = Physics2D.Raycast(new Vector2(b.center.x, feetY + 1.0f), d, ahead, TerrainMask);

                    if (lowHit && !stepHit)
                    {
                        rb.velocity = new Vector2(rb.velocity.x, BumpVelocity);
                    }
                    else if (stepHit || midHit)
                    {
                        StartJump();
                    }
                    else
                    {
                        Vector2 gapOrigin = new Vector2(b.center.x + dir * (b.extents.x + 0.8f), feetY + 0.2f);
                        bool groundAhead = Physics2D.Raycast(gapOrigin, Vector2.down, 2.5f, TerrainMask);
                        if (!groundAhead && !navActive && hp.y > feetY - 2.0f) StartJump();
                    }

                    float refX = target != null ? TargetBounds().center.x : hp.x;
                    float refY = target != null ? TargetBounds().center.y : hp.y;
                    if (!navActive && refY > pos.y + 2.0f && Mathf.Abs(refX - pos.x) < 4f && Time.time - lastJumpTime > 1.2f)
                        StartJump();
                }

                // Stuck handling.
            if (dir != 0f && grounded && Mathf.Abs(actualVx) < 0.3f) stuckTimer += dt;
            else stuckTimer = 0f;

            if (stuckTimer > 1.2f)
            {
                stuckTimer = 0f;
                if (target != null)
                {
                    ignored = target;
                    ignoreUntil = Time.time + 4f;
                    target = null;
                }
                else
                {
                    Teleport();
                    return;
                }
            }

            } // end ordinary movement (wall cling / wall-jump was handled above)

            // Knight-style step-based jump.
            if (jumping)
            {
                if (jumpStepCount <= jumpSteps)
                {
                    rb.velocity = new Vector2(rb.velocity.x, jumpSpeed);
                    jumpStepCount++;
                }
                else
                {
                    jumping = false;
                }
            }

            // Double jump: boost starts after step 3.
            if (doubleJumping)
            {
                if (doubleJumpStepCount <= doubleJumpSteps)
                {
                    if (doubleJumpStepCount > 3)
                        rb.velocity = new Vector2(rb.velocity.x, jumpSpeed * 1.1f);
                    doubleJumpStepCount++;
                }
                else
                {
                    doubleJumping = false;
                }
            }

            // Pogo bounce: constant upward speed for a short time, like the Knight's bounce.
            if (bouncing)
            {
                if (Time.time < bounceEnd) rb.velocity = new Vector2(rb.velocity.x, bounceSpeed);
                else bouncing = false;
            }

            if (rb.velocity.y < -maxFall) rb.velocity = new Vector2(rb.velocity.x, -maxFall);
        }

        // Route finding. Used only while following the player (no enemy): when the player stands on a different
        // level, or the plain walk toward them has stopped getting closer, a route over the room's floors is
        // planned and the companion follows it step by step (walk, jump, double jump, drop).
        private bool UpdateNav(PlayerData pd, Vector2 pos, Vector2 hp, float dt, ref float dir, ref float goalX, ref float goalY)
        {
            navActive = false;
            if (nav == null || mode != Mode.Normal) return false;

            float dist = Vector2.Distance(pos, hp);
            float dy = hp.y - pos.y;
            bool heroGrounded = hero.cState.onGround;

            // Is the ordinary walk toward the player failing?
            if (dist > NavMinDistance)
            {
                if (dist < navBestDist - 1f)
                {
                    navBestDist = dist;
                    navNaiveTimer = 0f;
                }
                else
                {
                    navNaiveTimer += dt;
                }
            }
            else
            {
                navBestDist = float.MaxValue;
                navNaiveTimer = 0f;
            }
            bool want = Mathf.Abs(dy) > NavMinHeight || navNaiveTimer > NavStallNaive;

            // Arrived: back to the ordinary follow.
            if (navPath != null && dist < FollowStop * 1.5f && Mathf.Abs(dy) < 1.5f) navPath = null;

            if (navPath == null)
            {
                if (!want || !heroGrounded || Time.time < navNextPlan) return false;
                PlanPath(pos, hp);
                if (navPath == null) return false;
            }
            else if (heroGrounded && Time.time >= navNextPlan && Vector2.Distance(hp, navGoal) > NavReplanShift)
            {
                PlanPath(pos, hp);
                if (navPath == null) return false;
            }

            Vector2 feet = new Vector2(body.bounds.center.x, body.bounds.min.y);
            while (navIndex < navPath.Count && NavReached(navPath[navIndex], feet)) navIndex++;
            if (navIndex >= navPath.Count)
            {
                navPath = null;
                navNextPlan = Time.time + 0.4f;
                return false;
            }

            if (navIndex != navLastIndex)
            {
                navLastIndex = navIndex;
                navStallTimer = 0f;
            }
            else
            {
                navStallTimer += dt;
                if (navStallTimer > NavStallStep)
                {
                    CompanionModMain.Say("Nav: stuck on step " + navIndex + " of " + navPath.Count + "; teleporting.");
                    navPath = null;
                    navStallTimer = 0f;
                    navTeleportNow = true;
                    return false;
                }
            }

            NavStep wp = navPath[navIndex];
            goalX = wp.Feet.x;
            goalY = wp.Feet.y + body.bounds.size.y * 0.5f;
            float dxw = wp.Feet.x - feet.x;
            float move = 0f;

            if (!grounded)
            {
                // In the air: steer toward the step, but climb first when the step is a ledge above.
                move = Mathf.Abs(dxw) > 0.25f ? Mathf.Sign(dxw) : 0f;
                if (wp.Edge == NavEdge.Jump && wp.Feet.y > wp.From.y + 0.75f && feet.y < wp.Feet.y - 1.2f && rb.velocity.y > 0.5f)
                    move = 0f;
            }
            else if (wp.Edge == NavEdge.Jump && Mathf.Abs(feet.y - wp.From.y) < 0.7f &&
                     Mathf.Abs(feet.x - wp.From.x) <= Mathf.Abs(feet.x - wp.Feet.x))
            {
                // On the take-off side: walk to the take-off point, then jump.
                float toFrom = wp.From.x - feet.x;
                if (Mathf.Abs(toFrom) > 0.3f)
                {
                    move = Mathf.Sign(toFrom);
                }
                else
                {
                    StartJump();
                    move = Mathf.Sign(dxw);
                }
            }
            else
            {
                move = Mathf.Abs(dxw) > 0.2f ? Mathf.Sign(dxw) : 0f;
            }

            // Far behind on flat ground: let the dash / catch-up logic see the player as the goal.
            if (wp.Edge == NavEdge.Walk && move != 0f && Mathf.Abs(hp.x - feet.x) > CatchUpDistance &&
                Mathf.Sign(hp.x - feet.x) == move)
                goalX = hp.x;

            dir = move;
            navActive = true;
            return true;
        }

        private bool NavReached(NavStep step, Vector2 feet)
        {
            float ddx = Mathf.Abs(step.Feet.x - feet.x);
            float ddy = Mathf.Abs(step.Feet.y - feet.y);
            if (step.Edge == NavEdge.Walk) return ddx < 0.35f && ddy < 0.9f;
            return grounded && ddx < 0.6f && ddy < 0.7f;
        }

        private void PlanPath(Vector2 pos, Vector2 hp)
        {
            navNextPlan = Time.time + NavReplanInterval;
            navPath = null;
            navIndex = 0;
            navLastIndex = -1;
            navStallTimer = 0f;
            navGoal = hp;

            PlayerData pd = PlayerData.instance;
            Bounds b = body.bounds;
            nav.Configure(b.size, CurrentRunSpeed(pd), jumpSpeed, jumpSteps, gravity,
                          pd.hasDoubleJump, doubleJumpSteps, pd.hasDash, dashSpeed * dashTime);

            BoxCollider2D heroBox = hero.GetComponent<BoxCollider2D>();
            float heroFeet = heroBox != null ? heroBox.bounds.min.y : hp.y - 0.8f;
            Vector2 start = new Vector2(b.center.x, b.min.y);
            Vector2 goal = new Vector2(hp.x, heroFeet);

            List<NavStep> path = nav.FindPath(start, goal);
            bool log = Time.time - navLogTime > 2f;
            if (path == null)
            {
                if (log)
                {
                    navLogTime = Time.time;
                    CompanionModMain.Say("Nav: " + nav.LastFailure + " (jump height " + nav.JumpHeight.ToString("0.0") +
                                         ", double " + nav.DoubleJumpExtra.ToString("0.0") + ").");
                }
                return;
            }
            if (path.Count == 0) return;

            navPath = path;
            if (log)
            {
                navLogTime = Time.time;
                int jumps = 0, drops = 0;
                foreach (NavStep st in path)
                {
                    if (st.Edge == NavEdge.Jump) jumps++;
                    else if (st.Edge == NavEdge.Drop) drops++;
                }
                CompanionModMain.Say("Nav: route to the player, " + path.Count + " steps (" + jumps + " jumps, " + drops +
                                     " drops; jump height " + nav.JumpHeight.ToString("0.0") + ").");
            }
        }

        // Nail arts.
        private bool TargetValid()
        {
            if (target == null || targetHm == null || targetHm.isDead || !targetHm.gameObject.activeInHierarchy)
                return false;
            // A boss stays the target while its collider is switched off between attacks and phases.
            return bossMode || (target.enabled && target.gameObject.activeInHierarchy);
        }

        // The target's collider bounds, or a rough box around the boss while its collider is off.
        private Bounds TargetBounds()
        {
            if (target != null && target.enabled && target.gameObject.activeInHierarchy) return target.bounds;
            if (targetHm != null)
                return new Bounds(targetHm.transform.position + new Vector3(0f, 0.5f, 0f), new Vector3(2f, 3f, 1f));
            return new Bounds(Vector3.zero, Vector3.zero);
        }

        // The Nail Arts FSM uses these exact save flags on this build:
        // Cyclone Slash = hasCyclone; Great Slash = hasDashSlash; Dash Slash = hasUpwardSlash.
        private bool TryStartArt(PlayerData pd, Vector2 pos)
        {
            if (!TargetValid() || !grounded || attacking || wallSliding || wallLocked) return false;
            if (Time.time < nextArtTime || Time.time < nextArtRoll) return false;
            nextArtRoll = Time.time + ArtRollInterval;
            if (Random.value > ArtChance) return false;

            Bounds tb = TargetBounds();
            float dx = tb.center.x - pos.x;
            float gapX = Mathf.Max(0f, Mathf.Abs(dx) - tb.extents.x);
            float gapY = Mathf.Max(0f, Mathf.Abs(tb.center.y - pos.y) - tb.extents.y);

            bool canCyclone = pd.hasCyclone && cycloneObj != null &&
                              gapX < CycloneReachX && gapY < CycloneReachY;
            bool canGreat = pd.hasDashSlash && greatObj != null &&
                            gapX < GreatReachX && gapY < GreatReachY;
            if (!canCyclone && !canGreat) return false;

            Art pick;
            if (canCyclone && canGreat) pick = Random.value < 0.5f ? Art.CycloneStart : Art.Great;
            else pick = canCyclone ? Art.CycloneStart : Art.Great;

            Face(dx > 0f);
            StartCharge(pick);
            return true;
        }

        private void StartCharge(Art pick)
        {
            CancelCurrentAttack();
            bouncing = false;
            mode = Mode.Art;
            art = Art.Charge;
            chosenArt = pick;
            artStart = Time.time;
            artEnd = Time.time + chargeTime;
            rb.velocity = new Vector2(0f, rb.velocity.y);
            StopFootsteps();
            anim.Play("NA Charge");
        }

        private void StepArt()
        {
            switch (art)
            {
                case Art.Charge:
                    rb.velocity = new Vector2(0f, rb.velocity.y);
                    if (Time.time >= artEnd) ReleaseCharge();
                    break;

                case Art.Great:
                    rb.velocity = Vector2.zero;
                    if (Time.time >= artEnd) EndArt();
                    break;

                case Art.DashSlash:
                    rb.velocity = Time.time < artDashEnd
                        ? new Vector2(artDir * DashSlashSpeed, 0f)
                        : new Vector2(0f, rb.velocity.y);
                    if (Time.time >= artEnd) EndArt();
                    break;

                case Art.CycloneStart:
                    rb.velocity = new Vector2(0f, Mathf.Max(rb.velocity.y, CycloneHoverFloor));
                    if (Time.time >= artEnd) BeginCycloneSpin();
                    break;

                case Art.CycloneSpin:
                    StepCyclone();
                    break;

                case Art.CycloneEnd:
                    rb.velocity = new Vector2(0f, rb.velocity.y);
                    if (Time.time >= artEnd) EndArt();
                    break;

                default:
                    EndArt();
                    break;
            }
        }

        private void ReleaseCharge()
        {
            if (chosenArt == Art.Great)
            {
                art = Art.Great;
                artEnd = Time.time + ClipSeconds("NA Big Slash", 0.4f);
                ActivateArtObject(greatObj, greatPos, greatScale, true, facingRight ? 0f : 180f);
                PlayOnce(greatClip);
                anim.Play("NA Big Slash");
            }
            else
            {
                art = Art.CycloneStart;
                artEnd = Time.time + ClipSeconds("NA Cyclone Start", 0.1f);
                rb.velocity = new Vector2(0f, Mathf.Max(rb.velocity.y, CycloneHoverFloor));
                anim.Play("NA Cyclone Start");
            }
        }

        private void BeginCycloneSpin()
        {
            art = Art.CycloneSpin;
            spinStart = Time.time;
            artEnd = Time.time + 0.45f;
            nextExtend = Time.time + 0.25f;
            ActivateArtObject(cycloneObj, cyclonePos, cycloneScale, false, 0f);
            PlayOnce(cycloneClip);
            anim.Play("NA Cyclone");
        }

        private void StepCyclone()
        {
            Vector2 center = body.bounds.center;
            float vx = 0f;
            bool close = false;
            if (TargetValid())
            {
                float dx = TargetBounds().center.x - center.x;
                if (Mathf.Abs(dx) > 0.8f) vx = Mathf.Sign(dx) * cycloneSpeed;
                close = Vector2.Distance(TargetBounds().center, center) < CycloneReachX * 1.4f;
            }
            rb.velocity = new Vector2(vx, Mathf.Max(rb.velocity.y, CycloneHoverFloor));

            if (close && Time.time >= nextExtend)
            {
                artEnd += 0.3f;
                nextExtend = Time.time + 0.25f;
            }
            if (artEnd > spinStart + 1.2f) artEnd = spinStart + 1.2f;
            if (Time.time >= artEnd) EndCycloneSpin();
        }

        private void EndCycloneSpin()
        {
            SendCycloneEnd();
            art = Art.CycloneEnd;
            artEnd = Time.time + ClipSeconds("NA Cyclone End", 0.1f);
            anim.Play("NA Cyclone End");
        }

        private void SendCycloneEnd()
        {
            if (cycloneObj == null) return;
            PlayMakerFSM fsm = FSMUtility.LocateFSM(cycloneObj.gameObject, "Control Collider");
            if (fsm != null) fsm.SendEvent("CYCLONE END");
        }

        private void StartDashSlash(float dx)
        {
            Face(dx > 0f);
            artDir = facingRight ? 1f : -1f;
            mode = Mode.Art;
            art = Art.DashSlash;
            artStart = Time.time;
            artDashEnd = Time.time + 0.1f;
            artEnd = Time.time + ClipSeconds("NA Dash Slash", 0.25f);
            ActivateArtObject(dashSlashObj, dashSlashPos, dashSlashScale, true, facingRight ? 0f : 180f);
            anim.Play("NA Dash Slash");
        }

        private void EndArt()
        {
            mode = Mode.Normal;
            art = Art.None;
            pendingDashSlash = false;
            nextArtTime = Time.time + ArtCooldown;
        }

        private void CancelArt()
        {
            if (art == Art.None && mode != Mode.Art) return;

            if (art == Art.CycloneStart || art == Art.CycloneSpin || art == Art.CycloneEnd)
                SendCycloneEnd();
            else if (art == Art.Great)
                DeactivateArtObject(greatObj, greatPos, greatScale);
            else if (art == Art.DashSlash)
                DeactivateArtObject(dashSlashObj, dashSlashPos, dashSlashScale);

            if (art != Art.None) nextArtTime = Time.time + ArtCooldown;
            art = Art.None;
            pendingDashSlash = false;
            if (mode == Mode.Art) mode = Mode.Normal;
        }

        private void ActivateArtObject(Transform artTransform, Vector3 localPosition, Vector3 localScale,
                                       bool setDirection, float direction)
        {
            if (artTransform == null) return;
            GameObject go = artTransform.gameObject;
            if (go.activeSelf) go.SetActive(false);
            if (artTransform.parent != attacksRoot) artTransform.SetParent(attacksRoot, false);
            artTransform.localPosition = localPosition;
            artTransform.localScale = localScale;
            if (setDirection)
            {
                PlayMakerFSM damageFsm = FSMUtility.LocateFSM(go, "damages_enemy");
                if (damageFsm != null)
                {
                    var directionVariable = damageFsm.FsmVariables.FindFsmFloat("direction");
                    if (directionVariable != null) directionVariable.Value = direction;
                }
            }
            go.SetActive(true);
        }

        private void DeactivateArtObject(Transform artTransform, Vector3 localPosition, Vector3 localScale)
        {
            if (artTransform == null) return;
            artTransform.gameObject.SetActive(false);
            if (artTransform.parent != attacksRoot) artTransform.SetParent(attacksRoot, false);
            artTransform.localPosition = localPosition;
            artTransform.localScale = localScale;
        }

        private float ClipSeconds(string clipName, float fallback)
        {
            tk2dSpriteAnimationClip clip = anim.GetClipByName(clipName);
            return clip != null && clip.fps > 0f && clip.frames != null
                ? (float)clip.frames.Length / clip.fps
                : fallback;
        }

        // Spell casting. Levels come from the save: fireballLevel, quakeLevel, screamLevel (0 = locked).
        private bool TryStartSpell(PlayerData pd, Vector2 pos)
        {
            if (!TargetValid() || attacking || wallSliding || wallLocked) return false;
            if (Time.time < nextSpellTime || Time.time < nextSpellRoll) return false;
            nextSpellRoll = Time.time + SpellRollInterval;
            if (Random.value > SpellChance) return false;

            Bounds tb = TargetBounds();
            float dx = tb.center.x - pos.x;
            float dy = tb.center.y - pos.y;
            float gapX = Mathf.Max(0f, Mathf.Abs(dx) - tb.extents.x);
            float gapY = Mathf.Max(0f, Mathf.Abs(dy) - tb.extents.y);
            float now = Time.time;

            SpellOptions.Clear();

            // Vengeful Spirit / Shade Soul: a clear shot from a distance.
            if (fireballOk && pd.fireballLevel > 0 && now >= nextFireballTime &&
                gapX > FireballMinGap && gapX < FireballMaxGap && gapY < FireballReachY &&
                !Physics2D.Linecast(pos, tb.center, WallMask))
                SpellOptions.Add(SpellKind.Fireball);

            // Desolate Dive / Descending Dark: a shockwave on landing, from the ground or diving at something below.
            if (quakeOk && pd.quakeLevel > 0 && now >= nextQuakeTime)
            {
                bool groundShock = grounded && gapX < QuakeReachX && gapY < QuakeReachY;
                bool diveDown = !grounded && dy < -1.0f && gapX < QuakeAirReachX &&
                                Physics2D.Raycast(pos, Vector2.down, 14f, TerrainMask).collider != null;
                if (groundShock || diveDown) SpellOptions.Add(SpellKind.Quake);
            }

            // Howling Wraiths / Abyss Shriek: enemies close by, level with or above the companion.
            if (screamOk && pd.screamLevel > 0 && now >= nextScreamTime && grounded &&
                gapX < ScreamReachX && dy > -ScreamReachDown && dy < ScreamReachUp)
                SpellOptions.Add(SpellKind.Scream);

            if (SpellOptions.Count == 0) return false;
            SpellKind pick = SpellOptions[Random.Range(0, SpellOptions.Count)];

            if (pick != SpellKind.Quake) Face(dx > 0f);
            StartSpell(pick, pd);
            return true;
        }

        private void StartSpell(SpellKind kind, PlayerData pd)
        {
            CancelCurrentAttack();
            jumping = false;
            doubleJumping = false;
            turnPending = false;
            StopFootsteps();

            bouncing = false;
            mode = Mode.Spell;
            spellKind = kind;
            spellStart = Time.time;
            pillarShown = false;
            rb.gravityScale = 0f;
            rb.velocity = Vector2.zero;

            if (kind == SpellKind.Fireball)
            {
                bool lv2 = pd.fireballLevel >= 2 && fireballBlast2 != null && anim.GetClipByName("Fireball2 Cast") != null;
                spellLevel = lv2 ? 2 : 1;
                nextFireballTime = Time.time + FireballCooldown;
                anim.Play("Fireball Antic");
                SetPhase(SpellPhase.Antic, ClipSeconds("Fireball Antic", 0.1f));
            }
            else if (kind == SpellKind.Quake)
            {
                bool lv2 = pd.quakeLevel >= 2 && qSlam2 != null && qTrail2 != null && qPillar != null && qMega != null &&
                           anim.GetClipByName("Quake Fall 2") != null && anim.GetClipByName("Quake Land 2") != null;
                spellLevel = lv2 ? 2 : 1;
                nextQuakeTime = Time.time + QuakeCooldown;
                quakeRise = grounded ? QuakeGroundRise : 0f;
                Restart(qCharge);
                PlaySpellSound("hero_quake_spell_prepare");
                anim.Play("Quake Antic");
                SetPhase(SpellPhase.Antic, ClipSeconds("Quake Antic", 0.25f));
            }
            else
            {
                bool lv2 = pd.screamLevel >= 2 && scrHeads2 != null && anim.GetClipByName("Scream 2") != null &&
                           anim.GetClipByName("Scream End 2") != null;
                spellLevel = lv2 ? 2 : 1;
                nextScreamTime = Time.time + ScreamCooldown;
                PlaySpellSound(lv2 ? "hero_void_scream_spell" : "hero_scream_spell");
                anim.Play("Scream Start");
                SetPhase(SpellPhase.Antic, ClipSeconds("Scream Start", 0.1f));
            }

            CompanionModMain.Say("Companion casts " + kind + " (level " + spellLevel + ").");
        }

        private void SetPhase(SpellPhase phase, float duration)
        {
            spellPhase = phase;
            spellPhaseStart = Time.time;
            spellPhaseEnd = Time.time + duration;
        }

        private void StepSpell()
        {
            float now = Time.time;
            if (now - spellStart > SpellTimeout)
            {
                EndSpell();
                return;
            }

            switch (spellKind)
            {
                case SpellKind.Fireball: StepFireball(now); break;
                case SpellKind.Quake: StepQuake(now); break;
                case SpellKind.Scream: StepScream(now); break;
                default: EndSpell(); break;
            }
        }

        private void StepFireball(float now)
        {
            if (spellPhase == SpellPhase.Antic)
            {
                rb.velocity = Vector2.zero;
                if (now < spellPhaseEnd) return;

                string clip = spellLevel == 2 ? "Fireball2 Cast" : "Fireball1 Cast";
                anim.Play(clip);
                SpawnFireball();
                PlaySpellSound("hero_fireball");
                SetPhase(SpellPhase.Cast, ClipSeconds(clip, 0.3f));
                return;
            }

            // Small recoil away from the shot while the cast clip plays.
            rb.velocity = new Vector2(facingRight ? -FireballRecoilSpeed : FireballRecoilSpeed, 0f);
            if (now >= spellPhaseEnd) EndSpell();
        }

        private void StepQuake(float now)
        {
            bool lv2 = spellLevel == 2;

            if (spellPhase == SpellPhase.Antic)
            {
                // Hop up (from the ground), slowing by 5% each step like the Knight.
                rb.velocity = new Vector2(0f, quakeRise);
                quakeRise *= 0.95f;
                if (now < spellPhaseEnd) return;

                PlaySpellSound("hero_quake_spell_dash");
                if (SpellFlashes) Restart(qFlashStart);
                Switch(qCharge, false);
                Switch(qFallDamage, true);
                Restart(lv2 ? qTrail2 : qTrail);
                anim.Play(lv2 ? "Quake Fall 2" : "Quake Fall");
                SetPhase(SpellPhase.Fall, SpellTimeout);
                return;
            }

            if (spellPhase == SpellPhase.Fall)
            {
                float vy = rb.velocity.y;
                bool landed = now - spellPhaseStart > 0.06f && (grounded || vy > -5f);
                if (!landed)
                {
                    rb.velocity = new Vector2(0f, -QuakeFallSpeed);
                    return;
                }

                rb.velocity = Vector2.zero;
                PlaySpellSound(lv2 ? "hero_void_quake_impact" : "hero_quake_spell_impact");
                Switch(qFallDamage, false);
                Switch(qTrail, false);
                Switch(qTrail2, false);
                if (SpellFlashes) Restart(qFlashSlam);
                if (lv2)
                {
                    Restart(qSlam2);
                }
                else
                {
                    Restart(q1Pillar);
                    Restart(qSlam);
                }

                string clip = lv2 ? "Quake Land 2" : "Quake Land";
                anim.Play(clip);
                SetPhase(SpellPhase.Land, ClipSeconds(clip, lv2 ? 0.7f : 0.75f));
                return;
            }

            // Landed: the shockwave objects run on their own; the second-level pillar rises after 0.4 s.
            rb.velocity = Vector2.zero;
            if (lv2 && !pillarShown && now - spellPhaseStart >= 0.4f)
            {
                pillarShown = true;
                Restart(qPillar);
                Restart(qMega);
            }
            if (now >= spellPhaseEnd) EndSpell();
        }

        private void StepScream(float now)
        {
            bool lv2 = spellLevel == 2;
            rb.velocity = Vector2.zero;

            switch (spellPhase)
            {
                case SpellPhase.Antic:
                    if (now < spellPhaseEnd) return;
                    Restart(lv2 ? scrHeads2 : scrHeads);
                    anim.Play(lv2 ? "Scream 2" : "Scream");
                    SetPhase(SpellPhase.Cast, 0.3f);
                    return;

                case SpellPhase.Cast:
                    if (now < spellPhaseEnd) return;
                    SetPhase(SpellPhase.Hold, 0.15f);
                    return;

                case SpellPhase.Hold:
                    if (now < spellPhaseEnd) return;
                    string endClip = lv2 ? "Scream End 2" : "Scream End";
                    anim.Play(endClip);
                    SetPhase(SpellPhase.End, ClipSeconds(endClip, 0.05f));
                    return;

                default:
                    if (now >= spellPhaseEnd) EndSpell();
                    return;
            }
        }

        private void EndSpell()
        {
            CancelSpell(false);
            nextSpellTime = Time.time + SpellGlobalCooldown;
        }

        // everything = also switch off effects that would normally finish on their own (scene change, teleport).
        private void CancelSpell(bool everything)
        {
            if (spellKind != SpellKind.None || mode == Mode.Spell)
            {
                Switch(qCharge, false);
                Switch(qFallDamage, false);
                Switch(qTrail, false);
                Switch(qTrail2, false);
                nextSpellTime = Mathf.Max(nextSpellTime, Time.time + 1f);
            }

            if (everything)
            {
                Switch(qFlashSlam, false);
                Switch(qFlashStart, false);
                Switch(qSlam, false);
                Switch(qSlam2, false);
                Switch(qPillar, false);
                Switch(qMega, false);
                Switch(q1Pillar, false);
                Switch(scrHeads, false);
                Switch(scrHeads2, false);
            }

            if (mode == Mode.Spell)
            {
                mode = Mode.Normal;
                rb.gravityScale = gravity;
            }
            spellKind = SpellKind.None;
            spellPhase = SpellPhase.None;
        }

        private static void Restart(Transform t)
        {
            if (t == null) return;
            t.gameObject.SetActive(false);
            t.gameObject.SetActive(true);
        }

        private static void Switch(Transform t, bool on)
        {
            if (t != null && t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
        }

        private void PlaySpellSound(string clipName)
        {
            AudioClip clip;
            if (spellClips.TryGetValue(clipName, out clip)) PlayOnce(clip);
        }

        // The Knight's fireball copies the real Knight's facing, so the companion shoots its own copy:
        // same sprites, a hitbox cloned from the Knight's "damages_enemy" spell hitbox, flies straight,
        // passes through enemies and bursts on walls.
        private void SpawnFireball()
        {
            bool lv2 = spellLevel == 2;
            GameObject template = lv2 ? fireballBlast2 : fireballBlast1;
            if (template == null || qFallDamage == null) return;

            int dir = facingRight ? 1 : -1;
            float scale = lv2 ? FireballScale2 : FireballScale1;
            Vector3 origin = transform.position;
            int layer = CompanionModMain.SlashLayer;

            // Muzzle flash.
            GameObject muzzle = Instantiate(template);
            muzzle.transform.position = origin + new Vector3(dir * 1.1f, 0f, 0f);
            muzzle.transform.localScale = new Vector3(dir * scale, scale, 1f);
            muzzle.layer = layer;
            SkinTrack(muzzle);
            tk2dSpriteAnimator muzzleAnim = muzzle.GetComponent<tk2dSpriteAnimator>();
            string blastClip = lv2 ? "Blast Lv2" : "Blast";
            if (muzzleAnim != null && muzzleAnim.GetClipByName(blastClip) != null) muzzleAnim.Play(blastClip);
            Destroy(muzzle, 0.6f);

            // The projectile.
            GameObject ball = Instantiate(template);
            ball.name = "CompanionFireball";
            ball.layer = layer;
            SkinTrack(ball);
            ball.transform.position = origin + new Vector3(dir * 0.5f, 0f, 0f);
            ball.transform.localScale = new Vector3(dir * scale, scale, 1f);
            foreach (Component c in ball.GetComponents<Component>())
            {
                if (c != null && c.GetType().Name == "DeactivateAfter2dtkAnimation") DestroyImmediate(c);
            }

            Rigidbody2D ballBody = ball.AddComponent<Rigidbody2D>();
            ballBody.bodyType = RigidbodyType2D.Kinematic;
            ballBody.gravityScale = 0f;
            ball.AddComponent<CompanionSpellMarker>();

            GameObject hit = Instantiate(qFallDamage.gameObject);
            hit.name = "FireballHit";
            hit.transform.SetParent(ball.transform, false);
            hit.layer = layer;
            foreach (Collider2D c in hit.GetComponents<Collider2D>()) DestroyImmediate(c);
            CircleCollider2D col = hit.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.3f; // parent scale makes this about 0.6 / 0.9 world units

            PlayMakerFSM damageFsm = FSMUtility.LocateFSM(hit, "damages_enemy");
            if (damageFsm != null)
            {
                var damage = damageFsm.FsmVariables.FindFsmInt("damageDealt");
                var direction = damageFsm.FsmVariables.FindFsmFloat("direction");
                var magnitude = damageFsm.FsmVariables.FindFsmFloat("magnitudeMult");
                if (damage != null) damage.Value = lv2 ? 30 : 15;
                if (direction != null) direction.Value = dir > 0 ? 0f : 180f;
                if (magnitude != null) magnitude.Value = 1f;
            }
            hit.SetActive(true);

            CompanionFireball fireball = ball.AddComponent<CompanionFireball>();
            fireball.Launch(dir, FireballSpeed, FireballLife, 0.5f,
                            lv2 ? "Ball Lv2" : "Ball", "Fireball Wall Impact", hit);
        }

        // Crystal Heart (needs the Super Dash unlock in the save). Used to close a long gap to the player when
        // nothing is in the way, or to rush a faraway enemy, damaging whatever it flies through.
        private bool TryStartSuperDash(PlayerData pd, Vector2 pos, Vector2 hp)
        {
            if (!sdOk || !pd.hasSuperDash || !grounded || attacking || wallSliding || wallLocked || bouncing)
                return false;
            float now = Time.time;
            if (now < nextSdTime || now < nextSdRoll) return false;
            nextSdRoll = now + SdRollInterval;

            Bounds b = body.bounds;
            float dir, stopX;
            bool combat = TargetValid();
            if (combat)
            {
                Bounds tb = TargetBounds();
                float dx = tb.center.x - pos.x;
                float gapX = Mathf.Max(0f, Mathf.Abs(dx) - tb.extents.x);
                float gapY = Mathf.Max(0f, Mathf.Abs(tb.center.y - pos.y) - tb.extents.y);
                if (gapX < SdCombatMinGap || gapX > SdCombatMaxGap || gapY > 1.0f) return false;
                if (Random.value > SdCombatChance) return false;
                dir = dx >= 0f ? 1f : -1f;
                stopX = tb.center.x + dir * SdOvershoot;
            }
            else
            {
                float dx = hp.x - pos.x;
                if (!following || Mathf.Abs(dx) < SdCatchUpDistance || Mathf.Abs(hp.y - pos.y) > 1.5f) return false;
                dir = dx >= 0f ? 1f : -1f;
                stopX = hp.x - dir * 1.5f;
            }

            if (!SdPathClear(b, dir, Mathf.Abs(stopX - b.center.x))) return false;
            StartSuperDash(dir, stopX, combat);
            return true;
        }

        private bool SdPathClear(Bounds b, float dir, float distance)
        {
            float d = distance + b.extents.x;
            Vector2 v = new Vector2(dir, 0f);
            return !Physics2D.Raycast(new Vector2(b.center.x, b.center.y), v, d, TerrainMask)
                && !Physics2D.Raycast(new Vector2(b.center.x, b.min.y + 0.2f), v, d, TerrainMask)
                && !Physics2D.Raycast(new Vector2(b.center.x, b.max.y - 0.1f), v, d, TerrainMask);
        }

        private bool SdWallAhead(Bounds b, float reach)
        {
            Vector2 v = new Vector2(sdDir, 0f);
            return Physics2D.Raycast(new Vector2(b.center.x, b.center.y), v, reach, TerrainMask)
                || Physics2D.Raycast(new Vector2(b.center.x, b.min.y + 0.2f), v, reach, TerrainMask)
                || Physics2D.Raycast(new Vector2(b.center.x, b.max.y - 0.1f), v, reach, TerrainMask);
        }

        private void StartSuperDash(float dir, float stopX, bool combat)
        {
            CancelCurrentAttack();
            CancelArt();
            jumping = false;
            doubleJumping = false;
            bouncing = false;
            turnPending = false;

            sdDir = dir;
            sdStopX = stopX;
            sdCombat = combat;
            Face(dir > 0f);

            mode = Mode.SuperDash;
            sdPhase = SdPhase.Charge;
            sdPhaseStart = Time.time;
            sdPhaseEnd = Time.time + SdChargeTime;
            rb.velocity = new Vector2(0f, rb.velocity.y);
            StopFootsteps();

            anim.Play("SD Charge Ground");
            sdOriginX = body.bounds.center.x;
            sdNextCrystal = Time.time;
            sdCrystalScale = 0.5f;
            sdLeftDone = false;
            sdRightDone = false;
            sdChargeObj = SpawnFx(sdChargeTpl, "SD Fx Charge", false, 0f);
            PlaySdSource(sdChargeSrc, "hero_super_dash_charge");
        }

        private void StepSuperDash()
        {
            float now = Time.time;

            switch (sdPhase)
            {
                case SdPhase.Charge:
                    rb.velocity = new Vector2(0f, rb.velocity.y);
                    if (!grounded)
                    {
                        CancelSuperDash();
                        nextSdTime = now + 3f;
                    }
                    else if (now >= sdPhaseEnd)
                    {
                        ReleaseSuperDash();
                    }
                    else
                    {
                        GrowCrystals(now);
                    }
                    break;

                case SdPhase.Dash:
                {
                    sdSteps++;
                    Bounds b = body.bounds;
                    float reach = b.extents.x + SdSpeed * Time.fixedDeltaTime + 0.1f;
                    bool blocked = sdSteps > 3 && Mathf.Abs(rb.velocity.x) < 2f;
                    if (SdWallAhead(b, reach) || blocked)
                    {
                        BeginSdWall();
                        return;
                    }

                    bool passed = sdDir > 0f ? b.center.x >= sdStopX : b.center.x <= sdStopX;
                    if (passed || now - sdPhaseStart > SdMaxTime)
                    {
                        BeginSdBrake();
                        return;
                    }
                    rb.velocity = new Vector2(sdDir * SdSpeed, 0f);
                    break;
                }

                case SdPhase.Brake:
                    rb.velocity = new Vector2(rb.velocity.x * 0.9f, rb.velocity.y);
                    if (now >= sdPhaseEnd) EndSuperDash();
                    break;

                case SdPhase.Wall:
                    rb.velocity = new Vector2(0f, rb.velocity.y);
                    if (now >= sdPhaseEnd) EndSuperDash();
                    break;

                default:
                    EndSuperDash();
                    break;
            }
        }

        // Like the Knight's two crystal generators: every 0.09 s a crystal pops out of the floor on each side,
        // the generators moving outward at 4 units/s and each crystal a little bigger than the last.
        private void GrowCrystals(float now)
        {
            if (sdCrystalTpl == null || now < sdNextCrystal) return;
            sdNextCrystal = now + 0.09f;

            float travel = (now - sdPhaseStart) * 4f;
            float feetY = body.bounds.min.y;
            if (!sdLeftDone) sdLeftDone = !PlaceCrystal(sdOriginX - travel, feetY, 10f);
            if (!sdRightDone) sdRightDone = !PlaceCrystal(sdOriginX + travel, feetY, -10f);
            sdCrystalScale += 0.12f;
        }

        // Returns false when there is no floor at x (that side stops growing).
        private bool PlaceCrystal(float x, float feetY, float tilt)
        {
            RaycastHit2D hit = Physics2D.Raycast(new Vector2(x, feetY + 0.5f), Vector2.down, 1.5f, TerrainMask);
            if (hit.collider == null) return false;

            GameObject crystal = Instantiate(sdCrystalTpl);
            crystal.SetActive(true);
            crystal.transform.position = new Vector3(x, hit.point.y, transform.position.z);
            crystal.transform.rotation = Quaternion.Euler(0f, 0f, tilt);
            crystal.transform.localScale = new Vector3(sdCrystalScale, sdCrystalScale, 1f);

            tk2dSpriteAnimator crystalAnim = crystal.GetComponentInChildren<tk2dSpriteAnimator>();
            if (crystalAnim != null && crystalAnim.GetClipByName("SD Crys Grow") != null) crystalAnim.Play("SD Crys Grow");
            sdCrystals.Add(crystal);
            SkinTrack(crystal);
            return true;
        }

        // Hands a spawned effect to the skin component so it wears the companion's skin.
        private void SkinTrack(GameObject go)
        {
            if (skinComp == null) skinComp = GetComponent<CompanionSkin>();
            if (skinComp != null) skinComp.Track(go);
        }

        private void ClearCrystals(bool shrink)
        {
            foreach (GameObject crystal in sdCrystals)
            {
                if (crystal == null) continue;
                tk2dSpriteAnimator crystalAnim = crystal.GetComponentInChildren<tk2dSpriteAnimator>();
                if (shrink && crystalAnim != null && crystalAnim.GetClipByName("SD Crys Shrink") != null)
                {
                    crystalAnim.Play("SD Crys Shrink");
                    Destroy(crystal, 0.25f);
                }
                else
                {
                    Destroy(crystal);
                }
            }
            sdCrystals.Clear();
        }

        private void ReleaseSuperDash()
        {
            ClearCrystals(true);
            if (sdChargeObj != null) Destroy(sdChargeObj);
            sdChargeObj = null;
            if (sdChargeSrc != null) sdChargeSrc.Stop();

            PlaySpellSound("hero_super_dash_ready");
            PlaySpellSound("hero_super_dash_burst");
            PlaySpellSound(Random.value < 0.5f ? "crystal_break_1" : "crystal_break_2");

            SpawnFx(sdBlingTpl, "SD Fx Bling", false, 0.5f);
            SpawnFx(sdBurstTpl, "SD Fx Burst", true, 0.5f);
            SpawnShards(sdDir > 0f ? sdShardRightTpl : sdShardLeftTpl);
            sdTrailObj = SpawnFx(sdTrailTpl, "SD Trail", false, 0f);
            if (sdLoopSrc != null && sdLoopSrc.clip != null) sdLoopSrc.Play();

            sdPhase = SdPhase.Dash;
            sdPhaseStart = Time.time;
            sdSteps = 0;
            rb.gravityScale = 0f;
            rb.position = rb.position + new Vector2(0f, 0.01f);
            rb.velocity = new Vector2(sdDir * SdSpeed, 0f);
            anim.Play("SD Dash");
            SetSdDamage(true);
        }

        private void BeginSdWall()
        {
            sdPhase = SdPhase.Wall;
            sdPhaseEnd = Time.time + 0.5f;
            rb.velocity = new Vector2(0f, rb.velocity.y);
            rb.gravityScale = gravity;
            SetSdDamage(false);
            if (sdLoopSrc != null) sdLoopSrc.Stop();
            EndSdTrail();
            PlaySpellSound("hero_super_dash_impact_wall");
            anim.Play("SD Hit Wall");
        }

        private void BeginSdBrake()
        {
            sdPhase = SdPhase.Brake;
            sdPhaseEnd = Time.time + ClipSeconds("SD Air Brake", 0.5f);
            rb.gravityScale = gravity;
            SetSdDamage(false);
            if (sdLoopSrc != null) sdLoopSrc.Stop();
            EndSdTrail();
            PlaySpellSound("hero_super_dash_air_brake");
            anim.Play("SD Air Brake");
        }

        private void EndSuperDash()
        {
            StopSdEffects();
            sdPhase = SdPhase.None;
            mode = Mode.Normal;
            rb.gravityScale = gravity;
            nextSdTime = Time.time + (sdCombat ? SdCombatCooldown : SdCatchUpCooldown);
            if (grounded) anim.Play("Dash To Idle");
        }

        // Stops a Crystal Heart in progress (stagger during the charge, scene change, teleport).
        private void CancelSuperDash()
        {
            if (sdPhase == SdPhase.None && mode != Mode.SuperDash) return;
            StopSdEffects();
            ClearCrystals(true);
            if (sdChargeObj != null) Destroy(sdChargeObj);
            sdChargeObj = null;
            if (mode == Mode.SuperDash)
            {
                mode = Mode.Normal;
                rb.gravityScale = gravity;
            }
            sdPhase = SdPhase.None;
            nextSdTime = Mathf.Max(nextSdTime, Time.time + 3f);
        }

        private void StopSdEffects()
        {
            SetSdDamage(false);
            if (sdChargeSrc != null) sdChargeSrc.Stop();
            if (sdLoopSrc != null) sdLoopSrc.Stop();
            if (sdTrailObj != null) Destroy(sdTrailObj);
            sdTrailObj = null;
        }

        private void EndSdTrail()
        {
            if (sdTrailObj == null) return;
            tk2dSpriteAnimator trailAnim = sdTrailObj.GetComponent<tk2dSpriteAnimator>();
            if (trailAnim != null && trailAnim.GetClipByName("SD Trail End") != null) trailAnim.Play("SD Trail End");
            Destroy(sdTrailObj, 0.4f);
            sdTrailObj = null;
        }

        // The Knight's "SuperDash Damage" box: switched on only while flying.
        private void SetSdDamage(bool on)
        {
            if (sdDamage == null) return;
            GameObject go = sdDamage.gameObject;
            if (!on)
            {
                if (go.activeSelf) go.SetActive(false);
                return;
            }

            go.SetActive(false);
            PlayMakerFSM fsm = FSMUtility.LocateFSM(go, "damages_enemy");
            if (fsm != null)
            {
                var direction = fsm.FsmVariables.FindFsmFloat("direction");
                var damage = fsm.FsmVariables.FindFsmInt("damageDealt");
                if (direction != null) direction.Value = sdDir > 0f ? 0f : 180f;
                if (damage != null) damage.Value = SdDamage;
            }
            go.SetActive(true);
        }

        // Clones a Knight effect object onto the companion and plays one of its clips.
        private GameObject SpawnFx(GameObject template, string clipName, bool detach, float life)
        {
            if (template == null) return null;
            GameObject fx = Instantiate(template, transform);
            fx.SetActive(true);

            MeshRenderer mr = fx.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.enabled = true;
                try
                {
                    // The Knight's own FSM fades these in; make sure a leftover transparent colour does not hide them.
                    Material m = mr.material;
                    if (m != null && m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
                }
                catch
                {
                }
            }

            tk2dSpriteAnimator fxAnim = fx.GetComponent<tk2dSpriteAnimator>();
            if (fxAnim != null && fxAnim.GetClipByName(clipName) != null) fxAnim.Play(clipName);
            else CompanionModMain.Say("Crystal Heart effect clip missing: " + clipName);

            if (detach) fx.transform.SetParent(null, true);
            if (life > 0f) Destroy(fx, life);
            SkinTrack(fx);
            return fx;
        }

        // Crystal shards that burst from the floor at launch (the Knight's "SD Crystal Burst GL/GR" particles).
        private void SpawnShards(GameObject template)
        {
            if (template == null) return;
            GameObject go = Instantiate(template, transform);
            go.SetActive(true);
            // ParticleSystem lives in a Unity module this project does not reference, so call it by reflection.
            foreach (Component comp in go.GetComponentsInChildren<Component>(true))
            {
                if (comp == null || comp.GetType().Name != "ParticleSystem") continue;
                try
                {
                    MethodInfo clear = comp.GetType().GetMethod("Clear", System.Type.EmptyTypes);
                    MethodInfo play = comp.GetType().GetMethod("Play", System.Type.EmptyTypes);
                    if (clear != null) clear.Invoke(comp, null);
                    if (play != null) play.Invoke(comp, null);
                }
                catch (System.Exception e)
                {
                    CompanionModMain.Say("Could not play crystal shards: " + e.Message);
                }
            }
            go.transform.SetParent(null, true);
            Destroy(go, 3f);
            SkinTrack(go);
        }

        private void PlaySdSource(AudioSource src, string clipName)
        {
            AudioClip clip;
            if (src == null || !spellClips.TryGetValue(clipName, out clip)) return;
            src.clip = clip;
            src.Play();
        }

        // Pogo.
        private static bool IsSpike(GameObject go)
        {
            int hazard;
            if (FSMUtility.ContainsFSM(go, "damages_hero"))
            {
                hazard = FSMUtility.GetInt(FSMUtility.LocateFSM(go, "damages_hero"), "hazardType");
            }
            else
            {
                DamageHero dh = go.GetComponent<DamageHero>();
                if (dh == null) return false;
                hazard = dh.hazardType;
            }
            return hazard == 2;
        }

        // Spikes within a short drop below the feet: the companion starts a down slash to pogo off them.
        private bool SpikesBelow()
        {
            Bounds b = body.bounds;
            Vector2 center = new Vector2(b.center.x, b.min.y - PogoSpikeScan * 0.5f);
            int n = Physics2D.OverlapBoxNonAlloc(center, new Vector2(PogoWidth, PogoSpikeScan), 0f, PogoBuffer, PogoMask);
            for (int i = 0; i < n; i++)
            {
                Collider2D c = PogoBuffer[i];
                if (c != null && c.enabled && c.transform.root != transform && IsSpike(c.gameObject)) return true;
            }
            return false;
        }

        // While a down slash is out: bounce off the first valid surface under the feet (the same things the
        // Knight's NailSlash bounces on: enemies, spikes, bounce mushrooms), unless it is a NonBouncer.
        private void CheckPogo()
        {
            Bounds b = body.bounds;
            float top = b.min.y + PogoTopOffset;
            float bottom = b.min.y - PogoReach;
            Vector2 center = new Vector2(b.center.x, (top + bottom) * 0.5f);
            int n = Physics2D.OverlapBoxNonAlloc(center, new Vector2(PogoWidth, top - bottom), 0f, PogoBuffer, PogoMask);

            for (int i = 0; i < n; i++)
            {
                Collider2D c = PogoBuffer[i];
                if (c == null || !c.enabled || c.transform.root == transform) continue;

                GameObject go = c.gameObject;
                NonBouncer nonBouncer = go.GetComponent<NonBouncer>();
                if (nonBouncer != null && nonBouncer.active) continue;

                float velocity;
                bool spike = false;
                if (go.GetComponent<BounceShroom>() != null)
                    velocity = shroomVelocity;
                else if ((go.layer == EnemyLayer && c.GetComponentInParent<HealthManager>() != null) ||
                         go.GetComponent<BigBouncer>() != null)
                    velocity = bounceVelocity;
                else if (IsSpike(go))
                {
                    spike = true;
                    velocity = bounceVelocity;
                }
                else
                    continue;

                if (spike) SpawnTink(go, c);
                DoBounce(velocity);
                return;
            }
        }

        // The spark and tink sound when a nail hits spikes. The spike carries a TinkEffect whose "blockEffect"
        // prefab is that spark; its layer never touches the companion's slashes, so it is spawned by hand.
        private void SpawnTink(GameObject spike, Collider2D col)
        {
            GameObject effect = null;
            foreach (MonoBehaviour mb in spike.GetComponentsInParent<MonoBehaviour>())
            {
                if (mb == null || mb.GetType().Name != "TinkEffect") continue;
                FieldInfo field = mb.GetType().GetField("blockEffect",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (field != null) effect = field.GetValue(mb) as GameObject;
                if (effect != null) break;
            }

            if (effect != null) tinkEffectCache = effect;
            else effect = tinkEffectCache;

            if (effect == null)
            {
                if (!tinkWarned)
                {
                    tinkWarned = true;
                    CompanionModMain.Say("No spike hit effect (TinkEffect.blockEffect) found on " + spike.name + ".");
                }
                return;
            }

            Bounds b = body.bounds;
            Vector2 p = col.ClosestPoint(new Vector2(b.center.x, b.min.y));
            GameObject fx = Instantiate(effect, new Vector3(p.x, p.y, transform.position.z), Quaternion.identity);
            fx.SetActive(true);
            Destroy(fx, 1.5f);
        }

        // True when the companion has stayed far from the player (or on a very different height) for LostTime
        // without getting closer: it teleports instead of standing around. Skipped while it has an enemy.
        private bool CheckLost(Vector2 pos, Vector2 hp, float dt)
        {
            float dist = Vector2.Distance(pos, hp);
            bool far = dist > LostDistance || Mathf.Abs(hp.y - pos.y) > LostHeight;
            if (target != null || !far)
            {
                lostActive = false;
                lostTimer = 0f;
                return false;
            }

            if (!lostActive)
            {
                lostActive = true;
                lostBest = dist;
                lostTimer = 0f;
                return false;
            }

            if (dist < lostBest - 1.5f)
            {
                lostBest = dist;
                lostTimer = 0f;
                return false;
            }

            lostTimer += dt;
            if (lostTimer < LostTime) return false;

            lostActive = false;
            lostTimer = 0f;
            Teleport();
            return true;
        }

        private void DoBounce(float velocity)
        {
            pogoDone = true;
            doubleJumped = false;
            airDashed = false;
            jumping = false;
            doubleJumping = false;
            ResetWallState();

            bouncing = true;
            bounceSpeed = velocity;
            bounceEnd = Time.time + bounceTime;
            grounded = false;
            lastJumpTime = Time.time;
            rb.velocity = new Vector2(rb.velocity.x, velocity);
        }

        // Abilities.
        private bool TryAbilities(PlayerData pd, float dir, float goalX, float goalY, bool hasTarget)
        {
            if (wallSliding || wallLocked) return false;

            Bounds b = body.bounds;
            float toGoal = goalX - b.center.x;
            bool pitBelow = !Physics2D.Raycast(new Vector2(b.center.x, b.min.y), Vector2.down, 3.0f, TerrainMask);

            // Prefer clinging to a nearby slidable wall over spending the double jump.
            bool wallToCling = pd.hasWalljump && dir != 0f && TouchingWall(dir > 0f ? 1 : -1);

            // Double jump to reach an elevated goal or recover over a pit.
            if (!grounded && pd.hasDoubleJump && !doubleJumped && !doubleJumping && !jumping && !attacking
                && !bouncing && !wallToCling && rb.velocity.y < 1f && Time.time - lastJumpTime > 0.15f)
            {
                bool goalAbove = goalY > b.center.y + 1.2f && Mathf.Abs(toGoal) < 6f;
                bool pitSave = pitBelow && goalY > b.min.y - 1.0f;
                if (goalAbove || pitSave) StartDoubleJump();
            }

            // Dash to close a gap, catch up, or cross a pit.
            if (dir != 0f && !attacking && pd.hasDash && Time.time >= nextDashTime && (grounded || !airDashed))
            {
                bool far = Mathf.Abs(toGoal) > (hasTarget ? DashInGap : CatchUpDistance);
                bool airGap = !grounded && rb.velocity.y < 0f && pitBelow && Mathf.Abs(toGoal) > 3f;
                if ((far || airGap) && DashPathClear(b, dir))
                {
                    bool withDashSlash = hasTarget && far && pd.hasUpwardSlash && dashSlashObj != null
                                         && Time.time >= nextArtTime;
                    StartDash(dir, pd.hasShadowDash && Time.time >= nextShadowTime, withDashSlash);
                    return true;
                }
            }
            return false;
        }

        private bool DashPathClear(Bounds b, float dir)
        {
            float dist = dashSpeed * dashTime + b.extents.x;
            Vector2 d = new Vector2(dir, 0f);
            return !Physics2D.Raycast(new Vector2(b.center.x, b.center.y), d, dist, TerrainMask)
                && !Physics2D.Raycast(new Vector2(b.center.x, b.min.y + 0.2f), d, dist, TerrainMask);
        }

        private void StartDash(float dirSign, bool shadow, bool withDashSlash)
        {
            CancelCurrentAttack();
            CancelArt();
            jumping = false;
            doubleJumping = false;

            bouncing = false;
            dashDir = dirSign;
            dashShadow = shadow;
            pendingDashSlash = withDashSlash;
            dashSteps = 0;
            dashEnd = Time.time + dashTime;
            nextDashTime = Time.time + dashCooldown;
            if (shadow) nextShadowTime = Time.time + shadowCooldown;
            if (!grounded) airDashed = true;

            Face(dirSign > 0f);
            turnPending = false;
            mode = Mode.Dashing;
            rb.gravityScale = 0f;
            rb.velocity = new Vector2(dashDir * dashSpeed, 0f);

            StopFootsteps();
            if (sDash != null) sDash.Play();
            if (shadow)
            {
                PlayOnce(shadowDashClip);
                anim.Play("Shadow Dash");
            }
            else
            {
                anim.Play("Dash");
            }
        }

        private void EndDash()
        {
            mode = Mode.Normal;
            rb.gravityScale = gravity;

            if (pendingDashSlash)
            {
                pendingDashSlash = false;
                if (TargetValid())
                {
                    Bounds targetBounds = TargetBounds();
                    float dx = targetBounds.center.x - body.bounds.center.x;
                    float gapX = Mathf.Max(0f, Mathf.Abs(dx) - targetBounds.extents.x);
                    if (gapX < DashSlashReachX)
                    {
                        StartDashSlash(dx);
                        return;
                    }
                }
            }

            if (grounded) anim.Play("Dash To Idle");
        }

        private void StartDoubleJump()
        {
            doubleJumped = true;
            doubleJumping = true;
            doubleJumpStepCount = 0;
            jumping = false;
            PlayOnce(doubleJumpClip);
            anim.Play("Double Jump");
        }

        private void PlayOnce(AudioClip clip)
        {
            if (clip != null && rootAudio != null) rootAudio.PlayOneShot(clip, 1f);
        }

        // Wall cling and wall jump.
        private bool TouchingWall(int side)
        {
            bool slidable;
            return TouchingWall(side, out slidable) && slidable;
        }

        private bool TouchingWall(int side, out bool slidable)
        {
            Bounds b = body.bounds;
            float x = side > 0 ? b.max.x : b.min.x;
            Vector2 d = new Vector2(side, 0f);
            bool touching = false;
            slidable = true;
            CheckWallRay(new Vector2(x, b.center.y), d, ref touching, ref slidable);
            CheckWallRay(new Vector2(x, b.min.y + 0.1f), d, ref touching, ref slidable);
            return touching;
        }

        private static void CheckWallRay(Vector2 origin, Vector2 d, ref bool touching, ref bool slidable)
        {
            RaycastHit2D hit = Physics2D.Raycast(origin, d, 0.1f, WallMask);
            if (hit.collider == null || hit.collider.isTrigger) return;
            touching = true;
            if (hit.collider.GetComponent<NonSlider>() != null) slidable = false;
        }

        // Returns true while clinging (velocity has already been set for this step).
        private bool UpdateWallSlide(PlayerData pd, float dir, float goalY, Vector2 pos)
        {
            if (!pd.hasWalljump)
            {
                if (wallSliding) EndWallSlide();
                return false;
            }

            if (wallSliding)
            {
                wallUnstick = (dir != 0f && (int)Mathf.Sign(dir) != wallSide) ? wallUnstick + 1 : 0;

                bool leave = grounded
                             || !TouchingWall(wallSide)
                             || wallUnstick >= wallSticky
                             || goalY < pos.y - 0.6f
                             || Time.time - wallSlideStart > MaxWallSlideTime;
                if (leave)
                {
                    EndWallSlide();
                    return false;
                }

                if (goalY > pos.y + 0.8f && Time.time - wallSlideStart > 0.08f)
                {
                    DoWallJump();
                    return true;
                }

                rb.velocity = new Vector2(0f, Mathf.Max(rb.velocity.y, wallSlideFloor));
                return true;
            }

            if (!grounded && dir != 0f && rb.velocity.y < 0f && !jumping && !doubleJumping && !attacking)
            {
                int side = dir > 0f ? 1 : -1;
                bool slidable;
                if (TouchingWall(side, out slidable) && slidable)
                {
                    StartWallSlide(side);
                    return true;
                }
            }
            return false;
        }

        private void StartWallSlide(int side)
        {
            wallSliding = true;
            wallSide = side;
            wallSlideStart = Time.time;
            wallUnstick = 0;
            airDashed = false;
            doubleJumped = false;
            jumping = false;
            doubleJumping = false;
            Face(side > 0);
            turnPending = false;
            rb.velocity = new Vector2(0f, Mathf.Max(rb.velocity.y, wallSlideFloor));
            StopFootsteps();
            if (sWallslide != null) sWallslide.Play();
            anim.Play("Wall Slide");
        }

        private void EndWallSlide()
        {
            wallSliding = false;
            wallUnstick = 0;
            if (sWallslide != null && sWallslide.isPlaying) sWallslide.Stop();
        }

        private void DoWallJump()
        {
            wallJumpDir = -wallSide;
            EndWallSlide();
            Face(wallJumpDir > 0);

            airDashed = false;
            doubleJumped = false;
            currentWalljumpSpeed = wjKickoff;
            walljumpSpeedDecel = wallLockLong > 0 ? (wjKickoff - runSpeed) / wallLockLong : 0f;
            wallLocked = true;
            wallLockSteps = 0;

            jumping = true;
            jumpStepCount = 0;
            lastJumpTime = Time.time;
            grounded = false;

            rb.velocity = new Vector2(wallJumpDir * currentWalljumpSpeed, jumpSpeed);
            if (sWalljump != null) sWalljump.Play();
            anim.Play("Walljump");
        }

        private void ResetWallState()
        {
            EndWallSlide();
            wallLocked = false;
            wallLockSteps = 0;
        }

        // Grounding and normal jump.
        private void UpdateGrounded()
        {
            wasGrounded = grounded;
            Bounds b = body.bounds;
            Vector2 origin = new Vector2(b.center.x, b.min.y + 0.03f);
            Vector2 size = new Vector2(b.size.x * 0.8f, 0.06f);
            RaycastHit2D hit = Physics2D.BoxCast(origin, size, 0f, Vector2.down, 0.1f, TerrainMask);
            grounded = hit.collider != null && rb.velocity.y <= 0.5f && Time.time - lastJumpTime > 0.12f;
            if (grounded && !wasGrounded) OnLanded();
        }

        private void OnLanded()
        {
            jumping = false;
            doubleJumping = false;
            doubleJumped = false;
            airDashed = false;
            bouncing = false;
            ResetWallState();
            if (sLanding != null) sLanding.Play();
            if (!attacking && mode == Mode.Normal) anim.Play("Land");
        }

        private void StartJump()
        {
            if (!grounded || jumping) return;
            jumping = true;
            jumpStepCount = 0;
            lastJumpTime = Time.time;
            grounded = false;
            if (sJump != null)
            {
                sJump.pitch = Random.Range(0.9f, 1.1f);
                sJump.Play();
            }
        }

        // Targeting.
        // Ordinary enemies are picked near the player. A boss (a HealthManager with a lot of health) anywhere in
        // the scene takes priority, and then the companion fights it on its own instead of following the player.
        private void ChooseTarget(Vector2 pos, Vector2 hp)
        {
            if (target != null)
            {
                bool valid = TargetValid() && (bossMode || Vector2.Distance(TargetBounds().center, hp) <= AggroRadius + 3f);
                if (valid)
                {
                    if (bossMode)
                    {
                        // Pick up another collider of the boss when the current one has been switched off.
                        if (!target.enabled && Time.time >= nextScan)
                        {
                            nextScan = Time.time + 0.4f;
                            Collider2D replacement = BestCollider(targetHm, true);
                            if (replacement != null) target = replacement;
                        }
                        return;
                    }

                    // Keep the current target, but look for a boss now and then.
                    if (Time.time < nextScan) return;
                }
                else
                {
                    target = null;
                    targetHm = null;
                    bossMode = false;
                }
            }

            if (target == null)
            {
                targetHm = null;
                bossMode = false;
            }

            if (Time.time < nextScan) return;
            nextScan = Time.time + 0.4f;
            ScanTargets(pos, hp);
        }

        private void ScanTargets(Vector2 pos, Vector2 hp)
        {
            HealthManager[] all = FindObjectsOfType<HealthManager>();
            Collider2D bestBoss = null, bestNormal = null;
            HealthManager bossHm = null, normalHm = null;
            float bossDist = float.MaxValue, normalDist = float.MaxValue;

            foreach (HealthManager hm in all)
            {
                if (hm == null || hm.isDead || !hm.gameObject.activeInHierarchy) continue;

                bool boss = hm.hp >= BossHealth;
                Collider2D c = BestCollider(hm, boss);
                if (c == null)
                {
                    LogUnusable(hm, "no usable collider", hp);
                    continue;
                }

                Vector2 center = c.enabled ? (Vector2)c.bounds.center : (Vector2)hm.transform.position;
                float dist = Vector2.Distance(center, pos);
                if (boss)
                {
                    if (dist > BossRange) continue;
                    if (dist < bossDist)
                    {
                        bossDist = dist;
                        bestBoss = c;
                        bossHm = hm;
                    }
                }
                else
                {
                    if (c == ignored && Time.time < ignoreUntil) continue;
                    if (Vector2.Distance(center, hp) > AggroRadius || dist > ChaseLeash) continue;
                    if (dist < normalDist)
                    {
                        normalDist = dist;
                        bestNormal = c;
                        normalHm = hm;
                    }
                }
            }

            if (bestBoss != null) SetTarget(bestBoss, bossHm, true);
            else if (target == null && bestNormal != null) SetTarget(bestNormal, normalHm, false);
        }

        // The collider the nail would hit: Enemies layer and solid first. Triggers only count for bosses, since
        // flying bosses often have trigger-only bodies.
        private static Collider2D BestCollider(HealthManager hm, bool allowTrigger)
        {
            // Look at the whole object tree: many bosses keep the collider the nail hits on a child object.
            hm.GetComponentsInChildren<Collider2D>(true, ColliderBuffer);

            Collider2D best = null;
            int bestScore = -1;
            foreach (Collider2D c in ColliderBuffer)
            {
                if (c == null) continue;
                // Bosses may be targeted through a switched-off collider (they toggle them between attacks).
                if (!c.enabled && !allowTrigger) continue;
                if (c.isTrigger && !allowTrigger) continue;
                int score = (c.enabled ? 8 : 0) + (c.gameObject.layer == EnemyLayer ? 4 : 0) + (c.isTrigger ? 0 : 2) +
                            (c.gameObject == hm.gameObject ? 1 : 0);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = c;
                }
            }
            return best;
        }

        private void SetTarget(Collider2D c, HealthManager hm, bool boss)
        {
            bool changed = target != c;
            target = c;
            targetHm = hm;
            bossMode = boss;
            if (changed)
                CompanionModMain.Say("Companion target: " + hm.name + " (layer " + c.gameObject.layer + ", hp " + hm.hp +
                                     (boss ? ", BOSS" : "") + (c.isTrigger ? ", trigger collider" : "") + ")");
        }

        private void LogUnusable(HealthManager hm, string why, Vector2 hp)
        {
            if (hm.hp < BossHealth || Vector2.Distance(hm.transform.position, hp) > 40f) return;
            if (loggedUnusable.Add(hm.GetInstanceID()))
                CompanionModMain.Say("Companion cannot target " + hm.name + " (hp " + hm.hp + "): " + why + ".");
        }

        // Attacking.
        private void StartAttack(AttackKind kind)
        {
            NailSlash s;
            string clip;
            float direction;

            if (kind == AttackKind.Up)
            {
                s = upSlash; clip = "UpSlash"; direction = 90f;
            }
            else if (kind == AttackKind.Down)
            {
                s = downSlash; clip = "DownSlash"; direction = 270f;
            }
            else
            {
                if (Time.time - lastAttackTime > altReset) altAttack = false;
                s = altAttack ? altSlash : slash;
                clip = altAttack ? "SlashAlt" : "Slash";
                altAttack = !altAttack;
                direction = facingRight ? 0f : 180f;
            }

            lastAttackTime = Time.time;
            attackStart = Time.time;
            pogoDone = false;
            attacking = true;
            attackEnd = Time.time + attackDuration;
            nextAttackTime = Time.time + attackCooldown;
            turnPending = false;
            currentSlash = s;

            PlayMakerFSM fsm = FSMUtility.LocateFSM(s.gameObject, "damages_enemy");
            if (fsm != null)
            {
                var directionVariable = fsm.FsmVariables.FindFsmFloat("direction");
                var damageVariable = fsm.FsmVariables.FindFsmInt("damageDealt");
                if (directionVariable != null) directionVariable.Value = direction;
                if (damageVariable != null) damageVariable.Value = PlayerData.instance.nailDamage;
            }

            s.StartSlash();
            if (SlashAngleField != null) SlashAngleField.SetValue(s, 45f);
            anim.Play(clip);
        }

        private void CancelCurrentAttack()
        {
            if (attacking && currentSlash != null) currentSlash.CancelAttack();
            attacking = false;
        }

        // Stagger.
        public void Stagger(bool attackerOnRight)
        {
            if (waitingForHero || Time.time < invulUntil) return;
            if (mode == Mode.Dashing)
            {
                if (dashShadow) return;
            }
            else if (mode == Mode.Spell)
            {
                // Like the Knight, the dive cannot be interrupted.
                if (spellKind == SpellKind.Quake) return;
            }
            else if (mode == Mode.SuperDash)
            {
                // Only the charge can be interrupted. Once the companion is flying it plows through enemies.
                if (sdPhase != SdPhase.Charge) return;
            }
            else if (mode != Mode.Normal && mode != Mode.Art)
            {
                return;
            }

            CancelCurrentAttack();
            CancelArt();
            CancelSpell(false);
            CancelSuperDash();
            bouncing = false;
            pendingDashSlash = false;
            jumping = false;
            doubleJumping = false;
            ResetWallState();
            Face(attackerOnRight);

            recoilVector = attackerOnRight
                ? new Vector2(-recoilVelocity, recoilVelocity * 0.5f)
                : new Vector2(recoilVelocity, recoilVelocity * 0.5f);

            mode = Mode.Frozen;
            modeTimer = freezeTime;
            rb.velocity = Vector2.zero;
            rb.gravityScale = 0f;
            invulUntil = Time.time + freezeTime + invulTime;

            if (sTakeHit != null) sTakeHit.Play();
            anim.Play("Stun");
        }

        // Visuals.
        private void Face(bool right)
        {
            if (right != facingRight) turnPending = true;
            facingRight = right;
            Vector3 s = transform.localScale;
            s.x = right ? -1f : 1f;
            transform.localScale = s;
        }

        private void UpdateAnimation()
        {
            if (mode == Mode.Frozen) { PlayClip("Stun"); StopFootsteps(); return; }
            if (mode == Mode.Recoiling) { PlayClip("Recoil"); StopFootsteps(); return; }
            if (mode == Mode.Dashing) { StopFootsteps(); return; }
            if (mode == Mode.Art) { StopFootsteps(); return; }
            if (mode == Mode.Spell) { StopFootsteps(); return; }
            if (mode == Mode.SuperDash) { StopFootsteps(); return; }
            if (wallSliding) { PlayClip("Wall Slide"); StopFootsteps(); return; }
            if (attacking) { StopFootsteps(); return; }

            if (!grounded)
            {
                StopFootsteps();
                if (!anim.IsPlaying("Airborne") && !anim.IsPlaying("Double Jump") && !anim.IsPlaying("Dash To Idle"))
                    anim.PlayFromFrame("Airborne", rb.velocity.y > 0f ? 0 : 5);
                return;
            }

            if (Mathf.Abs(rb.velocity.x) > 0.5f)
            {
                if (turnPending)
                {
                    anim.Play("Turn");
                    turnPending = false;
                }
                else
                {
                    string moveClip = IsWalkZone() ? "Walk" : "Run";
                    if (!anim.IsPlaying("Turn") && !anim.IsPlaying(moveClip)) anim.Play(moveClip);
                }

                AudioSource steps = IsWalkZone() && sFootstepsWalk != null ? sFootstepsWalk : sFootsteps;
                if (steps != null && !steps.isPlaying && (sLanding == null || !sLanding.isPlaying))
                    steps.Play();
            }
            else
            {
                turnPending = false;
                StopFootsteps();
                if (anim.IsPlaying("Run")) anim.Play("Run To Idle");
                else if (!anim.IsPlaying("Idle") && !anim.IsPlaying("Land") &&
                         !anim.IsPlaying("Run To Idle") && !anim.IsPlaying("Dash To Idle"))
                    anim.Play("Idle");
            }
        }

        private void OnAnimCompleted(tk2dSpriteAnimator a, tk2dSpriteAnimationClip clip)
        {
            if (mode != Mode.Normal || attacking) return;
            if (clip.name == "Land" || clip.name == "Run To Idle" || clip.name == "Dash To Idle")
                anim.Play("Idle");
            else if ((clip.name == "Double Jump" || clip.name == "Walljump") && !grounded && !wallSliding)
                anim.PlayFromFrame("Airborne", 3);
        }

        private void PlayClip(string clipName)
        {
            if (!anim.IsPlaying(clipName)) anim.Play(clipName);
        }

        private void StopFootsteps()
        {
            if (sFootsteps != null && sFootsteps.isPlaying) sFootsteps.Stop();
            if (sFootstepsWalk != null && sFootstepsWalk.isPlaying) sFootstepsWalk.Stop();
        }

        private void UpdateBlink()
        {
            if (mode == Mode.Frozen) { meshRenderer.enabled = true; return; }
            bool invulnerable = Time.time < invulUntil;
            meshRenderer.enabled = !invulnerable || ((int)(Time.time / 0.07f) % 2 == 0);
        }
    }
}
