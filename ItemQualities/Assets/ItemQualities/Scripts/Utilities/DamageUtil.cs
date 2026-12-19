using ItemQualities.Utilities.Extensions;
using RoR2;

namespace ItemQualities.Utilities
{
    internal static class DamageUtil
    {
        public static bool WasBlocked(CharacterBody victimBody, DamageInfo damageInfo)
        {
            bool isInvincible = victimBody.HasBuff(RoR2Content.Buffs.Immune) ||
                                victimBody.HasBuff(DLC2Content.Buffs.SojournVehicle) ||
                                victimBody.HasBuff(RoR2Content.Buffs.HiddenInvincibility) ||
                                // No enforcer shield
                                (damageInfo.inflictedHurtbox && damageInfo.inflictedHurtbox.hasAttackHitRejector);

            return damageInfo.rejected && (!isInvincible || damageInfo.IsParried());
        }
    }
}
