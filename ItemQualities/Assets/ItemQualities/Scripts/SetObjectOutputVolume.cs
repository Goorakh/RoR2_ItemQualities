using System;
using UnityEngine;

namespace ItemQualities
{
    public sealed class SetObjectOutputVolume : MonoBehaviour
    {
        [Range(0f, 16f)]
        public float volume = 1f;

        private ulong _akObjectId = AkSoundEngine.AK_INVALID_GAME_OBJECT;

        private void Start()
        {
            _akObjectId = AkSoundEngine.GetAkGameObjectID(gameObject);

            foreach (AkAudioListener listener in AkAudioListener.DefaultListeners.ListenerList)
            {
                setVolumeForListener(listener);
            }

            AkDefaultAudioListenerObserver.onListenerDiscovered += setVolumeForListener;
        }

        private void OnDestroy()
        {
            AkDefaultAudioListenerObserver.onListenerDiscovered -= setVolumeForListener;
        }

        private void setVolumeForListener(AkAudioListener audioListener)
        {
            AkSoundEngine.SetGameObjectOutputBusVolume(_akObjectId, audioListener.GetAkGameObjectID(), volume);
        }
    }
}
