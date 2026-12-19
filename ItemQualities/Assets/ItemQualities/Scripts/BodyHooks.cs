using RoR2;

namespace ItemQualities
{
    internal static class BodyHooks
    {
        public delegate void BodySkillCooldownDelegate(CharacterBody body, GenericSkill skill, int restocks);
        public static event BodySkillCooldownDelegate onBodySkillCooldownAuthority;

        [SystemInitializer]
        private static void Init()
        {
            On.RoR2.CharacterBody.OnSkillCooldown += CharacterBody_OnSkillCooldown;
        }

        private static void CharacterBody_OnSkillCooldown(On.RoR2.CharacterBody.orig_OnSkillCooldown orig, CharacterBody self, GenericSkill skill, int restocks)
        {
            orig(self, skill, restocks);

            onBodySkillCooldownAuthority?.Invoke(self, skill, restocks);
        }
    }
}
