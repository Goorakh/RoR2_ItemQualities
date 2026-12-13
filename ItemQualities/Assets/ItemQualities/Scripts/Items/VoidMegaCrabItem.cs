using ItemQualities.Utilities.Extensions;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using RoR2;
using System;

namespace ItemQualities.Items
{
    internal static class VoidMegaCrabItem
    {
        [SystemInitializer]
        private static void Init()
        {
            IL.RoR2.VoidMegaCrabItemBehavior.FixedUpdate += VoidMegaCrabItemBehavior_FixedUpdate;
            On.RoR2.VoidMegaCrabItemBehavior.OnMasterSpawned += VoidMegaCrabItemBehavior_OnMasterSpawned;
        }

        private static void VoidMegaCrabItemBehavior_FixedUpdate(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            if (!c.TryFindNext(out ILCursor[] foundCursors,
                               x => x.MatchCallOrCallvirt<CharacterMaster>(nameof(CharacterMaster.IsDeployableLimited)),
                               x => x.MatchLdfld<VoidMegaCrabItemBehavior>(nameof(VoidMegaCrabItemBehavior.spawnTimer)),
                               x => x.MatchDiv()))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            c.Goto(foundCursors[2].Next, MoveType.Before); // div

            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<float, VoidMegaCrabItemBehavior, float>>(getSpawnRate);

            static float getSpawnRate(float spawnRate, VoidMegaCrabItemBehavior itemBehavior)
            {
                CharacterBody body = itemBehavior ? itemBehavior.body : null;
                Inventory inventory = body ? body.inventory : null;

                if (inventory)
                {
                    ItemQualityCounts voidMegaCrabItem = inventory.GetItemCountsEffective(ItemQualitiesContent.ItemQualityGroups.VoidMegaCrabItem);
                    if (voidMegaCrabItem.TotalQualityCount > 0)
                    {
                        spawnRate += (0.5f * voidMegaCrabItem.UncommonCount) +
                                     (1.0f * voidMegaCrabItem.RareCount) +
                                     (1.5f * voidMegaCrabItem.EpicCount) +
                                     (2.5f * voidMegaCrabItem.LegendaryCount);
                    }
                }

                return spawnRate;
            }
        }

        private static void VoidMegaCrabItemBehavior_OnMasterSpawned(On.RoR2.VoidMegaCrabItemBehavior.orig_OnMasterSpawned orig, VoidMegaCrabItemBehavior self, SpawnCard.SpawnResult spawnResult)
        {
            orig(self, spawnResult);

            if (!spawnResult.success || !spawnResult.spawnedInstance.TryGetComponent(out CharacterMaster spawnedMaster))
                return;

            CharacterBody summonerBody = self ? self.body : null;
            Inventory summonerInventory = summonerBody ? summonerBody.inventory : null;
            if (!summonerInventory)
                return;

            ItemQualityCounts voidMegaCrabItem = summonerInventory.GetItemCountsEffective(ItemQualitiesContent.ItemQualityGroups.VoidMegaCrabItem);
            if (voidMegaCrabItem.TotalQualityCount > 0)
            {
                int damageBoostAmount = (5 * voidMegaCrabItem.UncommonCount) +
                                        (8 * voidMegaCrabItem.RareCount) +
                                        (10 * voidMegaCrabItem.EpicCount) +
                                        (25 * voidMegaCrabItem.LegendaryCount);

                spawnedMaster.inventory.GiveItemPermanent(RoR2Content.Items.BoostDamage, damageBoostAmount);
                spawnedMaster.inventory.GiveItemPermanent(ItemQualitiesContent.ItemQualityGroups.QualityTier.GetItemIndex(voidMegaCrabItem.HighestQuality));
            }
        }
    }
}
