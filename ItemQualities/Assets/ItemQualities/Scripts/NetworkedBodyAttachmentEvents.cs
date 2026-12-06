using HG;
using RoR2;
using UnityEngine;
using UnityEngine.Events;

namespace ItemQualities
{
    [RequireComponent(typeof(NetworkedBodyAttachment))]
    public sealed class NetworkedBodyAttachmentEvents : MonoBehaviour, INetworkedBodyAttachmentListener
    {
        public UnityEvent AttachedBodyDeath;

        private CharacterBody _attachedBody;
        public CharacterBody AttachedBody
        {
            get => _attachedBody;
            private set
            {
                if (ReferenceEquals(_attachedBody, value))
                {
                    return;
                }

                if (!ReferenceEquals(_attachedBody, null))
                {
                    onAttachedBodyLost(_attachedBody);
                }

                _attachedBody = value.AsValidOrNull();

                if (!ReferenceEquals(_attachedBody, null))
                {
                    onAttachedBodyDiscovered(_attachedBody);
                }
            }
        }

        private void OnDestroy()
        {
            AttachedBody = null;
        }
        
        private void onAttachedBodyLost(CharacterBody attachedBody)
        {
            attachedBody.OnBodyDeath -= onAttachedBodyDeath;
        }

        private void onAttachedBodyDiscovered(CharacterBody attachedBody)
        {
            attachedBody.OnBodyDeath += onAttachedBodyDeath;
        }

        void INetworkedBodyAttachmentListener.OnAttachedBodyDiscovered(NetworkedBodyAttachment networkedBodyAttachment, CharacterBody attachedBody)
        {
            AttachedBody = attachedBody;
        }

        private void onAttachedBodyDeath(CharacterBody body)
        {
            AttachedBodyDeath?.Invoke();
        }
    }
}
