using System.Collections.Generic;
using System.Reflection;
using HutongGames.PlayMaker;
using UnityEngine;

namespace CompanionMod
{
    public partial class CompanionController : MonoBehaviour
    {
        private enum Mode { Normal, Frozen, Recoiling, Dashing, Art, Spell, SuperDash, Heal, Parry, Barb }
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
        // How far enemies are noticed: see AggroX and ChaseX in CompanionSafety.cs.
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
        private const float SdCopyWindow = 4f;       // a companion copies the player's Crystal Heart within this many seconds
        private const float SdCatchUpCooldown = 5f;
        private const float SdOvershoot = 2.5f;

        // Pogo. The bounce box reaches from just above the feet to about 1.2 units below them.
        private const int PogoMask = (1 << 11) | (1 << 17) | (1 << 19);
        private const float PogoWidth = 1.4f;
        private const float PogoTopOffset = 0.25f;
        private const float PogoReach = 1.2f;
        private const float PogoSpikeScan = 2.2f;

        // Bosses are fought on their own, anywhere within BossRange. Something counts as a boss when the most health it
        // has ever shown is at least BossHealth, or (with at least BossMinHealth) when it is in a Godhome arena, has a
        // boss name or stands in a boss room. The highest health seen is remembered, so a boss that has been worn down
        // below the limit is still a boss.
        private const int BossHealth = 150;
        private const int BossMinHealth = 60;
        private const float BossRange = 45f;
        private static readonly string[] BossNames =
        {
            "boss", "false knight", "mantis lord", "mage lord", "soul master", "soul warrior", "soul tyrant", "hornet",
            "mawlek", "dung defender", "fluke mother", "flukemarm", "hive knight", "vengefly king", "giant fly",
            "gruz mother", "big fly", "broken vessel", "lost kin", "infected knight", "watcher knight", "black knight",
            "nosk", "collector", "uumuu", "traitor lord", "grimm", "nightmare king", "radiance", "hollow knight",
            "white defender", "grey prince", "zote", "oblobble", "gorb", "elder hu", "marmu", "galien", "markoth",
            "xero", "no eyes", "crystal guardian", "enraged guardian", "lancer", "sisters", "pure vessel",
            "paintmaster", "sheo", "god tamer", "mega moss", "mega jellyfish", "giant buzzer", "mantis petra"
        };
        private static readonly Dictionary<int, int> seenMaxHp = new Dictionary<int, int>();
        private static readonly HashSet<int> loggedClass = new HashSet<int>();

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
        private const float CrystalStopShort = 4f;   // a Crystal Heart route stops this far before the landing

        // Party: followers stand a little further back each, and copy the player's own route (PlayerTrail).
        private const float RankSpacing = 1.4f;
        private const float TrailAttachScore = 4.5f;
        private const int TrailRunAhead = 20;
        private const float TrailStall = 4f;
        private const float TrailGiveUpPause = 3f;
        private const float TrailMaxAge = 20f;   // moves older than this (seconds) are not copied

        private const int TerrainMask = (1 << 8) | (1 << 25);
        private const int WallMask = 1 << 8;
        private const int EnemyLayer = 11;

        private static readonly FieldInfo SlashAngleField =
            typeof(NailSlash).GetField("slashAngle", BindingFlags.NonPublic | BindingFlags.Instance);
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
        private int sdSeen = -1;          // how many of the player's Crystal Heart dashes this companion has noticed
        private bool sdCopyPending;       // the player flew and this companion has not copied it yet
        private bool sdCopy;              // the dash in progress copies the player's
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

        // Trail following state.
        private bool trailActive;
        private int trailSeq, trailEpoch = -1, trailLastSeq = -1;
        private int trailDone;   // everything on the trail up to this point is used up for this companion
        private float trailAdvanceTime, trailBest, trailBlockedUntil, trailLogTime = -10f;

        // Jump length. The step count of the jump in progress, and a count to use for the next jump (0 = normal).
        private int jumpStepLimit, pendingJumpSteps;

        // Which party slot this companion fills (0 to 3).
        public int Slot;

        private int Rank
        {
            get { return CompanionModMain.RankOf(this); }
        }

        // The enemy this companion is fighting (other companions pick someone else when they can).
        internal HealthManager TargetEnemy
        {
            get { return targetHm; }
        }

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
            rb.bodyType = RigidbodyType2D.Dynamic;
            body = GetComponent<BoxCollider2D>();
            anim = GetComponent<tk2dSpriteAnimator>();
            KnightClipDump.Write(anim);   // knight-clips.txt, once
            meshRenderer = GetComponent<MeshRenderer>();
            rootAudio = GetComponent<AudioSource>();
            attacksRoot = transform.Find("Attacks");
            if (IsHornet)
            {
                try
                {
                    SetupHornet();   // swaps anim and meshRenderer over to her
                }
                catch (System.Exception e)
                {
                    CompanionModMain.Say("Hornet setup failed, using the Knight's look: " + e);
                    IsHornet = false;
                    if (hornetVisual != null) Destroy(hornetVisual);
                    GetComponent<MeshRenderer>().enabled = true;
                    GetComponent<tk2dSpriteAnimator>().enabled = true;
                    anim = GetComponent<tk2dSpriteAnimator>();
                    meshRenderer = GetComponent<MeshRenderer>();
                }
            }

            if (IsRegret)
            {
                try
                {
                    SetupRegret();   // hides the Knight's picture and draws Regret's frames instead
                }
                catch (System.Exception e)
                {
                    CompanionModMain.Say("Regret setup failed, using the Knight's look: " + e);
                    IsRegret = false;
                    if (regretVisual != null) Destroy(regretVisual);
                    regretSr = null;
                    if (meshRenderer != null) meshRenderer.forceRenderingOff = false;
                }
            }

            try
            {
                SetupKnightFx();   // heal and double jump particles
            }
            catch (System.Exception e)
            {
                CompanionModMain.Say("Companion " + (Slot + 1) + " particles failed: " + e.Message);
            }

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
            jumpStepLimit = jumpSteps;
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
            if (IsHornet) ApplyHornetStats();
            if (IsRegret) ApplyRegretBody();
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
            float speed = BaseRunSpeed(pd);
            return IsHornet ? speed * HornetSpeed : (IsRegret && RegretInFight() ? speed * RegretFightSpeed : speed);   // Regret is only faster in a fight
        }

