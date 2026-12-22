using UnityEngine;

namespace CompanionMod
{
    // 1.3.0: a companion that hangs in the air without moving (reported for Hornet after leaving a save and coming back:
    // she stayed in her falling pose for the rest of the fight). Two things are done about it:
    //  - after a third of a second of hanging still, the animation stops showing the fall and shows standing instead,
    //    so even if something else is off she does not look like she is falling;
    //  - after a second the cause is written to ModLog.txt once, and the gravity is put back to normal if it was not.
    public partial class CompanionController
    {
        private float floatSince = -1f;
        private bool floatLogged;

        // True once the companion has hung in the air without moving up or down for a third of a second.
        private bool HangingStill
        {
            get { return floatSince >= 0f && Time.time - floatSince > 0.33f; }
        }

        private float poseStuckSince = -1f;
        private bool poseLogged;

        // Hornet only: standing on the ground but still showing her jump or fall pose. She goes back to Idle by herself,
        // and what the animator was doing is written to ModLog.txt once.
        private void TrackStuckPose()
        {
            bool stuck = IsHornet && anim != null && grounded && mode == Mode.Normal && !attacking && !wallSliding &&
                         (CurrentIs("Jump") || CurrentIs("Fall"));
            if (!stuck)
            {
                poseStuckSince = -1f;
                return;
            }
            if (poseStuckSince < 0f)
            {
                poseStuckSince = Time.time;
                return;
            }
            if (Time.time - poseStuckSince < 0.5f) return;

            if (!poseLogged)
            {
                poseLogged = true;
                CompanionModMain.Say("Companion " + (Slot + 1) + " (Hornet) stood on the ground in her " + anim.CurrentClip.name +
                                     " pose for half a second: animator enabled " + anim.enabled + ", visual active " +
                                     (hornetVisual != null && hornetVisual.activeInHierarchy) + ", visual y " +
                                     (hornetVisual != null ? hornetVisual.transform.localPosition.y.ToString("0.00") : "?") +
                                     ", moving " + rb.velocity + ". Back to Idle.");
            }
            if (anim.GetClipByName("Idle") != null) anim.Play("Idle");
            poseStuckSince = -1f;
        }

        private void TrackFloat()
        {
            TrackStuckPose();
            bool still = mode == Mode.Normal && !attacking && !grounded && !wallSliding && !jumping &&
                         !doubleJumping && !bouncing && Mathf.Abs(rb.velocity.y) < 0.05f;
            if (!still)
            {
                floatSince = -1f;
                floatLogged = false;
                return;
            }
            if (floatSince < 0f)
            {
                floatSince = Time.time;
                return;
            }
            if (Time.time - floatSince < 1f) return;

            bool gravityWrong = Mathf.Abs(rb.gravityScale - gravity) > 0.01f;
            if (!floatLogged)
            {
                floatLogged = true;
                RaycastHit2D below = Physics2D.Raycast(new Vector2(body.bounds.center.x, body.bounds.min.y), Vector2.down, 5f, TerrainMask);
                GameManager gm = GameManager.instance;
                CompanionModMain.Say("Companion " + (Slot + 1) + (IsHornet ? " (Hornet)" : "") + " is hanging in the air in " +
                                     (gm != null ? gm.sceneName : "?") + ": gravity " + rb.gravityScale.ToString("0.00") +
                                     " (should be " + gravity.ToString("0.00") + "), body " + rb.bodyType + ", simulated " + rb.simulated +
                                     ", feet at y " + body.bounds.min.y.ToString("0.00") + ", ground below " +
                                     (below.collider != null ? below.distance.ToString("0.00") + " away (" + below.collider.name + ")" : "none within 5") +
                                     ", velocity " + rb.velocity + ", clip " + (anim != null && anim.CurrentClip != null ? anim.CurrentClip.name : "none") +
                                     (IsHornet && hornetVisual != null ? ", Hornet visual y " + hornetVisual.transform.localPosition.y.ToString("0.00") : "") + ".");
            }
            if (gravityWrong) rb.gravityScale = gravity;
            if (rb.bodyType != RigidbodyType2D.Dynamic) rb.bodyType = RigidbodyType2D.Dynamic;
        }
    }
}
