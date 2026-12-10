using RoR2;
using System;
using System.Collections.Generic;

namespace ItemQualities.Items
{
    public sealed class DronesDropDynamiteQualityItemBehavior : QualityItemBodyBehavior
    {
        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Server)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.DronesDropDynamite;

        private readonly HashSet<MinionInfo> _trackedMinions = new HashSet<MinionInfo>();

        private QualityTier prevDroneLieutenantQualityTier = QualityTier.None;

        protected override void OnEnable()
        {
            prevDroneLieutenantQualityTier = QualityTier.None;
            setDroneLieutenantQualityTier(stacks.HighestQuality);

            MinionOwnership.onMinionOwnerChangedGlobal += onMinionOwnerChangedGlobal;

            if (body.master)
            {
                MinionOwnership.MinionGroup minionGroup = MinionOwnership.MinionGroup.FindGroup(body.master.netId);
                if (minionGroup != null)
                {
                    _trackedMinions.EnsureCapacity(minionGroup.memberCount);

                    for (int i = 0; i < minionGroup.memberCount; i++)
                    {
                        MinionOwnership minion = minionGroup.members[i];
                        if (minion)
                        {
                            MinionInfo minionInfo = new MinionInfo(minion);
                            if (_trackedMinions.Add(minionInfo))
                            {
                                onMinionEnter(minionInfo);
                            }
                        }
                    }
                }
            }
        }

        protected override void OnDisable()
        {
            MinionOwnership.onMinionOwnerChangedGlobal -= onMinionOwnerChangedGlobal;

            foreach (MinionInfo minion in _trackedMinions)
            {
                onMinionExit(minion);
            }

            _trackedMinions.Clear();

            setDroneLieutenantQualityTier(QualityTier.None);
        }

        protected override void OnStacksChanged()
        {
            setDroneLieutenantQualityTier(stacks.HighestQuality);
        }

        private void onMinionOwnerChangedGlobal(MinionOwnership minionOwnership)
        {
            MinionInfo minionInfo = new MinionInfo(minionOwnership);
            if (body.master && ReferenceEquals(minionOwnership.ownerMaster, body.master))
            {
                if (_trackedMinions.Add(minionInfo))
                {
                    onMinionEnter(minionInfo);
                }
            }
            else
            {
                if (_trackedMinions.Remove(minionInfo))
                {
                    onMinionExit(minionInfo);
                }
            }
        }

        private void onMinionEnter(MinionInfo minion)
        {
            if (minion.Inventory)
            {
                minion.Inventory.GiveItemPermanent(ItemQualitiesContent.Items.DronesDropDynamiteQualityDroneItem);
            }
        }

        private void onMinionExit(MinionInfo minion)
        {
            if (minion.Inventory)
            {
                minion.Inventory.RemoveItemPermanent(ItemQualitiesContent.Items.DronesDropDynamiteQualityDroneItem);
            }
        }
        private void setDroneLieutenantQualityTier(QualityTier qualityTier)
        {
            if (prevDroneLieutenantQualityTier == qualityTier)
                return;

            ItemIndex fromItemIndex = ItemQualitiesContent.ItemQualityGroups.QualityTier.GetItemIndex(prevDroneLieutenantQualityTier);
            ItemIndex toItemIndex = ItemQualitiesContent.ItemQualityGroups.QualityTier.GetItemIndex(qualityTier);

            if (body.master.deployablesList != null)
            {
                foreach (DeployableInfo deployableInfo in body.master.deployablesList)
                {
                    if (deployableInfo.slot == DeployableSlot.DroneDynamiteDrone &&
                        deployableInfo.deployable &&
                        deployableInfo.deployable.TryGetComponent(out CharacterBody droneLieutenantBody) &&
                        droneLieutenantBody.inventory)
                    {
                        if (fromItemIndex != ItemIndex.None)
                        {
                            new Inventory.ItemTransformation
                            {
                                originalItemIndex = fromItemIndex,
                                newItemIndex = toItemIndex,
                                minToTransform = 1,
                                maxToTransform = 1,
                                allowWhenDisabled = true,
                                transformationType = ItemTransformationTypeIndex.None,
                            }.TryTransform(droneLieutenantBody.inventory, out _);
                        }
                        else
                        {
                            droneLieutenantBody.inventory.GiveItemPermanent(toItemIndex);
                        }
                    }
                }
            }

            prevDroneLieutenantQualityTier = qualityTier;
        }

        private sealed class MinionInfo : IEquatable<MinionInfo>
        {
            public MinionOwnership Ownership { get; }

            public CharacterMaster Master { get; }

            public Inventory Inventory { get; }

            public MinionInfo(MinionOwnership minion)
            {
                Ownership = minion;
                Master = Ownership ? Ownership.GetComponent<CharacterMaster>() : null;
                Inventory = Master ? Master.inventory : (Ownership ? Ownership.GetComponent<Inventory>() : null);
            }

            public bool Equals(MinionInfo other)
            {
                return Ownership == other.Ownership;
            }
        }
    }
}
