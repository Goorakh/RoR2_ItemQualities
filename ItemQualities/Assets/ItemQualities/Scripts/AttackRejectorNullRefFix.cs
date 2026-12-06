using RoR2;

namespace ItemQualities
{
    internal static class AttackRejectorNullRefFix
    {
        /*
         * Addresses a bug in BulletAttack:
         * If a hit rejector is present in the raycast hits, it will ask the hit processors about hits which do not hit a HurtBox, leading to an eventual nullref.
         * The fix here doesn't actually fix the underlying problem, just avoids the nullref, since the patch for doing it this way is much simpler.
         */

        [SystemInitializer]
        private static void Init()
        {
            On.RoR2.HurtBox.SimpleColliderBlockFilter += HurtBox_SimpleColliderBlockFilter;
        }

        private static bool HurtBox_SimpleColliderBlockFilter(On.RoR2.HurtBox.orig_SimpleColliderBlockFilter orig, HurtBox.HurtBoxAttackHitProcessorArgs damageProcessorArgs, HurtBox processorHurtBox, bool detectInsideShield, bool detectInsideBody)
        {
            if (!damageProcessorArgs.hitHurtBox)
            {
                return false;
            }

            return orig(damageProcessorArgs, processorHurtBox, detectInsideShield, detectInsideBody);
        }
    }
}
