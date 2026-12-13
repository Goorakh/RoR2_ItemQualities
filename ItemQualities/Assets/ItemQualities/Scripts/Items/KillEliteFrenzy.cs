using ItemQualities.Utilities.Extensions;
using R2API;
using RoR2;
using UnityEngine.Networking;

namespace ItemQualities.Items
{
    internal static class KillEliteFrenzy
    {
        [SystemInitializer]
        private static void Init()
        {
            RecalculateStatsAPI.GetStatCoefficients += getStatCoefficients;
            GlobalEventManager.onDeathProcServer += onCharacterDeathGlobal;
        }

        private static void getStatCoefficients(CharacterBody sender, RecalculateStatsAPI.StatHookEventArgs args)
        {
            if (!sender.inventory)
                return;

            ItemQualityCounts killEliteFrenzy = sender.inventory.GetItemCountsEffective(ItemQualitiesContent.ItemQualityGroups.KillEliteFrenzy);
            BuffQualityCounts killEliteFrenzyBuff = sender.GetBuffCounts(ItemQualitiesContent.BuffQualityGroups.KillEliteFrenzyBuff);
            if (killEliteFrenzy.TotalQualityCount > 0 && killEliteFrenzyBuff.TotalQualityCount > 0)
            {
                float damagePerBuff = (0.15f * killEliteFrenzy.UncommonCount) +
                                      (0.25f * killEliteFrenzy.RareCount) +
                                      (0.45f * killEliteFrenzy.EpicCount) +
                                      (0.65f * killEliteFrenzy.LegendaryCount);

                if (damagePerBuff > 0f)
                {
                    args.damageMultAdd += damagePerBuff * killEliteFrenzyBuff.TotalQualityCount;
                }
            }
        }

        private static void onCharacterDeathGlobal(DamageReport deathReport)
        {
            if (!NetworkServer.active || deathReport == null)
                return;

            if (deathReport.victimIsElite && deathReport.attackerBody && deathReport.attackerBody.inventory)
            {
                ItemQualityCounts killEliteFrenzy = deathReport.attackerBody.inventory.GetItemCountsEffective(ItemQualitiesContent.ItemQualityGroups.KillEliteFrenzy);
                if (killEliteFrenzy.TotalQualityCount > 0 && deathReport.attackerBody.HasBuff(RoR2Content.Buffs.NoCooldowns))
                {
                    deathReport.attackerBody.AddUnmanagedBuff(ItemQualitiesContent.BuffQualityGroups.KillEliteFrenzyBuff.GetBuffIndex(killEliteFrenzy.HighestQuality));
                }
            }
        }
    }
}
