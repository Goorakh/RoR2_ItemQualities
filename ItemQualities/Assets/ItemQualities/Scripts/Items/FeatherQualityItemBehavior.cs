using RoR2;

namespace ItemQualities.Items
{
    public sealed class FeatherQualityItemBehavior : QualityItemBodyBehavior
    {
        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Server)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.Feather;

        protected override void OnEnable()
        {
            GlobalEventManager.onDeathProcServer += onCharacterDeathGlobal;
            bodyExtraStats.OnHitGroundServer += onHitGroundServer;
        }

        protected override void OnDisable()
        {
            GlobalEventManager.onDeathProcServer -= onCharacterDeathGlobal;
            bodyExtraStats.OnHitGroundServer -= onHitGroundServer;
        }

        private void onCharacterDeathGlobal(DamageReport report)
        {
            if (!ReferenceEquals(report.attackerBody, body) || (body.characterMotor && body.characterMotor.isGrounded))
                return;

            ref readonly ItemQualityCounts feather = ref stacks;

            int maxJumps = (feather.UncommonCount * 2) +
                           (feather.RareCount * 4) +
                           (feather.EpicCount * 6) +
                           (feather.LegendaryCount * 8);

            if (report.attackerBody.GetBuffCount(ItemQualitiesContent.Buffs.FeatherExtraJumps) < maxJumps)
            {
                report.attackerBody.AddBuff(ItemQualitiesContent.Buffs.FeatherExtraJumps);
            }
        }

        private void onHitGroundServer(CharacterMotor.HitGroundInfo info)
        {
            body.SetBuffCount(ItemQualitiesContent.Buffs.FeatherExtraJumps.buffIndex, 0);
        }
    }
}
