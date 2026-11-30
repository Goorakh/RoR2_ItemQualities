using RoR2;
using UnityEngine;

namespace ItemQualities
{
    public sealed class SimplePlaySoundOnEnable : MonoBehaviour
    {
        public string soundEventName;

        private void OnEnable()
        {
            Util.PlaySound(soundEventName, gameObject);
        }
    }
}
