using HG;
using RoR2;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace ItemQualities
{
    internal static class AkDefaultAudioListenerObserver
    {
        private static int _observerEnabledCounterInternal;
        public static int observerEnabledCounter
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _observerEnabledCounterInternal;
            set
            {
                if (_observerEnabledCounterInternal == value)
                {
                    return;
                }

                bool wasEnabled = _observerEnabledCounterInternal > 0;
                _observerEnabledCounterInternal = value;
                bool isEnabled = _observerEnabledCounterInternal > 0;

                if (wasEnabled != isEnabled)
                {
                    if (isEnabled)
                    {
                        ListUtils.CloneTo(AkAudioListener.DefaultListeners.ListenerList, _lastObservedAudioListeners);
                        RoR2Application.onFixedUpdate += RefreshObservedAudioListeners;

                        Log.Debug("AkAudioListener observer enabled");
                    }
                    else
                    {
                        _lastObservedAudioListeners.Clear();

                        RoR2Application.onFixedUpdate -= RefreshObservedAudioListeners;

                        Log.Debug("AkAudioListener observer disabled");
                    }
                }
            }
        }

        public static event Action<AkAudioListener> _onListenerDiscovered;
        public static event Action<AkAudioListener> onListenerDiscovered
        {
            add
            {
                bool hadListener = _onListenerDiscovered != null;
                _onListenerDiscovered += value;
                bool hasListener = _onListenerDiscovered != null;

                if (!hadListener && hasListener)
                {
                    observerEnabledCounter++;
                }
            }
            remove
            {
                bool hadListener = _onListenerDiscovered != null;
                _onListenerDiscovered -= value;
                bool hasListener = _onListenerDiscovered != null;

                if (hadListener && !hasListener)
                {
                    observerEnabledCounter--;
                }
            }
        }

        private static readonly List<AkAudioListener> _lastObservedAudioListeners = new List<AkAudioListener>(16);

        private static void RefreshObservedAudioListeners()
        {
            using var _0 = ListPool<AkAudioListener>.RentCollection(out List<AkAudioListener> discoveredListeners);
            using var _1 = ListPool<AkAudioListener>.RentCollection(out List<AkAudioListener> lostListeners);

            ListUtils.FindExclusiveEntriesByReference(AkAudioListener.DefaultListeners.ListenerList, _lastObservedAudioListeners, discoveredListeners, lostListeners);

            foreach (AkAudioListener listener in discoveredListeners)
            {
                Log.Debug($"Discovered listener: {listener}");
                _onListenerDiscovered?.Invoke(listener);
            }

            ListUtils.CloneTo(AkAudioListener.DefaultListeners.ListenerList, _lastObservedAudioListeners);
        }
    }
}