        private float BaseRunSpeed(PlayerData pd)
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
                if (FindClip(clipName) == null)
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
            CompanionModMain.Party.Remove(this);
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

            UpdateBench();

            GameManager gm = GameManager.instance;
            if (gm != null)
            {
                if (gm.sceneName != lastScene)
                {
                    lastScene = gm.sceneName;
                    EnterWaiting();
                }

                bool ok = gm.IsGameplayScene() && !hero.cState.transitioning;
                if (!ok)
                {
                    settleStart = -1f;
                    EnterWaiting();
                }
                else
                {
                    if (settleStart < 0f) settleStart = Time.time;
                    // 1.3.1: companions come out when the player is standing (not while he is still dropping into the room).
                    if (waitingForHero && !dead && (hero.acceptingInput || PlayerPose() != null) && gm.gameState == GlobalEnums.GameState.PLAYING &&
                        HeroSettled())
                        LeaveWaiting();
                }
            }

            if (waitingForHero) return;
            if (dead)
            {
                meshRenderer.enabled = true;   // the death animation plays (see StepDeath)
                return;
            }
            TrackResting();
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
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.simulated = true;
            meshRenderer.enabled = true;
            waitingForHero = false;
            PlayAnim("Idle");
            LogRelease();
        }

        // The teleport key: put this companion next to the player. Skipped when it is dead or not in the world.
        internal bool BringToPlayer()
        {
            if (dead || waitingForHero || hero == null) return false;
            CancelHeal();
            CancelCurrentAttack();
            EndParry();
            retreating = false;
            retreatArrived = false;
            Teleport();
            return true;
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
            trailActive = false;
            pendingJumpSteps = 0;
            if (CompanionModMain.Trail != null) trailDone = CompanionModMain.Trail.Latest;
            Vector3 hp = hero.transform.position;
            float side = hero.cState.facingRight ? -1f : 1f;

            // Behind the player, a little further for each companion in the party, but not through a wall.
            float away = 1.2f + Rank * 1.1f;
            RaycastHit2D wall = Physics2D.Raycast(new Vector2(hp.x, hp.y), new Vector2(side, 0f), away + 0.5f, TerrainMask);
            if (wall.collider != null) away = Mathf.Max(0.2f, wall.distance - 0.6f);
            Vector3 p = SafeSpot(hp, side, away);   // 1.3.1: needs ground under it, else nearer the player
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
            fallSince = -1f;
        }

        // Physics step.
        private void FixedUpdate()
        {
            if (waitingForHero || hero == null) return;
            GameManager gm = GameManager.instance;
            if (gm == null) return;
            if (gm.gameState != GlobalEnums.GameState.PLAYING)
            {
                // 1.3.1: the body still falls and lands while the game is entering a room or in a cutscene, so the
                // ground check goes on, or the pose would stay at whatever it was before.
                if (!dead) UpdateGrounded();
                return;
            }

            float dt = Time.fixedDeltaTime;
            PlayerData pd = PlayerData.instance;
            UpdateGrounded();
            TrackFloat();
            Vector2 pos = body.bounds.center;
            Vector2 hp = hero.transform.position;

            if (dead)
            {
                StepDeath();
                return;
            }

            if (TrackFall(hp)) return;   // 1.3.1: falling for far too long

            if (Vector2.Distance(pos, hp) > (bossMode ? TeleportDistance * 2f : TeleportDistance) * (retreating ? 1.6f : 1f) || pos.y < hp.y - 20f)
            {
                if (pos.y < hp.y - 20f && Time.time >= nextRescueTime)
                {
                    nextRescueTime = Time.time + 1f;
                    CompanionModMain.Say("Companion " + (Slot + 1) + " is " + (hp.y - pos.y).ToString("0") + " units below the player and is brought back: companion at " +
                                         pos + ", player at " + hp + ".");
                }
                Teleport();
                return;
            }

            // Fell with nothing to land on (the arena's platforms went away, or it stepped off): back to the player.
            if (NeedsRescue(pos, hp))
            {
                nextRescueTime = Time.time + 1f;
                CompanionModMain.Say("Companion " + (Slot + 1) + " fell out of reach and is brought back.");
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
                    modeTimer = IsRegret ? recoilDuration * RegretStunRecoil : recoilDuration;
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

            if (mode == Mode.Heal)
            {
                StepHeal();
                return;
            }

            if (mode == Mode.Parry)
            {
                StepParry();
                return;
            }

            if (mode == Mode.Barb)
            {
                StepBarb();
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

            // Mortal companions dodge enemy attacks and heal when it is safe.
            if (TryRiposte()) return;
            if (TryParry(pos)) return;
            if (TryDodge(pd, pos)) return;
            bool retreat = UpdateRetreat(pos, hp);
            if (TryHeal(pd, pos, hp)) return;

            if (retreat)
            {
                // Running from the fight to heal: no target, no route to the player.
                target = null;
                targetHm = null;
                navPath = null;
                navActive = false;
                trailActive = false;
            }
            else
            {
                ChooseTarget(pos, hp);
            }
            if (target != null)
            {
                navPath = null;
                navActive = false;
                trailActive = false;
            }
            if (!retreat && navPath == null && !trailActive && CheckLost(pos, hp, dt)) return;
            float goalX = target != null ? TargetBounds().center.x : hp.x;
            float goalY = target != null ? TargetBounds().center.y : hp.y;

            float dir = 0f;
            if (retreat)
            {
                dir = retreatDir;
                goalX = pos.x + retreatDir * 8f;
                goalY = pos.y;
            }
            else if (target != null)
            {
                Bounds tb = TargetBounds();
                float dx = tb.center.x - pos.x;
                float gapX = Mathf.Max(0f, Mathf.Abs(dx) - tb.extents.x);
                float gapY = Mathf.Max(0f, Mathf.Abs(tb.center.y - pos.y) - tb.extents.y);
                CheckFutile(gapX, gapY, dt);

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
            else if (UpdateTrail(pd, pos, hp, ref dir, ref goalX, ref goalY))
            {
                // The player's own route drives the movement this step (it may have started a dash or a jump).
                if (mode != Mode.Normal) return;
            }
            else if (UpdateNav(pd, pos, hp, dt, ref dir, ref goalX, ref goalY))
            {
                // A route to the player drives the movement this step (it may have started a Crystal Heart dash).
                if (mode != Mode.Normal) return;
            }
            else if (navTeleportNow)
            {
                navTeleportNow = false;
                Teleport();
                return;
            }
            else
            {
                // Each companion in the party stands a little further from the player than the one before.
                float spacing = Rank * RankSpacing;
                float dx = hp.x - pos.x;
                float adx = Mathf.Abs(dx);
                if (following) { if (adx < FollowStop + spacing) following = false; }
                else if (adx > FollowStart + spacing) following = true;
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
            if (TryStartBarb(pos)) return;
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
                if (retreat) speed *= 1.3f;
                if (StopAtEdge(dir, pos, hp)) dir = 0f;   // void arenas: no walking off an edge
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
                        if (!groundAhead && !navActive && !retreat && hp.y > feetY - 2.0f) StartJump();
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
                else if (retreat)
                {
                    // Something is in the way of running: give up the retreat and fight.
                    StopRetreat();
                    noRetreatUntil = Time.time + 6f;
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
                if (jumpStepCount <= jumpStepLimit)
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

        // Trail following. When the player jumped, double jumped, dashed or wall jumped on the way, the companion
        // replays those moves at the same places instead of guessing how to get there. Plain walking is left to the
        // ordinary follow. If the trail cannot be followed it stalls, the companion pauses it, and the route finder
        // (or the teleport) takes over.
        private bool UpdateTrail(PlayerData pd, Vector2 pos, Vector2 hp, ref float dir, ref float goalX, ref float goalY)
        {
            PlayerTrail trail = CompanionModMain.Trail;
            if (trail == null || mode != Mode.Normal)
            {
                trailActive = false;
                return false;
            }

            if (trail.Epoch != trailEpoch)
            {
                trailEpoch = trail.Epoch;   // a new room, a teleport or a Crystal Heart dash: the old trail is gone
                trailActive = false;
            }

            Bounds b = body.bounds;
            Vector2 feet = new Vector2(b.center.x, b.min.y);

            // Close to the player and on the same level: nothing to follow.
            float arrive = FollowStop + Rank * RankSpacing;
            if (Mathf.Abs(hp.x - feet.x) < arrive + 0.6f && Mathf.Abs(hp.y - pos.y) < 1.5f)
            {
                // With the player again: whatever the player did so far is done with. Without this the companion
                // would walk back to an old jump and repeat it every time the player moved a little.
                trailDone = trail.Latest;
                trailActive = false;
                return false;
            }

            float now = Time.time;
            if (!trailActive)
            {
                if (now < trailBlockedUntil) return false;

                // Pick the route up at the footprint nearest to the companion, but only moves the companion has not
                // already been through (newer than trailDone) and that are still fresh.
                int start = trail.Nearest(feet, grounded, TrailAttachScore);
                if (start < 0) return false;
                start = Mathf.Max(start, trailDone + 1);
                if (!trail.HasEventFrom(start, now - TrailMaxAge)) return false;

                trailActive = true;
                trailSeq = start;
                trailLastSeq = -1;
                trailAdvanceTime = now;
                trailBest = float.MaxValue;
                if (now - trailLogTime > 2f)
                {
                    trailLogTime = now;
                    CompanionModMain.Say("Companion " + (Slot + 1) + ": following the player's route.");
                }
            }

            float half = b.extents.y;
            float moveDir = 0f;
            float aimY = pos.y;
            Vector2 aim = feet;
            TrailPoint p;
            int guard = 0;
            while (true)
            {
                if (!trail.TryGet(trailSeq, out p))
                {
                    trailDone = trail.Latest;   // the end of the route, or the part we were on has been forgotten
                    trailActive = false;
                    return false;
                }
                bool used = TrailStep(pd, trail, p, feet, half, ref moveDir, ref aimY, out aim);
                if (!used || ++guard >= 6) break;
            }

            // Not getting anywhere for a while: give the route up for now.
            float dist = Vector2.Distance(feet, aim);
            if (trailSeq != trailLastSeq)
            {
                trailLastSeq = trailSeq;
                trailBest = dist;
                trailAdvanceTime = now;
            }
            else if (dist < trailBest - 0.5f)
            {
                trailBest = dist;
                trailAdvanceTime = now;
            }
            else if (now - trailAdvanceTime > TrailStall)
            {
                CompanionModMain.Say("Companion " + (Slot + 1) + ": stuck on the player's route; using route finding.");
                trailDone = trail.Latest;   // forget this route: route finding takes over, new moves start fresh
                trailActive = false;
                trailBlockedUntil = now + TrailGiveUpPause;
                return false;
            }

            dir = moveDir;
            goalX = aim.x;
            goalY = aimY;
            navActive = true;   // the same guard the route finder uses: no automatic jumps while a route drives
            return true;
        }

        private void TrailAdvance(int seq)
        {
            trailSeq = seq;
            trailAdvanceTime = Time.time;
        }

        // One footprint of the trail. Returns true when the point has been dealt with (the next call looks at the
        // one after it). Otherwise it says where to go (moveDir) and what height to aim for (aimY).
        private bool TrailStep(PlayerData pd, PlayerTrail trail, TrailPoint p, Vector2 feet, float half,
                               ref float moveDir, ref float aimY, out Vector2 aim)
        {
            aim = p.Feet;
            aimY = p.Feet.y + half;
            float dx = p.Feet.x - feet.x;
            float dy = p.Feet.y - feet.y;
            float toward = Mathf.Abs(dx) > 0.3f ? Mathf.Sign(dx) : 0f;
            float waited = Time.time - trailAdvanceTime;

            switch (p.Kind)
            {
                case TrailKind.Ground:
                {
                    // Walk along the player's footprints to the end of this stretch of ground.
                    TrailPoint end = p;
                    for (int k = 1; k <= TrailRunAhead; k++)
                    {
                        TrailPoint n;
                        if (!trail.TryGet(p.Seq + k, out n) || n.Kind != TrailKind.Ground) break;
                        if (Mathf.Abs(n.Feet.y - end.Feet.y) > 0.9f) break;
                        end = n;
                    }
                    aim = end.Feet;
                    aimY = end.Feet.y + half;
                    float edx = end.Feet.x - feet.x;
                    if (grounded && Mathf.Abs(edx) < 0.4f && Mathf.Abs(end.Feet.y - feet.y) < 0.9f)
                    {
                        TrailAdvance(end.Seq + 1);
                        return true;
                    }
                    moveDir = Mathf.Abs(edx) > 0.25f ? Mathf.Sign(edx) : 0f;
                    return false;
                }

                case TrailKind.Jump:
                {
                    if (!grounded)
                    {
                        TrailAdvance(p.Seq + 1);   // already in the air: the take-off is behind us
                        return true;
                    }
                    if (Mathf.Abs(dx) > 0.3f || Mathf.Abs(dy) > 1.2f)
                    {
                        moveDir = toward;          // walk to the take-off point first
                        return false;
                    }

                    pendingJumpSteps = p.Steps;
                    StartJump();
                    moveDir = p.Dir;
                    TrailPoint after;
                    if (trail.TryGet(p.Seq + 1, out after))
                        moveDir = Mathf.Abs(after.Feet.x - p.Feet.x) > 0.25f ? Mathf.Sign(after.Feet.x - p.Feet.x) : 0f;
                    TrailAdvance(p.Seq + 1);
                    return true;
                }

                case TrailKind.Air:
                {
                    // Steer along the arc. The points are only a guide, so they are given up quickly.
                    moveDir = toward;
                    bool near = Vector2.Distance(feet, p.Feet) < 1.0f;
                    if (near || waited > 0.35f || (grounded && waited > 0.15f))
                    {
                        TrailAdvance(p.Seq + 1);
                        return true;
                    }
                    return false;
                }

                case TrailKind.DoubleJump:
                {
                    if (!HasDouble(pd) || grounded || doubleJumped || waited > 1.0f)
                    {
                        TrailAdvance(p.Seq + 1);
                        return true;
                    }
                    moveDir = toward;
                    if (!doubleJumping && !jumping && feet.y <= p.Feet.y + 0.3f && rb.velocity.y < 2f &&
                        Time.time - lastJumpTime > 0.15f)
                    {
                        StartDoubleJump();
                        TrailAdvance(p.Seq + 1);
                        return true;
                    }
                    return false;
                }

                case TrailKind.Dash:
                {
                    if (!HasDash(pd) || waited > 1.5f)
                    {
                        TrailAdvance(p.Seq + 1);
                        return true;
                    }
                    if (Mathf.Abs(dx) > 0.6f)
                    {
                        moveDir = toward;
                        return false;
                    }
                    if (Time.time >= nextDashTime && (grounded || !airDashed) && DashPathClear(body.bounds, p.Dir))
                    {
                        StartDash(p.Dir, p.Shadow && HasShadow(pd) && Time.time >= nextShadowTime, false);
                        TrailAdvance(p.Seq + 1);
                        return true;
                    }
                    return false;   // waiting for the dash to be ready
                }

                case TrailKind.WallSlide:
                {
                    if (!HasWall(pd) || waited > 2.5f || (grounded && waited > 0.4f))
                    {
                        TrailAdvance(p.Seq + 1);
                        return true;
                    }
                    moveDir = p.Dir;   // lean into the wall so the cling starts when it is touched
                    if (wallSliding)
                    {
                        // Slide down the wall until the height the player had reached at this point.
                        if (feet.y <= p.Feet.y + 0.3f)
                        {
                            TrailAdvance(p.Seq + 1);
                            return true;
                        }
                        aimY = feet.y + half;   // no reason to leave or jump while sliding down
                    }
                    return false;
                }

                case TrailKind.WallJump:
                {
                    if (!HasWall(pd) || wallLocked || waited > 1.5f || (grounded && waited > 0.3f))
                    {
                        TrailAdvance(p.Seq + 1);
                        return true;
                    }
                    moveDir = p.Dir;
                    if (wallSliding)
                    {
                        // Cling until the height the player kicked off from, then jump (a goal well above the
                        // companion is what makes the wall-slide code jump).
                        aimY = feet.y <= p.Feet.y + 0.3f ? feet.y + half + 2f : feet.y + half;
                    }
                    return false;
                }
            }

            TrailAdvance(p.Seq + 1);
            return true;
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
                    CompanionModMain.Say("Companion " + (Slot + 1) + " nav: stuck on step " + navIndex + " of " + navPath.Count + "; teleporting.");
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

            if (wp.Edge == NavEdge.Crystal)
            {
                // Crystal Heart across a gap: walk to the ledge, then fly toward the far side.
                if (grounded && Mathf.Abs(feet.y - wp.From.y) < 0.7f)
                {
                    float toLedge = wp.From.x - feet.x;
                    if (Mathf.Abs(toLedge) > 0.4f)
                    {
                        move = Mathf.Sign(toLedge);
                    }
                    else
                    {
                        float flight = wp.Feet.x >= wp.From.x ? 1f : -1f;
                        if (sdOk && HasSuper(pd) && Time.time >= nextSdTime &&
                            SdPathClear(body.bounds, flight, Mathf.Abs(wp.Feet.x - feet.x)))
                        {
                            StartSuperDash(flight, wp.Feet.x - flight * CrystalStopShort, false);
                            dir = 0f;
                            navActive = true;
                            return true;
                        }
                        // Not ready yet: wait on the ledge.
                    }
                }
                else
                {
                    move = Mathf.Abs(dxw) > 0.2f ? Mathf.Sign(dxw) : 0f;
                }
            }
            else if (wp.Edge == NavEdge.Climb)
            {
                // Up a wall by wall jumping. Lean into the wall: the ordinary jump and wall-slide code does the rest
                // while the goal stays high above, and the ledge on top is where the climb ends.
                goalY = wp.Feet.y + 3f;
                move = dxw != 0f ? Mathf.Sign(dxw) : 0f;
                if (grounded && Mathf.Abs(feet.y - wp.From.y) < 0.7f)
                {
                    float toBase = wp.From.x - feet.x;
                    if (Mathf.Abs(toBase) > 0.35f && Mathf.Sign(toBase) != move) move = Mathf.Sign(toBase);
                }
            }
            else if (!grounded)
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
            if (step.Edge == NavEdge.Crystal) return grounded && ddx < 1.5f && ddy < 0.7f;   // the dash stops a little off
            return grounded && ddx < 0.6f && ddy < 0.7f;
        }

        private void PlanPath(Vector2 pos, Vector2 hp)
        {
            // Planning is the heavy part: one companion per frame. Try again very soon when it is not our turn.
            if (!CompanionModMain.ClaimPlan())
            {
                navNextPlan = Time.time + 0.05f;
                return;
            }

            navNextPlan = Time.time + NavReplanInterval;
            navPath = null;
            navIndex = 0;
            navLastIndex = -1;
            navStallTimer = 0f;
            navGoal = hp;

            PlayerData pd = PlayerData.instance;
            Bounds b = body.bounds;
            nav.Configure(b.size, CurrentRunSpeed(pd), jumpSpeed, jumpSteps, gravity,
                          HasDouble(pd), doubleJumpSteps, HasDash(pd), dashSpeed * dashTime,
                          HasWall(pd), false);   // no Crystal Heart routes: during exploration it is only used when the player uses it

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
                    CompanionModMain.Say("Companion " + (Slot + 1) + " nav: " + nav.LastFailure + " (jump height " + nav.JumpHeight.ToString("0.0") +
                                         ", double " + nav.DoubleJumpExtra.ToString("0.0") + ").");
                }
                return;
            }
            if (path.Count == 0) return;

            navPath = path;
            if (log)
            {
                navLogTime = Time.time;
                int jumps = 0, drops = 0, climbs = 0, flights = 0;
                foreach (NavStep st in path)
                {
                    if (st.Edge == NavEdge.Jump) jumps++;
                    else if (st.Edge == NavEdge.Drop) drops++;
                    else if (st.Edge == NavEdge.Climb) climbs++;
                    else if (st.Edge == NavEdge.Crystal) flights++;
                }
                CompanionModMain.Say("Companion " + (Slot + 1) + " nav: route to the player, " + path.Count + " steps (" + jumps +
                                     " jumps, " + drops + " drops, " + climbs + " wall climbs, " + flights +
                                     " Crystal Heart flights; jump height " + nav.JumpHeight.ToString("0.0") + ").");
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

            bool canCyclone = HasCyclone(pd) && cycloneObj != null &&
                              gapX < CycloneReachX && gapY < CycloneReachY;
            bool canGreat = HasGreat(pd) && greatObj != null &&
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
            PlayAnim("NA Charge");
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
                PlayAnim("NA Big Slash");
            }
            else
            {
                art = Art.CycloneStart;
                artEnd = Time.time + ClipSeconds("NA Cyclone Start", 0.1f);
                rb.velocity = new Vector2(0f, Mathf.Max(rb.velocity.y, CycloneHoverFloor));
                PlayAnim("NA Cyclone Start");
            }
        }

        private void BeginCycloneSpin()
        {
            art = Art.CycloneSpin;
            spinStart = Time.time;
            artEnd = Time.time + 0.45f;
            nextExtend = Time.time + 0.25f;
            ActivateArtObject(cycloneObj, cyclonePos, cycloneScale, false, 0f);
            if (!IsHornet) PlayOnce(cycloneClip);
            PlayAnim("NA Cyclone");
            if (IsHornet) HornetOnSphere();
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
            StopFollowFx();
            SendCycloneEnd();
            art = Art.CycloneEnd;
            artEnd = Time.time + ClipSeconds("NA Cyclone End", 0.1f);
            PlayAnim("NA Cyclone End");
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
            PlayAnim("NA Dash Slash");
            if (IsHornet) HornetOnDashSlash();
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
            StopFollowFx();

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
            tk2dSpriteAnimationClip clip = FindClip(clipName);
            float seconds = clip != null && clip.fps > 0f && clip.frames != null
                ? (float)clip.frames.Length / clip.fps
                : fallback;
            return HornetClipSeconds(seconds, fallback);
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
            if (fireballOk && FireballLevel(pd) > 0 && now >= nextFireballTime &&
                gapX > FireballMinGap && gapX < FireballMaxGap && gapY < FireballReachY &&
                !Physics2D.Linecast(pos, tb.center, WallMask))
                SpellOptions.Add(SpellKind.Fireball);

            // Desolate Dive / Descending Dark: a shockwave on landing, from the ground or diving at something below.
            if (quakeOk && QuakeLevel(pd) > 0 && now >= nextQuakeTime)
            {
                bool groundShock = grounded && gapX < QuakeReachX && gapY < QuakeReachY;
                bool diveDown = !grounded && dy < -1.0f && gapX < QuakeAirReachX &&
                                Physics2D.Raycast(pos, Vector2.down, 14f, TerrainMask).collider != null;
                if (groundShock || diveDown) SpellOptions.Add(SpellKind.Quake);
            }

            // Howling Wraiths / Abyss Shriek: enemies close by, level with or above the companion.
            if (screamOk && ScreamLevel(pd) > 0 && now >= nextScreamTime && grounded &&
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
                bool lv2 = FireballLevel(pd) >= 2 && fireballBlast2 != null && FindClip("Fireball2 Cast") != null;
                spellLevel = lv2 ? 2 : 1;
                nextFireballTime = Time.time + FireballCooldown;
                PlayAnim("Fireball Antic");
                HornetSay("needle");
                SetPhase(SpellPhase.Antic, ClipSeconds("Fireball Antic", 0.1f));
            }
            else if (kind == SpellKind.Quake)
            {
                bool lv2 = QuakeLevel(pd) >= 2 && qSlam2 != null && qTrail2 != null && qPillar != null && qMega != null &&
                           FindClip("Quake Fall 2") != null && FindClip("Quake Land 2") != null;
                spellLevel = lv2 ? 2 : 1;
                nextQuakeTime = Time.time + QuakeCooldown;
                quakeRise = grounded ? QuakeGroundRise : 0f;
                Restart(qCharge);
                PlaySpellSound("hero_quake_spell_prepare");
                PlayAnim("Quake Antic");
                HornetSay("dive");
                SetPhase(SpellPhase.Antic, ClipSeconds("Quake Antic", 0.25f));
            }
            else
            {
                bool lv2 = ScreamLevel(pd) >= 2 && scrHeads2 != null && FindClip("Scream 2") != null &&
                           FindClip("Scream End 2") != null;
                spellLevel = lv2 ? 2 : 1;
                nextScreamTime = Time.time + ScreamCooldown;
                PlaySpellSound(lv2 ? "hero_void_scream_spell" : "hero_scream_spell");
                PlayAnim("Scream Start");
                SetPhase(SpellPhase.Antic, ClipSeconds("Scream Start", 0.1f));
            }

            CompanionModMain.Say("Companion " + (Slot + 1) + " casts " + kind + " (level " + spellLevel + ").");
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
                PlayAnim(clip);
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
                PlayAnim(lv2 ? "Quake Fall 2" : "Quake Fall");
                if (IsHornet) StartFollowFx("Sphere Ball", "Sphere Ball", 0.8f);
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

                if (IsHornet) HornetOnQuakeLand();
                string clip = lv2 ? "Quake Land 2" : "Quake Land";
                PlayAnim(clip);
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
                    PlayAnim(lv2 ? "Scream 2" : "Scream");
                    SetPhase(SpellPhase.Cast, 0.3f);
                    return;

                case SpellPhase.Cast:
                    if (now < spellPhaseEnd) return;
                    SetPhase(SpellPhase.Hold, 0.15f);
                    return;

                case SpellPhase.Hold:
                    if (now < spellPhaseEnd) return;
                    string endClip = lv2 ? "Scream End 2" : "Scream End";
                    PlayAnim(endClip);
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
            StopFollowFx();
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
            if (IsHornet) return;   // the Knight's spell sounds; she has her own
            AudioClip clip;
            if (spellClips.TryGetValue(clipName, out clip)) PlayOnce(clip);
        }

        // The Knight's fireball copies the real Knight's facing, so the companion shoots its own copy:
        // same sprites, a hitbox cloned from the Knight's "damages_enemy" spell hitbox, flies straight,
        // passes through enemies and bursts on walls.
        private void SpawnFireball()
        {
            if (IsHornet)
            {
                SpawnNeedle();
                return;
            }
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

        // Crystal Heart (needs the Super Dash unlock in the save). While exploring a companion only uses it when the
        // player does (it copies the dash). Against a boss it is used freely to rush in and damage it.
        private bool TryStartSuperDash(PlayerData pd, Vector2 pos, Vector2 hp)
        {
            PlayerTrail trail = CompanionModMain.Trail;
            if (trail != null)
            {
                if (sdSeen < 0) sdSeen = trail.SdCount;   // dashes from before this companion existed do not count
                else if (trail.SdCount != sdSeen)
                {
                    sdSeen = trail.SdCount;
                    sdCopyPending = true;
                }
            }

            if (!sdOk || !HasSuper(pd) || !grounded || attacking || wallSliding || wallLocked || bouncing)
                return false;
            float now = Time.time;
            Bounds b = body.bounds;

            // Fighting: only a boss is worth a Crystal Heart.
            if (TargetValid())
            {
                sdCopyPending = false;
                if (!bossMode) return false;
                if (now < nextSdTime || now < nextSdRoll) return false;
                nextSdRoll = now + SdRollInterval;

                Bounds tb = TargetBounds();
                float tdx = tb.center.x - pos.x;
                float gapX = Mathf.Max(0f, Mathf.Abs(tdx) - tb.extents.x);
                float gapY = Mathf.Max(0f, Mathf.Abs(tb.center.y - pos.y) - tb.extents.y);
                if (gapX < SdCombatMinGap || gapX > SdCombatMaxGap || gapY > 1.0f) return false;
                if (Random.value > SdCombatChance) return false;
                float cdir = tdx >= 0f ? 1f : -1f;
                float cstop = tb.center.x + cdir * SdOvershoot;
                if (!SdPathClear(b, cdir, Mathf.Abs(cstop - b.center.x))) return false;
                sdCopy = false;
                StartSuperDash(cdir, cstop, true);
                return true;
            }

            // Exploring: copy the player's Crystal Heart, in the same direction.
            if (!sdCopyPending || trail == null) return false;
            if (now - trail.SdTime > SdCopyWindow || now < nextSdTime)
            {
                if (now - trail.SdTime > SdCopyWindow) sdCopyPending = false;
                return false;
            }

            float dir = trail.SdDir >= 0 ? 1f : -1f;
            // Already past where the player started: flying on would only lead away from them.
            if ((pos.x - trail.SdStartX) * dir > 3f) { sdCopyPending = false; return false; }
            if (!SdPathClear(b, dir, 3f)) { sdCopyPending = false; return false; }

            sdCopyPending = false;
            sdCopy = true;
            StartSuperDash(dir, pos.x + dir * SdMaxTime * SdSpeed, false);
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

            PlayAnim("SD Charge Ground");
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

                    if (sdCopy)
                    {
                        // Copying the player: stop where the player's flight ended.
                        PlayerTrail pt = CompanionModMain.Trail;
                        if (pt != null && !pt.SdActive) sdStopX = pt.SdEndX;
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
            PlayAnim("SD Dash");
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
            PlayAnim("SD Hit Wall");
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
            PlayAnim("SD Air Brake");
        }

        private void EndSuperDash()
        {
            StopSdEffects();
            sdPhase = SdPhase.None;
            mode = Mode.Normal;
            rb.gravityScale = gravity;
            nextSdTime = Time.time + (sdCombat ? SdCombatCooldown : (sdCopy ? 1f : SdCatchUpCooldown));
            if (grounded) PlayAnim("Dash To Idle");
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
            bool wallToCling = HasWall(pd) && dir != 0f && TouchingWall(dir > 0f ? 1 : -1);

            // Double jump to reach an elevated goal or recover over a pit.
            if (!grounded && HasDouble(pd) && !doubleJumped && !doubleJumping && !jumping && !attacking
                && !bouncing && !wallToCling && rb.velocity.y < 1f && Time.time - lastJumpTime > 0.15f)
            {
                bool goalAbove = goalY > b.center.y + 1.2f && Mathf.Abs(toGoal) < 6f;
                bool pitSave = pitBelow && goalY > b.min.y - 1.0f;
                if (goalAbove || pitSave) StartDoubleJump();
            }

            // Dash to close a gap, catch up, or cross a pit.
            if (dir != 0f && !attacking && HasDash(pd) && Time.time >= nextDashTime && (grounded || !airDashed))
            {
                bool far = Mathf.Abs(toGoal) > (hasTarget ? DashInGap : CatchUpDistance);
                bool airGap = !grounded && rb.velocity.y < 0f && pitBelow && Mathf.Abs(toGoal) > 3f;
                if ((far || airGap) && DashPathClear(b, dir))
                {
                    bool withDashSlash = hasTarget && far && HasDashSlash(pd) && dashSlashObj != null
                                         && Time.time >= nextArtTime;
                    StartDash(dir, HasShadow(pd) && Time.time >= nextShadowTime, withDashSlash);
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
                && !Physics2D.Raycast(new Vector2(b.center.x, b.min.y + 0.2f), d, dist, TerrainMask)
                && LandingSafe(b, dir);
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
            if (sDash != null && !IsHornet) sDash.Play();
            if (IsHornet) HornetOnDash();
            if (shadow)
            {
                PlayOnce(shadowDashClip);
                PlayAnim("Shadow Dash");
            }
            else
            {
                PlayAnim("Dash");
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

            if (grounded) PlayAnim("Dash To Idle");
        }

        private void StartDoubleJump()
        {
            doubleJumped = true;
            doubleJumping = true;
            doubleJumpStepCount = 0;
            jumping = false;
            PlayOnce(doubleJumpClip);
            PlayAnim("Double Jump");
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
            if (!HasWall(pd))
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
            PlayAnim("Wall Slide");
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
            jumpStepLimit = jumpSteps;
            lastJumpTime = Time.time;
            grounded = false;

            rb.velocity = new Vector2(wallJumpDir * currentWalljumpSpeed, jumpSpeed);
            if (sWalljump != null) sWalljump.Play();
            PlayAnim("Walljump");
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
            rawGrounded = hit.collider != null && rb.velocity.y <= 0.5f && Time.time - lastJumpTime > 0.12f;
            // 1.3.1: standing still on the ground counts as grounded even when the cast above misses it (see TrackResting)
            grounded = rawGrounded || (restingOnGround && rb.velocity.y < 0.3f && Time.time - lastJumpTime > 0.12f);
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
            if (!attacking && mode == Mode.Normal) PlayAnim("Land");
        }

        private void StartJump()
        {
            if (!grounded || jumping) return;
            // A trail jump may ask for a shorter jump, like a hop the player made.
            jumpStepLimit = pendingJumpSteps > 0 ? Mathf.Clamp(pendingJumpSteps, 2, jumpSteps) : jumpSteps;
            pendingJumpSteps = 0;
            jumping = true;
            jumpStepCount = 0;
            lastJumpTime = Time.time;
            grounded = false;
            if (IsHornet) HornetSfx("Jump");
            HornetSay("jump");
            if (sJump != null && !IsHornet)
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
                bool valid = TargetValid() && (bossMode || InAggro(hp, TargetBounds().center, 3f));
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

                bool boss = BossReason(hm) != null;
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
                    if (!InAggro(hp, center, 0f) || !InChase(pos, center, dist)) continue;
                    // Companions spread out: an enemy another companion is already fighting counts as further away.
                    float score = dist + 5f * CompanionModMain.CountTargeting(hm, this) + ReachPenalty(center);
                    if (score < normalDist)
                    {
                        normalDist = score;
                        bestNormal = c;
                        normalHm = hm;
                    }
                }
            }

            if (bestBoss != null) SetTarget(bestBoss, bossHm, true);
            else if (target == null && bestNormal != null) SetTarget(bestNormal, normalHm, false);
        }

        // Why this enemy counts as a boss, or null when it does not. Logged once per enemy, so the log shows what was
        // decided (and which tough enemies were treated as ordinary).
        private static string BossReason(HealthManager hm)
        {
            int id = hm.GetInstanceID();
            int max;
            if (!seenMaxHp.TryGetValue(id, out max) || hm.hp > max)
            {
                max = hm.hp;
                if (seenMaxHp.Count > 4000) seenMaxHp.Clear();
                seenMaxHp[id] = max;
            }

            string scene = GameManager.instance != null ? GameManager.instance.sceneName : "";
            string reason = null;
            if (max >= BossHealth)
            {
                reason = "health " + max;
            }
            else if (max >= BossMinHealth)
            {
                if (scene.StartsWith("GG_")) reason = "Godhome arena";
                else
                {
                    string names = (hm.name + " " + hm.transform.root.name).ToLowerInvariant();
                    foreach (string hint in BossNames)
                    {
                        if (names.Contains(hint))
                        {
                            reason = "name contains '" + hint + "'";
                            break;
                        }
                    }
                }
            }
            if (reason == null && max >= 40 && scene.IndexOf("boss", System.StringComparison.OrdinalIgnoreCase) >= 0)
                reason = "boss room";

            if (max >= BossMinHealth && loggedClass.Add(id))
                CompanionModMain.Say("Enemy '" + hm.name + "' (hp " + hm.hp + ", most seen " + max + ", scene " + scene + "): " +
                                     (reason != null ? "boss (" + reason + ")" : "ordinary enemy"));
            return reason;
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
                CompanionModMain.Say("Companion " + (Slot + 1) + " target: " + hm.name + " (layer " + c.gameObject.layer + ", hp " + hm.hp +
                                     (boss ? ", BOSS" : "") + (c.isTrigger ? ", trigger collider" : "") + ")");
        }

        private void LogUnusable(HealthManager hm, string why, Vector2 hp)
        {
            if (hm.hp < BossMinHealth || Vector2.Distance(hm.transform.position, hp) > 40f) return;
            if (loggedUnusable.Add(hm.GetInstanceID()))
                CompanionModMain.Say("Companion " + (Slot + 1) + " cannot target " + hm.name + " (hp " + hm.hp + "): " + why + ".");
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
            float swingSpeed = CompanionCharms.Active(Slot, CompanionCharms.QuickSlash) ? 1.32f : 1f;   // Quick Slash
            attackEnd = Time.time + attackDuration / swingSpeed;
            nextAttackTime = Time.time + attackCooldown / swingSpeed;
            turnPending = false;
            currentSlash = s;

            PlayMakerFSM fsm = FSMUtility.LocateFSM(s.gameObject, "damages_enemy");
            if (fsm != null)
            {
                var directionVariable = fsm.FsmVariables.FindFsmFloat("direction");
                var damageVariable = fsm.FsmVariables.FindFsmInt("damageDealt");
                if (directionVariable != null) directionVariable.Value = direction;
                if (damageVariable != null)
                    damageVariable.Value = Mathf.RoundToInt(PlayerData.instance.nailDamage * (Time.time < riposteUntil ? (IsRegret ? RegretRiposte : 2f) : 1f) * NailCharmDamage());   // a riposte after a parry hits twice as hard (Regret: three times)
            }

            // Longnail and Mark of Pride make the slash reach further. The slash goes back to its own size before every
            // swing, so the bonus never builds up.
            Vector3 baseScale;
            if (!slashBaseScale.TryGetValue(s, out baseScale))
            {
                baseScale = s.transform.localScale;
                slashBaseScale[s] = baseScale;
            }
            s.transform.localScale = baseScale;
            s.StartSlash();
            float reach = SlashReach();
            if (reach > 1.001f) s.transform.localScale = s.transform.localScale * reach;
            if (SlashAngleField != null) SlashAngleField.SetValue(s, 45f);
            PlayAnim(clip);
            if (IsHornet) HornetOnSlash(kind);
        }

        private void CancelCurrentAttack()
        {
            if (attacking && currentSlash != null) currentSlash.CancelAttack();
            attacking = false;
        }

        private readonly Dictionary<NailSlash, Vector3> slashBaseScale = new Dictionary<NailSlash, Vector3>();

        // Slash reach from Longnail (+15%) and Mark of Pride (+25%); both together are +40%.
        private float SlashReach()
        {
            float bonus = 0f;
            if (CompanionCharms.Active(Slot, CompanionCharms.Longnail)) bonus += 0.15f;
            if (CompanionCharms.Active(Slot, CompanionCharms.MarkOfPride)) bonus += 0.25f;
            float reach = 1f + bonus;
            return IsRegret ? reach * RegretReach : reach;
        }

        // Damage multiplier of a nail slash from Fragile Strength (+50%) and Fury of the Fallen (+75% at 1 mask).
        private float NailCharmDamage()
        {
            float f = 1f;
            if (CompanionCharms.Active(Slot, CompanionCharms.Strength)) f *= 1.5f;
            if (CompanionCharms.Active(Slot, CompanionCharms.Fury) && MortalMode && Health == 1) f *= 1.75f;
            if (IsRegret) f *= RegretBaseDamage;   // the saber hits a little lighter
            return f;
        }

        // Whether an enemy hit would hurt in the current mode (some moves cannot be interrupted).
        private bool HitCanLand()
        {
            if (mode == Mode.Dashing) return !dashShadow;
            // Like the Knight, the dive cannot be interrupted.
            if (mode == Mode.Spell) return spellKind != SpellKind.Quake;
            // Only the charge can be interrupted. Once the companion is flying it plows through enemies.
            if (mode == Mode.SuperDash) return sdPhase == SdPhase.Charge;
            return mode == Mode.Normal || mode == Mode.Art || mode == Mode.Heal || mode == Mode.Parry || mode == Mode.Barb;
        }

        // Stagger.
        // Returns true when the hit landed (it was not ignored), so a mortal companion can lose a mask.
        public bool Stagger(bool attackerOnRight)
        {
            if (waitingForHero || dead || Time.time < invulUntil || Time.time < parryGraceUntil) return false;
            if (Guarding)
            {
                OnParried(attackerOnRight);   // the guard is up: nothing happens to the companion
                return false;
            }
            if (!HitCanLand()) return false;
            if (CompanionModMain.PerfectParry)
            {
                PerfectParryHit(attackerOnRight);   // "Perfect" parry setting: the hit is parried, nothing is interrupted
                return false;
            }

            CancelHeal();
            parryInWindow = false;
            barbPhase = BarbPhase.None;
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

            float freeze = IsRegret ? freezeTime * RegretStunFreeze : freezeTime;   // Regret is stunned much longer
            mode = Mode.Frozen;
            modeTimer = freeze;
            rb.velocity = Vector2.zero;
            rb.gravityScale = 0f;
            invulUntil = Time.time + freeze + invulTime;

            if (sTakeHit != null && !IsHornet) sTakeHit.Play();
            HornetSay("hurt");
            PlayAnim("Stun");
            return true;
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
            if (mode == Mode.Heal || mode == Mode.Parry || mode == Mode.Barb) { StopFootsteps(); return; }
            if (mode == Mode.Frozen) { PlayClip("Stun"); StopFootsteps(); return; }
            if (mode == Mode.Recoiling) { PlayClip("Recoil"); StopFootsteps(); return; }
            if (mode == Mode.Normal && !attacking && MirrorPlayerPose()) { StopFootsteps(); return; }
            if (mode == Mode.Dashing) { StopFootsteps(); return; }
            if (mode == Mode.Art) { StopFootsteps(); return; }
            if (mode == Mode.Spell) { StopFootsteps(); return; }
            if (mode == Mode.SuperDash) { StopFootsteps(); return; }
            if (wallSliding) { PlayClip("Wall Slide"); StopFootsteps(); return; }
            if (attacking) { StopFootsteps(); return; }

            if (!grounded && !HangingStill && !restingOnGround)
            {
                StopFootsteps();
                if (!IsAnim("Airborne") && !IsAnim("Double Jump") && !IsAnim("Dash To Idle"))
                    PlayAnimFrom("Airborne", rb.velocity.y > 0f ? 0 : 5);
                return;
            }

            if (Mathf.Abs(rb.velocity.x) > 0.5f)
            {
                if (turnPending)
                {
                    PlayAnim("Turn");
                    turnPending = false;
                }
                else
                {
                    string moveClip = IsWalkZone() ? "Walk" : "Run";
                    if (!IsAnim("Turn") && !IsAnim(moveClip)) PlayAnim(moveClip);
                }

                AudioSource steps = IsWalkZone() && sFootstepsWalk != null ? sFootstepsWalk : sFootsteps;
                if (steps != null && !steps.isPlaying && (sLanding == null || !sLanding.isPlaying))
                    steps.Play();
            }
            else
            {
                turnPending = false;
                StopFootsteps();
                if (IsAnim("Run")) PlayAnim("Run To Idle");
                else if (!IsAnim("Idle") && !IsAnim("Land") &&
                         !IsAnim("Run To Idle") && !IsAnim("Dash To Idle"))
                    PlayAnim("Idle");
            }
        }

        private void OnAnimCompleted(tk2dSpriteAnimator a, tk2dSpriteAnimationClip clip)
        {
            if (mode != Mode.Normal || attacking) return;
            if (ClipIs(clip, "Land") || ClipIs(clip, "Run To Idle") || ClipIs(clip, "Dash To Idle"))
                PlayAnim("Idle");
            else if ((ClipIs(clip, "Double Jump") || ClipIs(clip, "Walljump")) && !grounded && !wallSliding)
                PlayAnimFrom("Airborne", 3);
        }

        private void PlayClip(string clipName)
        {
            if (!IsAnim(clipName)) PlayAnim(clipName);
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
