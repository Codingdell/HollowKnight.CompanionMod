using UnityEngine;

namespace CompanionMod
{
    // 1.3.0: the stance the Knight takes before the Radiance fight. player-anims.txt showed it as two clips, played
    // while the player has no control: "Challenge Start", then "Challenge End". While the player's Knight is in it,
    // every Knight-clone companion comes out and plays the same clip beside the player. Each clip is played ONCE and the
    // companion then holds its last frame, until the player is out of the stance and the fight begins.
    public partial class CompanionController
    {
        private const string PoseStart = "Challenge Start";
        private const string PoseEnd = "Challenge End";
        private const float PoseHoldLimit = 8f;   // the longest the stance is held while the player is between its two clips

        private tk2dSpriteAnimator heroPoseAnim;
        private string poseClip;        // the stance clip this companion is holding, null when it is not in the stance
        private float poseSeenTime;     // the last time the player's Knight was seen in the stance
        private float poseStartTime;    // when this companion started the clip it holds
        private bool poseFrozen;        // a clip that loops was stopped after one round

        // The clip the player's Knight is playing if it is the boss-fight stance, otherwise null.
        private string PlayerPose()
        {
            if (IsHornet || hero == null) return null;
            if (heroPoseAnim == null) heroPoseAnim = hero.GetComponent<tk2dSpriteAnimator>();
            if (heroPoseAnim == null || heroPoseAnim.CurrentClip == null) return null;

            string clip = heroPoseAnim.CurrentClip.name;
            return clip == PoseStart || clip == PoseEnd ? clip : null;
        }

        // Plays the player's stance on this companion. True while it holds it, so the normal animation stays out of it.
        private bool MirrorPlayerPose()
        {
            if (IsHornet || hero == null || anim == null) return false;

            string clip = PlayerPose();
            if (clip != null) poseSeenTime = Time.time;
            else if (poseClip != null && !hero.acceptingInput && Time.time - poseSeenTime < PoseHoldLimit)
                clip = poseClip;   // the player is between "Challenge Start" and "Challenge End": keep standing in it

            if (clip == null || !grounded || Mathf.Abs(rb.velocity.x) > 0.5f || anim.GetClipByName(clip) == null)
            {
                poseClip = null;
                return false;
            }

            // IsPlaying turns false when a clip that plays once has ended, which restarted the stance again and again.
            // So the clip is only started when this is not the clip on the animator, or is a new one.
            bool onClip = anim.CurrentClip != null && anim.CurrentClip.name == clip;
            if (poseClip != clip || !onClip)
            {
                anim.Play(clip);
                poseClip = clip;
                poseStartTime = Time.time;
                poseFrozen = false;
                return true;
            }

            // A clip that plays once stays on its last frame by itself. One that loops is stopped after a single round.
            if (!poseFrozen)
            {
                tk2dSpriteAnimationClip c = anim.CurrentClip;
                if (c.wrapMode.ToString() != "Once" && c.fps > 0f && c.frames != null &&
                    Time.time - poseStartTime >= c.frames.Length / c.fps)
                {
                    anim.Stop();
                    poseFrozen = true;
                    CompanionModMain.Say("Companion " + (Slot + 1) + ": '" + clip + "' loops (" + c.wrapMode + "), held on one round.");
                }
            }
            return true;
        }
    }
}
