using RoR2;
using UnityEngine;

namespace ItemQualities
{
    public sealed class SimplePlaySoundOnEnable : MonoBehaviour
    {
        public string soundEventName;

        public float attackSpeedRTPC = -1f;

        private void OnEnable()
        {
            if (attackSpeedRTPC > 0f)
            {
                Util.PlayAttackSpeedSound(soundEventName, gameObject, attackSpeedRTPC);
            }
            else
            {
                Util.PlaySound(soundEventName, gameObject);
            }
        }
    }
}
