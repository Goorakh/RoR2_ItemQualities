using RoR2;

namespace ItemQualities.Buffs
{
    internal sealed class HealCritBoostBehavior : BaseBuffBodyBehavior
    {
        [BuffAssociation(BuffBehaviorUsageFlags.All)]
        private static BuffDef GetBuff() => ItemQualitiesContent.Buffs.HealCritBoost;

        private TemporaryOverlayInstance overlayInstance;

        protected override void OnEnable()
        {
            if (body.modelLocator && body.modelLocator.TryGetModelComponent(out CharacterModel characterModel))
            {
                overlayInstance = TemporaryOverlayManager.AddOverlay(body.gameObject);
                overlayInstance.originalMaterial = ItemQualitiesContent.Materials.HealCritBoost;

                overlayInstance.AddToCharacterModel(characterModel);
            }
        }

        protected override void OnDisable()
        {
            if (overlayInstance != null)
            {
                overlayInstance.Destroy();
                overlayInstance = null;
            }
        }
    }
}
