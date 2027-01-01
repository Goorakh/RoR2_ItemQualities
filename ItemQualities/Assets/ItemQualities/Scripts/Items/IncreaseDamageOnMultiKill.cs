using ItemQualities.Utilities.Extensions;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using RoR2;
using System;
using UnityEngine;

namespace ItemQualities.Items
{
    internal static class IncreaseDamageOnMultiKill
    {
        [SystemInitializer]
        private static void Init()
        {
            IL.RoR2.CharacterBody.AddIncreasedDamageMultiKillTime += CharacterBody_AddIncreasedDamageMultiKillTime;
            IL.RoR2.IncreaseDamageOnMultiKillItemDisplayUpdater.UpdateKillCounterText += IncreaseDamageOnMultiKillItemDisplayUpdater_UpdateKillCounterText;

            IL.RoR2.CharacterBody.UpdateMultiKill += CharacterBody_UpdateMultiKill;
        }

        private static float getChronicExpansionBuffResetTime(float baseDuration, CharacterBody body)
        {
            Inventory inventory = body ? body.inventory : null;
            if (inventory)
            {
                ItemQualityCounts increaseDamageOnMultiKill = inventory.GetItemCountsEffective(ItemQualitiesContent.ItemQualityGroups.IncreaseDamageOnMultiKill);
                if (increaseDamageOnMultiKill.TotalQualityCount > 0)
                {
                    baseDuration += 1f * increaseDamageOnMultiKill.UncommonCount;
                    baseDuration += 3f * increaseDamageOnMultiKill.RareCount;
                    baseDuration += 5f * increaseDamageOnMultiKill.EpicCount;
                    baseDuration += 7f * increaseDamageOnMultiKill.LegendaryCount;
                }
            }

            return baseDuration;
        }

        private static void CharacterBody_AddIncreasedDamageMultiKillTime(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            if (!c.TryGotoNext(MoveType.Before,
                               x => x.MatchStfld<CharacterBody>(nameof(CharacterBody.increasedDamageKillTimer))))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<float, CharacterBody, float>>(getChronicExpansionBuffResetTime);
        }

        private static void IncreaseDamageOnMultiKillItemDisplayUpdater_UpdateKillCounterText(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            if (!c.TryGotoNext(MoveType.After,
                               x => x.MatchLdfld<IncreaseDamageOnMultiKillItemDisplayUpdater>(nameof(IncreaseDamageOnMultiKillItemDisplayUpdater.resetTime))))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<float, IncreaseDamageOnMultiKillItemDisplayUpdater, float>>(getResetTime);

            static float getResetTime(float baseResetTime, IncreaseDamageOnMultiKillItemDisplayUpdater displayUpdater)
            {
                CharacterBody body = displayUpdater ? displayUpdater.body : null;
                return getChronicExpansionBuffResetTime(baseResetTime, body);
            }
        }

        private static void CharacterBody_UpdateMultiKill(ILContext il)
        {
            CharacterBody_UpdateMultiKill_FixQualityItemCount(il);
            CharacterBody_UpdateMultiKill_BuffResetPatch(il);
        }

        private static void CharacterBody_UpdateMultiKill_FixQualityItemCount(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            if (!c.TryGotoNext(MoveType.After,
                               x => x.MatchCallOrCallvirt<Inventory>(nameof(Inventory.GetItemCountTotal))))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<CharacterBody, int>>(getQualityTotalItemStacks);
            c.Emit(OpCodes.Add);

            static int getQualityTotalItemStacks(CharacterBody body)
            {
                return body.inventory.GetItemCountsTotal(ItemQualitiesContent.ItemQualityGroups.IncreaseDamageOnMultiKill).TotalQualityCount;
            }
        }

        private static void CharacterBody_UpdateMultiKill_BuffResetPatch(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            if (!c.TryFindNext(out ILCursor[] foundCursors,
                               x => x.MatchLdfld<CharacterBody>(nameof(CharacterBody.increasedDamageKillTimer)),
                               x => x.MatchBgtUn(out _),
                               x => x.MatchStfld<CharacterBody>(nameof(CharacterBody.increasedDamageKillTimer)),
                               x => x.MatchCallOrCallvirt<CharacterBody>(nameof(CharacterBody.SetBuffCount))))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            c.Goto(foundCursors[3].Next, MoveType.After);
            ILLabel afterVanillaBuffResetLabel = c.MarkLabel();

            c.Goto(foundCursors[2].Next, MoveType.After);

            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<CharacterBody, bool>>(tryDoQualityBuffReset);

            c.Emit(OpCodes.Brtrue, afterVanillaBuffResetLabel);

            static bool tryDoQualityBuffReset(CharacterBody body)
            {
                Inventory inventory = body ? body.inventory : null;
                if (!inventory)
                    return false;

                ItemQualityCounts increaseDamageOnMultiKill = inventory.GetItemCountsEffective(ItemQualitiesContent.ItemQualityGroups.IncreaseDamageOnMultiKill);

                int maxStacksToRemove;
                switch (increaseDamageOnMultiKill.HighestQuality)
                {
                    case QualityTier.Uncommon:
                        maxStacksToRemove = 7;
                        break;
                    case QualityTier.Rare:
                        maxStacksToRemove = 5;
                        break;
                    case QualityTier.Epic:
                        maxStacksToRemove = 3;
                        break;
                    case QualityTier.Legendary:
                        maxStacksToRemove = 1;
                        break;
                    default:
                        return false;
                }

                body.SetBuffCount(DLC2Content.Buffs.IncreaseDamageBuff.buffIndex, Mathf.Max(0, body.GetBuffCount(DLC2Content.Buffs.IncreaseDamageBuff) - maxStacksToRemove));

                int remainingBuffCount = body.GetBuffCount(DLC2Content.Buffs.IncreaseDamageBuff);

                body.increasedDamageKillCount = Mathf.Min(body.increasedDamageKillCount, remainingBuffCount);
                body.increasedDamageKillCountBuff = Mathf.Min(body.increasedDamageKillCountBuff, remainingBuffCount);

                if (remainingBuffCount > 0)
                {
                    body.AddIncreasedDamageMultiKillTime();
                }

                return true;
            }
        }
    }
}
