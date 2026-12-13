using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace ItemQualities
{
    [RequireComponent(typeof(GenericOwnership))]
    public sealed class EliteLighthingPulseController : MonoBehaviour
    {
        [Header("Warning")]

        [Min(0f)]
        public float warnDuration;

        public GameObject warnEffectPrefab;

        [Header("Pulse")]

        [Min(0f)]
        public float pulseRange;

        [Min(0f)]
        public float pulseSpeed;

        [Min(0f)]
        public float pulseBuffDuration;

        private GenericOwnership ownership;

        private OwnerInfo owner;
        private struct OwnerInfo
        {
            public readonly GameObject gameObject;
            public readonly CharacterBody characterBody;
            public float bodyRadius;
            public TeamIndex bodyTeam;

            public OwnerInfo(GameObject gameObject)
            {
                bool hasObject = gameObject;
                this.gameObject = gameObject;
                characterBody = hasObject ? gameObject.GetComponent<CharacterBody>() : null;
                bool hasBody = characterBody;
                bodyRadius = hasBody ? characterBody.radius : 1f;
                bodyTeam = hasObject ? TeamComponent.GetObjectTeam(gameObject) : TeamIndex.None;
            }
        }

        private float warnTimer;

        private void Awake()
        {
            if (!NetworkServer.active)
            {
                Log.Warning("Enabled on client");
                enabled = false;
                return;
            }

            ownership = GetComponent<GenericOwnership>();
            ownership.onOwnerChanged += onOwnerChanged;

            if (ownership.ownerObject)
            {
                onOwnerChanged(ownership.ownerObject);
            }
        }

        private void Start()
        {
            if (warnEffectPrefab)
            {
                EffectData pulseWarningEffectData = new EffectData
                {
                    origin = transform.position,
                    scale = owner.bodyRadius + 3f
                };

                if (owner.gameObject)
                {
                    pulseWarningEffectData.SetNetworkedObjectReference(owner.gameObject);
                }

                EffectManager.SpawnEffect(warnEffectPrefab, pulseWarningEffectData, true);
            }
        }

        private void onOwnerChanged(GameObject ownerObject)
        {
            owner = new OwnerInfo(ownerObject);
        }

        private void FixedUpdate()
        {
            if (owner.characterBody)
            {
                transform.position = owner.characterBody.corePosition;

                owner.bodyRadius = owner.characterBody.radius;
                owner.bodyTeam = owner.characterBody.teamComponent.teamIndex;
            }

            warnTimer += Time.fixedDeltaTime;
            if (warnTimer >= warnDuration)
            {
                EffectManager.SpawnEffect(CharacterBody.CommonAssets.shockDamagePulseEffect, new EffectData
                {
                    origin = transform.position,
                    scale = owner.bodyRadius
                }, true);

                GameObject waveObj = Instantiate(ItemQualitiesContent.NetworkedPrefabs.EliteLightningWave, transform.position, Quaternion.identity);

                EliteLightningWaveController waveController = waveObj.GetComponent<EliteLightningWaveController>();
                waveController.maxRadius = pulseRange;

                waveController.speed = pulseSpeed;
                waveController.pulseBuffDuration = pulseBuffDuration;

                waveObj.GetComponent<TeamFilter>().teamIndex = owner.bodyTeam;

                NetworkServer.Spawn(waveObj);

                Destroy(gameObject);
            }
        }
    }
}
