using HutongGames.PlayMaker;
using UnityEngine;

namespace CompanionMod
{
    // Put on a spell object that is not a child of the companion (the fireball), so the hit guards in
    // CompanionModMain still recognise it: its hits give the real Knight no soul and no recoil.
    public class CompanionSpellMarker : MonoBehaviour
    {
    }

    // Vengeful Spirit / Shade Soul projectile. The Knight's own fireball reads the real Knight's facing,
    // so the companion shoots this copy instead. It uses the same sprites and a cloned "damages_enemy"
    // hitbox, flies straight, passes through enemies and bursts on walls.
    public class CompanionFireball : MonoBehaviour
    {
        private const int WallMask = 1 << 8;

        private tk2dSpriteAnimator anim;
        private Rigidbody2D body;
        private GameObject hitbox;
        private int direction;
        private float speed;
        private float life;
        private float radius;
        private string ballClip;
        private string impactClip;
        private bool dying;

        public void Launch(int dir, float flySpeed, float lifetime, float wallRadius,
                           string flyingClip, string wallImpactClip, GameObject hitObject)
        {
            direction = dir;
            speed = flySpeed;
            life = lifetime;
            radius = wallRadius;
            ballClip = flyingClip;
            impactClip = wallImpactClip;
            hitbox = hitObject;

            body = GetComponent<Rigidbody2D>();
            anim = GetComponent<tk2dSpriteAnimator>();
            if (anim != null && !string.IsNullOrEmpty(ballClip) && anim.GetClipByName(ballClip) != null)
            {
                anim.AnimationCompleted = OnClipDone;
                anim.Play(ballClip);
            }

            if (body != null) body.velocity = new Vector2(direction * speed, 0f);
        }

        private void OnClipDone(tk2dSpriteAnimator a, tk2dSpriteAnimationClip clip)
        {
            // Keep the flying clip going even if it is not set to loop.
            if (!dying && clip != null && clip.name == ballClip) a.Play(ballClip);
        }

        private void FixedUpdate()
        {
            if (dying) return;

            life -= Time.fixedDeltaTime;
            if (life <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            Vector2 pos = transform.position;
            float reach = speed * Time.fixedDeltaTime + radius;
            RaycastHit2D hit = Physics2D.Raycast(pos, new Vector2(direction, 0f), reach, WallMask);
            if (hit.collider != null && !hit.collider.isTrigger) Burst();
        }

        private void Burst()
        {
            dying = true;
            if (body != null) body.velocity = Vector2.zero;
            if (hitbox != null) hitbox.SetActive(false);

            float wait = 0.4f;
            if (anim != null && !string.IsNullOrEmpty(impactClip))
            {
                tk2dSpriteAnimationClip clip = anim.GetClipByName(impactClip);
                if (clip != null && clip.fps > 0f && clip.frames != null)
                {
                    anim.AnimationCompleted = null;
                    anim.Play(impactClip);
                    wait = (float)clip.frames.Length / clip.fps + 0.05f;
                }
            }
            Destroy(gameObject, wait);
        }
    }
}
