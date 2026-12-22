using HutongGames.PlayMaker;
using UnityEngine;

namespace CompanionMod
{
    // Replacement for HeroBox: same damage checks, but the only effect is a stagger.
    public class CompanionHurtbox : MonoBehaviour
    {
        public CompanionController Owner;

        private void OnTriggerEnter2D(Collider2D other)
        {
            Check(other);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            Check(other);
        }

        private void Check(Collider2D other)
        {
            if (Owner == null || HeroBox.inactive) return;

            GameObject go = other.gameObject;
            int damage;
            int hazard;

            if (FSMUtility.ContainsFSM(go, "damages_hero"))
            {
                PlayMakerFSM fsm = FSMUtility.LocateFSM(go, "damages_hero");
                damage = FSMUtility.GetInt(fsm, "damageDealt");
                hazard = FSMUtility.GetInt(fsm, "hazardType");
            }
            else
            {
                DamageHero dh = go.GetComponent<DamageHero>();
                if (dh == null) return;
                damage = dh.damageDealt;
                hazard = dh.hazardType;
            }

            // 0/1 = normal enemy hits. Higher types are spikes, acid, lava and pits: ignored.
            if (damage <= 0 || hazard > 1) return;

            if (Owner.Stagger(go.transform.position.x > transform.position.x)) Owner.TakeDamage(damage);
        }
    }
}
