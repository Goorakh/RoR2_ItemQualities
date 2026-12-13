using ItemQualities.Utilities.Extensions;
using RoR2;
using RoR2.Projectile;
using UnityEngine;

namespace ItemQualities.Items
{
    public sealed class ShurikenProjectileController : MonoBehaviour
    {
        private void Awake()
        {
            ProjectileController projectileController = GetComponent<ProjectileController>();
            if (!projectileController)
            {
                Log.Error($"{Util.GetGameObjectHierarchyName(gameObject)} is missing ProjectileController component");
                enabled = false;
                return;
            }

            projectileController.onInitialized += onInitialized;
        }

        private void onInitialized(ProjectileController projectileController)
        {
            ItemQualityCounts primarySkillShuriken = ItemQualityCounts.zero;
            if (projectileController.owner && projectileController.owner.TryGetComponent(out CharacterBody ownerBody) && ownerBody.inventory)
            {
                primarySkillShuriken = ownerBody.inventory.GetItemCountsEffective(ItemQualitiesContent.ItemQualityGroups.PrimarySkillShuriken);
            }

            Vector3 scale = transform.localScale;

            if (primarySkillShuriken.TotalQualityCount > 0)
            {
                float scaleMultAdd = (0.5f * primarySkillShuriken.UncommonCount) +
                                     (0.8f * primarySkillShuriken.RareCount) +
                                     (1.2f * primarySkillShuriken.EpicCount) +
                                     (1.6f * primarySkillShuriken.LegendaryCount);

                if (scaleMultAdd > 0f)
                {
                    scale *= 1f + scaleMultAdd;
                }
            }

            transform.localScale = scale;
        }
    }
}
