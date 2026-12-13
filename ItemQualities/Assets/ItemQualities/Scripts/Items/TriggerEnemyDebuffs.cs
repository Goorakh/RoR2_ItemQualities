using ItemQualities.Utilities;
using ItemQualities.Utilities.Extensions;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using RoR2;
using RoR2.Orbs;
using System;
using UnityEngine;

namespace ItemQualities.Items
{
    internal static class TriggerEnemyDebuffs
    {
        [SystemInitializer]
        private static void Init()
        {
            IL.RoR2.CharacterBody.TriggerEnemyDebuffs += CharacterBody_TriggerEnemyDebuffs;
        }

        private static void CharacterBody_TriggerEnemyDebuffs(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            if (!c.TryFindNext(out ILCursor[] foundCursors,
                               x => x.MatchCallOrCallvirt<CharacterBody>(nameof(CharacterBody.GetBuffCount)),
                               x => x.MatchCallOrCallvirt(StaticReflectionCache.List<VineOrb.SplitDebuffInformation>.Add)))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            c.Goto(foundCursors[1].Next, MoveType.Before);
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<VineOrb.SplitDebuffInformation, CharacterBody, VineOrb.SplitDebuffInformation>>(modifySplitDebuffInfo);

            static VineOrb.SplitDebuffInformation modifySplitDebuffInfo(VineOrb.SplitDebuffInformation splitDebuffInfo, CharacterBody body)
            {
                const float MaxDebuffDuration = 30f;
                if (splitDebuffInfo.duration < MaxDebuffDuration)
                {
                    Inventory inventory = body ? body.inventory : null;
                    if (inventory)
                    {
                        ItemQualityCounts triggerEnemyDebuffs = inventory.GetItemCountsEffective(ItemQualitiesContent.ItemQualityGroups.TriggerEnemyDebuffs);

                        if (triggerEnemyDebuffs.TotalQualityCount > 0)
                        {
                            float durationMultiplierAdd = (0.40f * triggerEnemyDebuffs.UncommonCount) +
                                                          (0.75f * triggerEnemyDebuffs.RareCount) +
                                                          (1.25f * triggerEnemyDebuffs.EpicCount) +
                                                          (1.50f * triggerEnemyDebuffs.LegendaryCount);

                            float durationMultiplier = 1f + durationMultiplierAdd;

                            splitDebuffInfo.duration = Mathf.Min(MaxDebuffDuration, splitDebuffInfo.duration * durationMultiplier);
                        }
                    }
                }

                return splitDebuffInfo;
            }
        }
    }
}
