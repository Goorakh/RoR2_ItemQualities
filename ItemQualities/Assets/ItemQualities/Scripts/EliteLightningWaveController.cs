using HG;
using RoR2;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Networking;

namespace ItemQualities
{
    public sealed class EliteLightningWaveController : NetworkBehaviour
    {
        [Min(0f)]
        [SyncVar]
        public float maxRadius;

        [Min(0f)]
        [SyncVar]
        public float speed;

        public AnimationCurve pulseCurve;

        public TeamFilter teamFilter;

        public bool invertTeamFilter;

        public Transform rangeIndicator;

        public BuffDef pulseBuff;

        [Min(0f)]
        [SyncVar]
        public float pulseBuffDuration;

        public UnityEvent onPulseEnd;

        [SyncVar]
        private float serverStartTime;

        private float clientAge;

        private float currentRadius;

        private List<CharacterBody> hitBodies;

        private bool pulseEndedLocally;

        private void Awake()
        {
            if (NetworkServer.active)
            {
                serverStartTime = PlatformSystems.networkManager.serverFixedTime;
            }

            hitBodies = ListPool<CharacterBody>.RentCollection();
        }

        private void OnDestroy()
        {
            hitBodies = ListPool<CharacterBody>.ReturnCollection(hitBodies);
        }

        private void FixedUpdate()
        {
            clientAge += Time.fixedDeltaTime;
            float serverAge = PlatformSystems.networkManager.serverFixedTime - serverStartTime;

            // Catch up over time rather than snapping to server time immediately
            float age = Mathf.Lerp(clientAge, serverAge, Mathf.Clamp01(clientAge / 2f));

            float totalDuration = maxRadius / speed;
            float normalizedRadius = pulseCurve.Evaluate(age / totalDuration);
            float radius = maxRadius * normalizedRadius;

            currentRadius = radius;
            rangeIndicator.localScale = new Vector3(currentRadius, currentRadius, currentRadius);

            if (invertTeamFilter)
            {
                foreach (CharacterBody body in CharacterBody.readOnlyInstancesList)
                {
                    TeamIndex teamIndex = body.teamComponent.teamIndex;
                    switch (teamIndex)
                    {
                        case TeamIndex.None:
                        case TeamIndex.Neutral:
                            continue;
                    }

                    if (teamIndex != teamFilter.teamIndex)
                    {
                        checkBody(body);
                    }
                }
            }
            else
            {
                foreach (TeamComponent teamComponent in TeamComponent.GetTeamMembers(teamFilter.teamIndex))
                {
                    if (teamComponent.body)
                    {
                        checkBody(teamComponent.body);
                    }
                }
            }

            if (normalizedRadius >= 1f)
            {
                if (!pulseEndedLocally)
                {
                    pulseEndedLocally = true;
                    onPulseEnd.Invoke();
                }
            }
        }

        private void checkBody(CharacterBody body)
        {
            if (!body.hasEffectiveAuthority)
            {
                // Only process bodies we have authority over, lets each body decide for themselves if the pulse hit them or not
                return;
            }

            float sqrDistance = (body.corePosition - transform.position).sqrMagnitude;
            if (sqrDistance > currentRadius * currentRadius)
            {
                return;
            }

            if (!hitBodies.Contains(body))
            {
                hitBodies.Add(body);

                onPulseHitAuthority(body);
            }
        }

        private void onPulseHitAuthority(CharacterBody body)
        {
            if (isBodyGrounded(body))
            {
                body.AddTimedBuffAuthority(pulseBuff.buffIndex, pulseBuffDuration);
            }
        }

        private static bool isBodyGrounded(CharacterBody body)
        {
            if (body.characterMotor)
            {
                // If its a character motor, don't do any additional collision overlap changes, jumping always being safe feels better.
                return body.characterMotor.isGrounded;
            }

            // For bodies without a motor, check if they're near the ground
            if (Util.CharacterRaycast(body.gameObject, new Ray(body.corePosition, Vector3.down), out _, Mathf.Max(1f, body.radius + 0.1f), LayerIndex.world.mask, QueryTriggerInteraction.Ignore))
            {
                return true;
            }

            return false;
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Color.white;
            Gizmos.DrawWireSphere(Vector3.zero, maxRadius);
        }
#endif
    }
}
