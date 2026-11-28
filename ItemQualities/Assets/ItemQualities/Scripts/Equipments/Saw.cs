using HG;
using ItemQualities.ContentManagement;
using ItemQualities.Utilities;
using ItemQualities.Utilities.Extensions;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using MonoMod.Utils;
using R2API;
using RoR2;
using RoR2BepInExPack.GameAssetPathsBetter;
using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace ItemQualities.Equipments
{
    internal static class Saw
    {
        private static readonly GameObject[] _qualitySawProjectilePrefabs = new GameObject[(int)QualityTier.Count];

        [ContentInitializer]
        private static IEnumerator LoadContent(ContentInitializerArgs args)
        {
            AsyncOperationHandle<GameObject> sawProjectileLoad = AddressableUtil.LoadTempAssetAsync<GameObject>(RoR2_Base_Saw.Sawmerang_prefab);
            sawProjectileLoad.OnSuccess(sawProjectilePrefab =>
            {
                for (QualityTier qualityTier = 0; qualityTier < QualityTier.Count; qualityTier++)
                {
                    GameObject qualitySawProjectilePrefab = sawProjectilePrefab.InstantiateClone(sawProjectilePrefab.name + qualityTier.ToString());

                    BoomerangProjectileQualityController qualityController = qualitySawProjectilePrefab.EnsureComponent<BoomerangProjectileQualityController>();
                    qualityController.HitPauseDuration = 1f;

                    _qualitySawProjectilePrefabs[(int)qualityTier] = qualitySawProjectilePrefab;
                }
            });

            return sawProjectileLoad.AsProgressCoroutine(args.ProgressReceiver);
        }

        [SystemInitializer]
        private static void Init()
        {
            IL.RoR2.EquipmentSlot.FireSaw += EquipmentSlot_FireSaw;

            MethodInfo fireSawMethod = typeof(EquipmentSlot).GetMethod(nameof(EquipmentSlot.FireSaw), ReflectionUtil.AllFlags);
            if (fireSawMethod != null)
            {
                using DynamicMethodDefinition dmd = new DynamicMethodDefinition(fireSawMethod);
                using ILContext il = new ILContext(dmd.Definition);
                ILCursor c = new ILCursor(il);

                MethodReference fireSingleSawMethodRef = null;
                if (!c.TryGotoNext(MoveType.Before,
                                   x => matchCallFireSingleSaw(x, out fireSingleSawMethodRef)))
                {
                    Log.PatchError(il, "Failed to find FireSaw FireSingleSaw local method");
                }
                else
                {
                    MethodBase fireSingleSawMethod;
                    try
                    {
                        fireSingleSawMethod = fireSingleSawMethodRef?.ResolveReflection();
                    }
                    catch (Exception)
                    {
                        fireSingleSawMethod = null;
                    }

                    if (fireSingleSawMethod == null)
                    {
                        Log.PatchError(il, "Failed to resolve FireSaw FireSingleSaw local method");
                    }
                    else
                    {
                        new ILHook(fireSingleSawMethod, EquipmentSlot_FireSaw_FireSingleSaw);
                    }
                }
            }
            else
            {
                Log.Error("Failed to find EquipmentSlot.FireSaw method");
            }
        }

        private static bool matchCallFireSingleSaw(Instruction instruction, out MethodReference method)
        {
            method = null;
            return instruction != null &&
                   instruction.MatchCallOrCallvirt(out method) &&
                   method != null &&
                   method.Name.StartsWith("<FireSaw>g__FireSingleSaw|");
        }

        private static void EquipmentSlot_FireSaw_FireSingleSaw(ILContext il)
        {
            if (!il.Method.TryFindParameter<CharacterBody>(out ParameterDefinition firingBodyParameter))
            {
                Log.PatchError(il, $"Failed to find firingBody parameter");
                return;
            }

            ILCursor c = new ILCursor(il);

            if (!c.TryGotoNext(MoveType.After,
                               x => x.MatchLdstr("Prefabs/Projectiles/Sawmerang"),
                               x => x.MatchCallOrCallvirt(typeof(LegacyResourcesAPI), nameof(LegacyResourcesAPI.Load))))
            {
                Log.PatchError(il, "Failed to find saw projectile prefab patch location");
                return;
            }

            c.Emit(OpCodes.Ldarg, firingBodyParameter);
            c.EmitDelegate<Func<GameObject, CharacterBody, GameObject>>(getProjectilePrefab);

            static GameObject getProjectilePrefab(GameObject prefab, CharacterBody firingBody)
            {
                EquipmentSlot equipmentSlot = firingBody ? firingBody.equipmentSlot : null;
                QualityTier qualityTier = equipmentSlot ? equipmentSlot.GetCurrentEquipmentActionQualityTier() : QualityTier.None;
                GameObject qualityPrefab = ArrayUtils.GetSafe(_qualitySawProjectilePrefabs, (int)qualityTier);

                return qualityPrefab ? qualityPrefab : prefab;
            }
        }

        private static void EquipmentSlot_FireSaw(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            VariableDefinition sawRotationVar = null;
            if (!c.TryFindNext(out _,
                               x => x.MatchCallOrCallvirt<Quaternion>(nameof(Quaternion.LookRotation)),
                               x => x.MatchStloc<Quaternion>(il, out sawRotationVar)))
            {
                Log.PatchError(il, $"Failed to find sawRotation variable");
            }

            /*
             *  // cameraAimRay.ray.direction = quaternion * Vector3.forward;
             *  IL_0054: dup
             *  IL_0055: ldloc.1
             *  IL_0056: call      valuetype [UnityEngine.CoreModule]UnityEngine.Vector3 [UnityEngine.CoreModule]UnityEngine.Vector3::get_forward()
             *  IL_005B: call      valuetype [UnityEngine.CoreModule]UnityEngine.Vector3 [UnityEngine.CoreModule]UnityEngine.Quaternion::op_Multiply(valuetype [UnityEngine.CoreModule]UnityEngine.Quaternion, valuetype [UnityEngine.CoreModule]UnityEngine.Vector3)
             *  IL_0060: call      instance void [UnityEngine.CoreModule]UnityEngine.Ray::set_direction(valuetype [UnityEngine.CoreModule]UnityEngine.Vector3)

             *  // EquipmentSlot.<FireSaw>g__FireSingleSaw|108_0(this.characterBody, in cameraAimRay);
             *  IL_0065: ldarg.0
             *  IL_0066: call      instance class RoR2.CharacterBody RoR2.EquipmentSlot::get_characterBody()
             *  IL_006B: ldloca.s  V_0
             *  IL_006D: call      void RoR2.EquipmentSlot::'<FireSaw>g__FireSingleSaw|108_0'(class RoR2.CharacterBody, valuetype RoR2.InputBankTest/AimRayInfo&)
             */

            if (!c.TryGotoNext(MoveType.After,
                               x => matchCallFireSingleSaw(x, out _)))
            {
                Log.PatchError(il, $"Failed to find first FireSingleSaw call");
                return;
            }

            Instruction beforeFireMiddleSawInstruction = c.Next;

            if (!c.TryGotoNext(MoveType.After,
                               x => matchCallFireSingleSaw(x, out _)))
            {
                Log.PatchError(il, $"Failed to find middle FireSingleSaw call");
                return;
            }

            Instruction afterFireMiddleSawInstruction = c.Next;

            VariableDefinition sawAngleVar = null;
            if (!c.Clone().TryGotoNext(x => x.MatchLdcR4(out _),
                                       x => x.MatchLdloc<float>(il, out sawAngleVar),
                                       x => x.MatchLdcR4(out _),
                                       x => x.MatchCallOrCallvirt<Quaternion>(nameof(Quaternion.Euler))))
            {
                Log.Warning("Failed to find sawAngle variable");
            }

            c.Goto(beforeFireMiddleSawInstruction, MoveType.AfterLabel);

            VariableDefinition numMiddleSawsVar = il.AddVariable<int>();
            VariableDefinition rotationPerSawVar = il.AddVariable<Quaternion>();

            VariableDefinition originalSawRotationVar = il.AddVariable<Quaternion>();
            c.Emit(OpCodes.Ldloc, sawRotationVar);
            c.Emit(OpCodes.Stloc, originalSawRotationVar);

            c.Emit(OpCodes.Ldarg_0);

            if (sawAngleVar != null)
            {
                c.Emit(OpCodes.Ldloc, sawAngleVar);
            }
            else
            {
                c.Emit(OpCodes.Ldc_R4, 15f);
            }

            c.Emit(OpCodes.Ldloca, numMiddleSawsVar);
            c.Emit(OpCodes.Ldloca, rotationPerSawVar);
            c.Emit(OpCodes.Ldloca, sawRotationVar);
            c.EmitDelegate<GetSawLoopParamsDelegate>(getSawLoopParams);

            static void getSawLoopParams(EquipmentSlot equipmentSlot, float sawAngle, out int middleSawRepeatCount, out Quaternion rotationPerSaw, ref Quaternion sawRotation)
            {
                int extraSawCount;

                QualityTier qualityTier = equipmentSlot.GetCurrentEquipmentActionQualityTier();
                switch (qualityTier)
                {
                    case QualityTier.None:
                        extraSawCount = 0;
                        break;
                    case QualityTier.Uncommon:
                        extraSawCount = 1;
                        break;
                    case QualityTier.Rare:
                        extraSawCount = 2;
                        break;
                    case QualityTier.Epic:
                        extraSawCount = 3;
                        break;
                    case QualityTier.Legendary:
                        extraSawCount = 5;
                        break;
                    default:
                        extraSawCount = 0;
                        Log.Warning($"Quality tier {qualityTier} is not implemented");
                        break;
                }

                middleSawRepeatCount = 1 + extraSawCount;

                rotationPerSaw = Quaternion.Euler(0f, (sawAngle * 2f) / (middleSawRepeatCount + 1), 0f);

                sawRotation *= Quaternion.Euler(0f, -sawAngle, 0f);
            }

            ILLabel loopStartLabel = c.MarkLabel();
            ILLabel loopEndLabel = c.DefineLabel();

            c.Emit(OpCodes.Ldloc, numMiddleSawsVar);
            c.Emit(OpCodes.Ldc_I4_0);
            c.Emit(OpCodes.Ble, loopEndLabel);

            c.Emit(OpCodes.Ldloc, sawRotationVar);
            c.Emit(OpCodes.Ldloc, rotationPerSawVar);
            c.EmitDelegate<Func<Quaternion, Quaternion, Quaternion>>(getNextSawRotation);
            c.Emit(OpCodes.Stloc, sawRotationVar);

            static Quaternion getNextSawRotation(Quaternion sawRotation, Quaternion rotationPerSaw)
            {
                return sawRotation * rotationPerSaw;
            }

            c.Goto(afterFireMiddleSawInstruction, MoveType.Before);

            c.Emit(OpCodes.Ldloc, numMiddleSawsVar);
            c.Emit(OpCodes.Ldc_I4_1);
            c.Emit(OpCodes.Sub);
            c.Emit(OpCodes.Stloc, numMiddleSawsVar);

            c.Emit(OpCodes.Br, loopStartLabel);

            c.MarkLabel(loopEndLabel);

            c.Emit(OpCodes.Ldloc, originalSawRotationVar);
            c.Emit(OpCodes.Stloc, sawRotationVar);
        }

        private delegate void GetSawLoopParamsDelegate(EquipmentSlot equipmentSlot, float sawAngle, out int middleSawRepeatCount, out Quaternion rotationPerSaw, ref Quaternion sawRotation);
    }
}
