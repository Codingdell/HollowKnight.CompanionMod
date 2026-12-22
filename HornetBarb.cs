using UnityEngine;

namespace CompanionMod
{
    // Hornet's barb attack (Hornet only). She throws a barb at the floor under the enemy; it lands, spikes burst out of the
    // ground for a moment and hurt whatever stands in them, then they break. Uses her own barb clips from the boss fight
    // (Barb Throw Antic, Barb Throw, Barb Throw Recover for her, Barb Spike Antic, Barb Spike, Barb Break for the barb).
    public partial class CompanionController
    {
        private enum BarbPhase { None, Antic, Throw, Recover }

        private const float BarbMinGap = 2.5f;          // the enemy must be at least this far (sideways), ...
        private const float BarbMaxGap = 12f;           // ... and no further than this
        private const float BarbCooldown = 7f;
        private const float BarbRollInterval = 0.5f;
        private const float BarbChance = 0.3f;
        private const int BarbDamage = 14;

        private BarbPhase barbPhase;
        private float barbPhaseEnd, nextBarbTime, nextBarbRoll;
        private Vector3 barbPoint;

        private bool TryStartBarb(Vector2 pos)
        {
            if (!IsHornet || qFallDamage == null) return false;
            if (!TargetValid() || mode != Mode.Normal || !grounded || attacking || wallSliding || wallLocked || bouncing) return false;
            float now = Time.time;
            if (now < nextBarbTime || now < nextBarbRoll) return false;
            nextBarbRoll = now + BarbRollInterval;
            if (Random.value > BarbChance) return false;

            Bounds tb = TargetBounds();
            float dx = tb.center.x - pos.x;
            float gapX = Mathf.Max(0f, Mathf.Abs(dx) - tb.extents.x);
            if (gapX < BarbMinGap || gapX > BarbMaxGap) return false;

            // The floor under the enemy (the barb lands there).
            RaycastHit2D floor = Physics2D.Raycast(new Vector2(tb.center.x, tb.min.y + 0.5f), Vector2.down, 8f, TerrainMask);
            if (floor.collider == null) return false;

            barbPoint = new Vector3(tb.center.x, floor.point.y, transform.position.z);
            Face(dx > 0f);
            CancelCurrentAttack();
            mode = Mode.Barb;
            barbPhase = BarbPhase.Antic;
            rb.velocity = new Vector2(0f, rb.velocity.y);
            StopFootsteps();
            PlayAnim("Barb Antic");
            barbPhaseEnd = now + ClipSeconds("Barb Antic", 0.33f);
            nextBarbTime = now + BarbCooldown;
            HornetSay("barb");
            CompanionModMain.Say("Companion " + (Slot + 1) + " throws a barb.");
            return true;
        }

        private void StepBarb()
        {
            rb.velocity = new Vector2(0f, rb.velocity.y);
            float now = Time.time;
            if (now < barbPhaseEnd) return;

            switch (barbPhase)
            {
                case BarbPhase.Antic:
                    SpawnBarb(barbPoint);
                    PlayAnim("Barb Throw");
                    barbPhase = BarbPhase.Throw;
                    barbPhaseEnd = now + ClipSeconds("Barb Throw", 0.22f);
                    break;

                case BarbPhase.Throw:
                    PlayAnim("Barb Recover");
                    barbPhase = BarbPhase.Recover;
                    barbPhaseEnd = now + ClipSeconds("Barb Recover", 0.33f);
                    break;

                default:
                    EndBarb();
                    break;
            }
        }

        private void EndBarb()
        {
            barbPhase = BarbPhase.None;
            if (mode == Mode.Barb) mode = Mode.Normal;
        }

        // The barb flies from her hand to the point, then the spikes come out there.
        private void SpawnBarb(Vector3 point)
        {
            GameObject barb = MakeFx("Flash Effect");
            if (barb == null) return;
            barb.name = "CompanionBarb";
            int layer = CompanionModMain.SlashLayer;
            barb.layer = layer;
            barb.transform.position = FxPosition(transform.position + new Vector3(facingRight ? 0.6f : -0.6f, 0.2f, 0f));
            barb.transform.localScale = new Vector3(facingRight ? -1f : 1f, 1f, 1f);
            barb.AddComponent<CompanionSpellMarker>();

            GameObject hit = Instantiate(qFallDamage.gameObject);
            hit.name = "BarbHit";
            hit.transform.SetParent(barb.transform, false);
            hit.layer = layer;
            foreach (Collider2D c in hit.GetComponents<Collider2D>()) DestroyImmediate(c);
            BoxCollider2D box = hit.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = new Vector2(1.6f, 3.0f);
            box.offset = new Vector2(0f, 1.5f);

            PlayMakerFSM damageFsm = FSMUtility.LocateFSM(hit, "damages_enemy");
            if (damageFsm != null)
            {
                var damage = damageFsm.FsmVariables.FindFsmInt("damageDealt");
                var direction = damageFsm.FsmVariables.FindFsmFloat("direction");
                var magnitude = damageFsm.FsmVariables.FindFsmFloat("magnitudeMult");
                if (damage != null) damage.Value = BarbDamage;
                if (direction != null) direction.Value = 90f;
                if (magnitude != null) magnitude.Value = 1f;
            }
            hit.SetActive(false);   // it is switched on when the spikes burst out

            barb.SetActive(true);
            barb.AddComponent<HornetBarbSpikes>().Begin(FxPosition(point), hit);
            HornetSfx("Barb Throw", "Throw");
        }
    }

    // The barb in flight and the spikes it makes: fly, burst (the hitbox is on), break, gone.
    public class HornetBarbSpikes : MonoBehaviour
    {
        private const float FlightTime = 0.25f;
        private const float SpikeTime = 0.55f;

        private tk2dSpriteAnimator anim;
        private GameObject hit;
        private Vector3 from, to;
        private float start;
        private int phase;

        public void Begin(Vector3 landing, GameObject hitObject)
        {
            to = landing;
            from = transform.position;
            hit = hitObject;
            start = Time.time;
            anim = GetComponent<tk2dSpriteAnimator>();
            Play("Barb Spike Antic");
        }

        private void Play(string clip)
        {
            if (anim != null && anim.GetClipByName(clip) != null) anim.Play(clip);
        }

        private void Update()
        {
            float t = Time.time - start;
            if (phase == 0)
            {
                transform.position = Vector3.Lerp(from, to, Mathf.Clamp01(t / FlightTime));
                if (t >= FlightTime)
                {
                    phase = 1;
                    transform.position = to;
                    transform.rotation = Quaternion.identity;
                    if (hit != null) hit.SetActive(true);   // the spikes burst out
                    Play("Barb Spike");
                }
            }
            else if (phase == 1 && t >= FlightTime + SpikeTime)
            {
                phase = 2;
                if (hit != null) hit.SetActive(false);
                Play("Barb Break");
                Destroy(gameObject, 0.4f);
            }
        }
    }
}
