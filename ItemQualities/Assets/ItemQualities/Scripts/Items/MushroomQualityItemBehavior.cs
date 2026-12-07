using AK.Wwise;
using EntityStates;
using EntityStates.MushroomShield;
using HG;
using HG.Coroutines;
using ItemQualities.ContentManagement;
using ItemQualities.Utilities;
using ItemQualities.Utilities.Extensions;
using R2API;
using RoR2;
using RoR2.Projectile;
using RoR2BepInExPack.GameAssetPathsBetter;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Networking;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace ItemQualities.Items
{
    public sealed class MushroomQualityItemBehavior : QualityItemBodyBehavior, IBodyBehaviorFixedUpdate
    {
        private static DeployableSlot _mushroomBubbleDeployableSlot = DeployableSlot.None;

        private static GameObject _bubbleShieldPrefab;

        private static int getMushroomBubbleLimit(CharacterMaster master, int deployableCountMultiplier)
        {
            return 1;
        }

        [SystemInitializer]
        private static void Init()
        {
            _mushroomBubbleDeployableSlot = DeployableAPI.RegisterDeployableSlot(getMushroomBubbleLimit);
        }

        [ContentInitializer]
        private static IEnumerator LoadContent(ContentInitializerArgs args)
        {
            AsyncOperationHandle<GameObject> bubbleShieldLoad = AddressableUtil.LoadTempAssetAsync<GameObject>(RoR2_Base_Engi.EngiBubbleShield_prefab);
            AsyncOperationHandle<GameObject> engiBodyLoad = AddressableUtil.LoadTempAssetAsync<GameObject>(RoR2_Base_Engi.EngiBody_prefab);

            ParallelProgressCoroutine prefabsLoadCoroutine = new ParallelProgressCoroutine(args.ProgressReceiver);
            prefabsLoadCoroutine.Add(bubbleShieldLoad);
            prefabsLoadCoroutine.Add(engiBodyLoad);

            yield return prefabsLoadCoroutine;

            if (!bubbleShieldLoad.AssertLoaded())
            {
                yield break;
            }

            _bubbleShieldPrefab = bubbleShieldLoad.Result.InstantiateClone("MushroomShield");
            Destroy(_bubbleShieldPrefab.GetComponent<ApplyTorqueOnStart>());
            Destroy(_bubbleShieldPrefab.GetComponent<ProjectileStickOnImpact>());
            Destroy(_bubbleShieldPrefab.GetComponent<ProjectileController>());
            Destroy(_bubbleShieldPrefab.GetComponent<ProjectileDamage>());
            Destroy(_bubbleShieldPrefab.GetComponent<ProjectileNetworkTransform>());
            Destroy(_bubbleShieldPrefab.GetComponent<ProjectileSimple>());
            Destroy(_bubbleShieldPrefab.GetComponent<Rigidbody>());

            if (!_bubbleShieldPrefab.ExpectComponent(out EntityStateMachine stateMachine))
            {
                yield break;
            }

            SerializableEntityStateType mushroomBubbleDeploy = new SerializableEntityStateType(typeof(MushroomBubbleDeploy));
            stateMachine.initialStateType = mushroomBubbleDeploy;
            stateMachine.mainStateType = mushroomBubbleDeploy;

            ChildLocator childLocator = _bubbleShieldPrefab.GetComponent<ChildLocator>();
            if (childLocator)
            {
                Transform child = childLocator.FindChild("Bubble");
                if (!child)
                {
                    Log.Error("Failed to find child in MushroomShield");
                    yield break;
                }

                child.gameObject.SetActive(true);
            }

            if (_bubbleShieldPrefab.TryGetComponent(out BeginRapidlyActivatingAndDeactivating blinkController))
            {
                blinkController.enabled = false;
            }

            if (_bubbleShieldPrefab.TryGetComponent(out CharacterBody bubbleShieldBody))
            {
                bubbleShieldBody.doNotReassignToTeamBasedCollisionLayer = true;
            }

            Deployable deployable = _bubbleShieldPrefab.EnsureComponent<Deployable>();

            _bubbleShieldPrefab.AddComponent<GenericOwnership>();

            MushroomBubbleController mushroomBubbleController = _bubbleShieldPrefab.AddComponent<MushroomBubbleController>();

            deployable.onUndeploy ??= new UnityEvent();
            deployable.onUndeploy.AddPersistentListener(mushroomBubbleController.UndeployImmediate);

            IgnoredCollisionsProvider ignoredCollisionsProvider = _bubbleShieldPrefab.AddComponent<IgnoredCollisionsProvider>();
            ignoredCollisionsProvider.Colliders = _bubbleShieldPrefab.GetComponentsInChildren<Collider>(true);

            Bank engiBank = null;
            if (engiBodyLoad.Status == AsyncOperationStatus.Succeeded && engiBodyLoad.Result)
            {
                if (engiBodyLoad.Result.TryGetComponent(out AkBank engiBodyBank))
                {
                    engiBank = engiBodyBank.data;
                }
            }

            if (engiBank != null)
            {
                AkBank shieldBank = _bubbleShieldPrefab.AddComponent<AkBank>();
                shieldBank.data = engiBank;
                shieldBank.triggerList = new List<int> { AkTriggerHandler.ON_ENABLE_TRIGGER_ID };
                shieldBank.unloadTriggerList = new List<int> { AkTriggerHandler.ON_DISABLE_TRIGGER_ID };
            }
            else
            {
                Log.Warning("Failed to load engineer sound bank");
            }

            args.ContentPack.networkedObjectPrefabs.Add(_bubbleShieldPrefab);
            args.ContentPack.bodyPrefabs.Add(_bubbleShieldPrefab);
        }

        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Server)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.Mushroom;

        private MushroomBubbleController _shieldInstance;

        public void FixedUpdate(float delta)
        {
            if (body && body.notMovingStopwatch >= 0.6f && body.healthComponent && body.healthComponent.alive)
            {
                if (!_shieldInstance)
                {
                    GameObject shieldObj = Instantiate(_bubbleShieldPrefab, body.transform.position, Quaternion.identity);
                    shieldObj.GetComponent<GenericOwnership>().ownerObject = body.gameObject;

                    if (body.master)
                    {
                        Deployable deployable = shieldObj.GetComponent<Deployable>();
                        body.master.AddDeployable(deployable, _mushroomBubbleDeployableSlot);
                    }

                    _shieldInstance = shieldObj.GetComponent<MushroomBubbleController>();

                    NetworkServer.Spawn(shieldObj);
                }
            }
            else if (_shieldInstance)
            {
                _shieldInstance.Undeploy();
                _shieldInstance = null;
            }
        }

        protected override void OnDisable()
        {
            if (_shieldInstance)
            {
                _shieldInstance.UndeployImmediate();
            }

            _shieldInstance = null;
        }
    }
}
