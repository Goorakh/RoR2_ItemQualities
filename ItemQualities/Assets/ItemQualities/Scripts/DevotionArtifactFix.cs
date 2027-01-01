using ItemQualities.Utilities.Extensions;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using RoR2;
using System;

namespace ItemQualities
{
    internal static class DevotionArtifactFix
    {
        [SystemInitializer]
        private static void Init()
        {
            IL.RoR2.DevotionInventoryController.DropScrapOnDeath += DevotionInventoryController_DropScrapOnDeath;
        }

        private static void DevotionInventoryController_DropScrapOnDeath(ILContext il)
        {
            if (!il.Method.TryFindParameter<ItemIndex>(out ParameterDefinition devotionItemIndexParameter))
            {
                Log.PatchError(il, "Failed to find devotionItem parameter");
                return;
            }

            ILCursor c = new ILCursor(il);

            VariableDefinition scrapPickupIndexVar = null;
            if (c.TryGotoNext(MoveType.Before,
                              x => x.MatchCallOrCallvirt<PickupDropletController>(nameof(PickupDropletController.CreatePickupDroplet))) &&
                c.TryGotoPrev(MoveType.Before,
                              x => x.MatchLdloc<PickupIndex>(il, out scrapPickupIndexVar)))
            {
                c.Emit(OpCodes.Ldloc, scrapPickupIndexVar);
                c.Emit(OpCodes.Ldarg, devotionItemIndexParameter);
                c.EmitDelegate<Func<PickupIndex, ItemIndex, PickupIndex>>(getScrapPickupQuality);
                c.Emit(OpCodes.Stloc, scrapPickupIndexVar);

                static PickupIndex getScrapPickupQuality(PickupIndex scrapPickupIndex, ItemIndex devotionItemIndex)
                {
                    return QualityCatalog.TryUpgradeQualityTier(scrapPickupIndex, QualityCatalog.GetQualityTier(devotionItemIndex));
                }
            }
            else
            {
                Log.PatchError(il, "Failed to find patch location");
            }
        }
    }
}
