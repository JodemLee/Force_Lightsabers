using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Verse;
using Verse.AI;
using static Verse.DamageWorker;

namespace Lightsaber
{
    [StaticConstructorOnStartup]
    public static class HarmonyPatches
    {
        static HarmonyPatches()
        {
            harmonyPatch = new Harmony("Lightsabers_ForceThe");

            // Always apply core functionality patches
            harmonyPatch.PatchCategory("Core");
            if (!IsMeleeAnimationModActive())
            {
                harmonyPatch.PatchCategory("Graphics");
            }
            harmonyPatch.PatchCategory("Combat");
            harmonyPatch.PatchCategory("Crafting");
            harmonyPatch.PatchCategory("Rendering");
            harmonyPatch.Patch(original: AccessTools.PropertyGetter(typeof(ShaderTypeDef), nameof(ShaderTypeDef.Shader)),
               prefix: new HarmonyMethod(typeof(TheForceLightsaber_Mod),
                   nameof(TheForceLightsaber_Mod.ShaderFromAssetBundle)));
        }

        public static Harmony harmonyPatch;
        private static CompCache compCache = new CompCache();

        private static bool IsMeleeAnimationModActive()
        {
            return ModsConfig.IsActive("co.uk.epicguru.meleeanimation");
        }
    }

    // ============ CORE FUNCTIONALITY (Always Applied) ============

    [HarmonyPatchCategory("Core")]
    [HarmonyPatch(typeof(Pawn_EquipmentTracker), "GetGizmos")]
    public static class Pawn_EquipmentTracker_GetGizmos_Patch
    {
        [HarmonyPostfix]
        public static void GetGizmosPostfix(Pawn_EquipmentTracker __instance, ref IEnumerable<Gizmo> __result)
        {
            try
            {
                if (__instance?.Primary == null || __instance.pawn == null)
                    return;

                var lightsaberComp = __instance.Primary.TryGetComp<Comp_LightsaberBlade>();
                if (lightsaberComp != null && __instance.pawn.Faction == Faction.OfPlayer)
                {
                    lightsaberComp.ValidateAndRecoverState();
                    if (lightsaberComp.Wearer != __instance.pawn)
                    {
                        lightsaberComp.cachedWearer = __instance.pawn;
                        lightsaberComp.OnHiltPartsChanged(__instance.pawn);
                    }

                    var gizmos = lightsaberComp.EquippedGizmos();
                    if (gizmos != null)
                    {
                        __result = __result?.Concat(gizmos) ?? gizmos;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error($"Error in GetGizmosPostfix: {ex}");
            }
        }
    }

    [HarmonyPatchCategory("Core")]
    [HarmonyPatch(typeof(Pawn_DraftController), "set_Drafted")]
    public static class Pawn_DraftedPatch
    {
        public static void Postfix(Pawn_DraftController __instance, bool value)
        {
            if (value) return;
            var pawn = __instance?.pawn;
            if (pawn == null || pawn.equipment == null) return;

            var primaryEquipment = pawn.equipment.Primary;
            if (primaryEquipment == null) return;

            var lightsabercomp = primaryEquipment.TryGetComp<Comp_LightsaberBlade>();
            if (lightsabercomp != null)
            {
                lightsabercomp.ResetToZero();
                lightsabercomp.RemoveGlower(pawn.Map);
            }
        }
    }

    [HarmonyPatchCategory("Core")]
    [HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.PostProcessGeneratedGear))]
    public static class PawnGenerator_PostProcessGeneratedGear_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Thing gear, Pawn pawn)
        {
            try
            {
                var lightsaberComp = gear.TryGetComp<Comp_LightsaberBlade>();
                if (lightsaberComp == null || lightsaberComp.colorsInitialized)
                    return;
                lightsaberComp.InitializeColors(pawn);
            }
            catch (Exception ex)
            {
                Log.Error($"Error in PostProcessGeneratedGear patch: {ex}");
            }
        }
    }

    // ============ GRAPHICS (Only without Melee Animation Mod) ============

    [HarmonyPatchCategory("Graphics")]
    [HarmonyPatch(typeof(PawnRenderUtility), "DrawEquipmentAiming")]
    public static class LightsaberDrawer
    {
        [HarmonyPrefix]
        public static bool DrawEquipmentAimingPreFix(Thing eq, Vector3 drawLoc, float aimAngle)
        {
            var eqPrimary = eq;
            if (eqPrimary == null || eqPrimary.def?.graphicData == null ||
                Find.CameraDriver.CurrentZoom == CameraZoomRange.Furthest ||
                Find.CameraDriver.CurrentZoom == CameraZoomRange.Far)
            {
                return true;
            }

            var compLightsaberBlade = eqPrimary.TryGetComp<Comp_LightsaberBlade>();
            var compLightsaberStance = eqPrimary.TryGetComp<Comp_LightsaberStance>();

            if (compLightsaberBlade != null || compLightsaberStance != null)
            {
                var pawn = (eq.ParentHolder as Pawn_EquipmentTracker)?.pawn;
                if (!Find.CameraDriver.InViewOf(pawn)) return true;

                float angle = aimAngle - 90f;
                bool flip = false;

                if (aimAngle > 20f && aimAngle < 160f)
                {
                    angle += eq.def.equippedAngleOffset;
                }
                else if (aimAngle > 200f && aimAngle < 340f)
                {
                    flip = true;
                    angle -= 180f;
                    angle -= eq.def.equippedAngleOffset;
                }
                else
                {
                    angle += eq.def.equippedAngleOffset;
                }

                angle %= 360f;

                if (compLightsaberBlade != null)
                {
                    angle = compLightsaberBlade.CurrentRotation;
                }

                CompEquippable compEquippable = eq.TryGetComp<CompEquippable>();
                if (compEquippable != null)
                {
                    EquipmentUtility.Recoil(eq.def, EquipmentUtility.GetRecoilVerb(compEquippable.AllVerbs),
                        out Vector3 drawOffset, out float angleOffset, aimAngle);
                    drawLoc += drawOffset;
                    angle += angleOffset;
                }

                if (compLightsaberBlade != null && compLightsaberBlade.IsAnimatingNow)
                {
                    float animationTicks = compLightsaberBlade.AnimationDeflectionTicks;
                    if (!Find.TickManager.Paused && compLightsaberBlade.IsAnimatingNow)
                        compLightsaberBlade.AnimationDeflectionTicks -= 10;

                    float targetAngle = compLightsaberBlade.lastInterceptAngle;
                    angle = Mathf.Lerp(angle, targetAngle, 0.1f);

                    if (animationTicks > 0)
                    {
                        if (flip)
                            angle -= (animationTicks + 1) / 2;
                        else
                            angle += (animationTicks + 1) / 2;
                    }
                }
                angle %= 360f;

                Vector3 offset = compLightsaberBlade?.CurrentDrawOffset ?? Vector3.zero;



                if (compLightsaberBlade != null)
                {
                    Vector3 adjustedOffset = offset;
                    if (flip)
                    {
                        adjustedOffset = new Vector3(-offset.x, offset.y, offset.z);
                    }
                    LightsaberGraphicsUtil.DrawLightsaberGraphics(eqPrimary, drawLoc + adjustedOffset, angle, flip, compLightsaberBlade);
                }
                else
                {
                    Graphics.DrawMesh(eq.Graphic.MeshAt(Rot4.South),
                                      drawLoc,
                                      angle.ToQuat(),
                                      eq.Graphic.MatSingle,
                                      0);
                }
                return false;
            }
            return true;
        }
    }

    // ============ COMBAT FUNCTIONALITY ============

    [HarmonyPatchCategory("Combat")]
    [HarmonyPatch(typeof(Projectile), "ImpactSomething")]
    public static class Patch_Projectile_ImpactSomething
    {
        public static bool Prefix(Projectile __instance)
        {
            try
            {
                if (__instance == null) return true;
                var targetThing = __instance.usedTarget.Thing;
                if (!(targetThing is Pawn pawn)) return true;

                var hediff = pawn.health?.hediffSet?.GetFirstHediffOfDef(LightsaberDefOf.Lightsaber_Stance)
                    as Hediff_LightsaberDeflection;

                if (hediff != null)
                {
                    if (__instance.Launcher != pawn && hediff.ShouldDeflectProjectile(__instance))
                    {
                        hediff.DeflectProjectile(__instance);
                        return false;
                    }
                    return true;
                }

                var primaryEquipment = pawn.equipment?.Primary;
                if (primaryEquipment != null)
                {
                    var lightsaberComp = primaryEquipment.TryGetComp<Comp_LightsaberStance>();
                    if (lightsaberComp != null && LightsaberCombatUtility.ShouldDeflectProjectile(pawn, __instance))
                    {
                        LightsaberCombatUtility.RedirectProjectile(__instance, pawn);
                        return false;
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                Log.Error($"Error in Projectile.ImpactSomething patch: {ex}");
                return true;
            }
        }
    }

    [HarmonyPatchCategory("Combat")]
    [HarmonyPatch(typeof(DamageWorker_AddInjury), "ApplyToPawn")]
    public static class Patch_DamageWorker_AddInjury
    {
        public static bool Prefix(DamageInfo dinfo, Pawn pawn, ref DamageResult __result)
        {
            if (pawn == null || dinfo.Weapon == null || dinfo.Instigator == null) return true;
            if (!dinfo.Weapon.IsMeleeWeapon) return true;

            if (LightsaberCombatUtility.CanParry(pawn, dinfo.Instigator as Pawn))
            {
                __result = HandleParry(dinfo, pawn);
                return false;
            }
            return true;
        }

        private static DamageResult HandleParry(DamageInfo dinfo, Pawn pawn)
        {
            Effecter effecter = new Effecter(EffecterDefOf.Deflect_General);
            effecter.Trigger(new TargetInfo(pawn.Position, pawn.Map), TargetInfo.Invalid);
            effecter.Cleanup();
            return new DamageResult();
        }
    }

    [HarmonyPatchCategory("Combat")]
    [HarmonyPatch(typeof(DamageWorker_LightsaberCut), "ApplyToPawn")]
    public static class Patch_DamageWorker_LightsaberParry
    {
        public static bool Prefix(DamageInfo dinfo, Pawn pawn, ref DamageResult __result)
        {
            if (pawn == null || dinfo.Weapon == null || dinfo.Instigator == null) return true;
            if (!dinfo.Weapon.IsMeleeWeapon) return true;

            if (LightsaberCombatUtility.CanParry(pawn, dinfo.Instigator as Pawn))
            {
                __result = HandleParry(dinfo, pawn);
                return false;
            }
            return true;
        }

        private static DamageResult HandleParry(DamageInfo dinfo, Pawn pawn)
        {
            return new DamageResult();
        }
    }

    // ============ CRAFTING & RECIPES ============

    [HarmonyPatchCategory("Crafting")]
    [HarmonyPatch(typeof(Mineable), "TrySpawnYield", new Type[] { typeof(Map), typeof(bool), typeof(Pawn) })]
    public static class Patch_Thing_TrySpawnYield
    {
        [HarmonyPostfix]
        public static void Postfix(Mineable __instance, Map map)
        {
            var colorCrystalComp = __instance.TryGetComp<CompColorCrystal>();
            if (colorCrystalComp != null)
            {
                IntVec3 position = __instance.Position;
                foreach (Thing thing in position.GetThingList(map))
                {
                    var itemColorable = thing.TryGetComp<CompColorable>();
                    if (itemColorable != null)
                    {
                        itemColorable.SetColor(colorCrystalComp.parent.DrawColor);
                    }
                }
            }
        }
    }

    [HarmonyPatchCategory("Crafting")]
    [HarmonyPatch(typeof(GenRecipe), "MakeRecipeProducts")]
    public static class MakeRecipeProducts_Patch
    {
        [HarmonyPostfix]
        public static IEnumerable<Thing> Postfix(IEnumerable<Thing> __result, RecipeDef recipeDef, Pawn worker, List<Thing> ingredients, IBillGiver billGiver)
        {
            Thing colorableIngredient = ingredients.Find(ingredient => ingredient.TryGetComp<CompColorable>() != null);

            if (colorableIngredient != null && recipeDef.useIngredientsForColor)
            {
                Color color = colorableIngredient.TryGetComp<CompColorable>().Color;
                if (colorableIngredient.def == LightsaberDefOf.Force_SyntheticCrystal)
                {
                    return ApplyHiltParts(ApplyKyberCrystalColor(__result, color), LightsaberDefOf.Force_SyntheticKyberCrystalHiltPart);
                }
                return ApplyKyberCrystalColor(__result, color);
            }

            return __result;
        }

        private static IEnumerable<Thing> ApplyKyberCrystalColor(IEnumerable<Thing> products, Color crystalColor)
        {
            foreach (var product in products)
            {
                var comp = product.TryGetComp<Comp_LightsaberBlade>();
                if (comp != null)
                {
                    comp.bladeColor = crystalColor;
                    comp.bladeColor2 = crystalColor;
                    comp.SetShaderProperties();
                }
                yield return product;
            }
        }

        private static IEnumerable<Thing> ApplyHiltParts(IEnumerable<Thing> products, HiltPartDef hiltPart)
        {
            foreach (var product in products)
            {
                var comp = product.TryGetComp<Comp_LightsaberBlade>();
                if (comp != null)
                {
                    comp.HiltManager.AddHiltPart(hiltPart);
                }
                yield return product;
            }
        }
    }

    [HarmonyPatchCategory("Crafting")]
    [HarmonyPatch(typeof(GenRecipe), "MakeRecipeProducts")]
    public static class MakeSyntheticRecipeProducts_Patch
    {
        [HarmonyPostfix]
        public static IEnumerable<Thing> Postfix(IEnumerable<Thing> __result, RecipeDef recipeDef, Pawn worker, List<Thing> ingredients, IBillGiver billGiver)
        {
            if (worker != null && worker.story != null && recipeDef.defName == "Force_CraftSyntheticCrystal")
            {
                Color blendedColor = ColorUtility.GetSyntheticCrystalColor(worker);
                return ApplyColorToProducts(__result, blendedColor);
            }
            return __result;
        }

        private static IEnumerable<Thing> ApplyColorToProducts(IEnumerable<Thing> products, Color color)
        {
            foreach (var product in products)
            {
                var comp = product.TryGetComp<CompColorable>();
                if (comp != null)
                {
                    comp.SetColor(color);
                }
                yield return product;
            }
        }
    }

    


    // ============ RENDERING & VISUALS ============

    [HarmonyPatchCategory("Rendering")]
    [HarmonyPatch(typeof(PawnRenderUtility), nameof(PawnRenderUtility.CarryWeaponOpenly))]
    public static class PawnRenderUtility_CarryWeaponOpenly_Postfix
    {
        [HarmonyPostfix]
        static void HideLightsaberWhenThrown(ref bool __result, Pawn pawn)
        {
            if (!__result) return;
            var primaryEquipment = pawn.equipment?.Primary;
            if (primaryEquipment == null) return;
            var compLightsaberBlade = primaryEquipment.TryGetComp<Comp_LightsaberBlade>();
            if (compLightsaberBlade?.IsThrowingWeapon == true)
            {
                compLightsaberBlade.ResetToZero();
                __result = false;
            }
        }
    }

    [HarmonyPatchCategory("Rendering")]
    [HarmonyPatch(typeof(PawnRenderUtility), nameof(PawnRenderUtility.CarryWeaponOpenly))]
    public static class PawnRenderUtility_CarryWeaponOpenly_PostfixIgnition
    {
        [HarmonyPostfix]
        static void IgniteLightsaberWhenDeflecting(ref bool __result, Pawn pawn)
        {
            if (__result) return;
            var primaryEquipment = pawn.equipment?.Primary;
            if (primaryEquipment == null) return;
            var compLightsaberBlade = primaryEquipment.TryGetComp<Comp_LightsaberBlade>();
            if (compLightsaberBlade?.IsAnimatingNow == true)
            {
                compLightsaberBlade.ResetToZero();
                __result = true;
            }
        }
    }

    [HarmonyPatchCategory("Rendering")]
    [HarmonyPatch(typeof(PawnRenderTree), "SetupDynamicNodes")]
    public static class PawnRenderTree_Lightsaber_Patch
    {
        private static MethodInfo addChildMethod;
        private static MethodInfo shouldAddNodeMethod;

        static PawnRenderTree_Lightsaber_Patch()
        {
            addChildMethod = typeof(PawnRenderTree).GetMethod("AddChild", BindingFlags.NonPublic | BindingFlags.Instance);
            shouldAddNodeMethod = typeof(PawnRenderTree).GetMethod("ShouldAddNodeToTree", BindingFlags.Public | BindingFlags.Instance);

            if (addChildMethod == null || shouldAddNodeMethod == null)
            {
                Log.Error("[Lightsabers] Failed to find required PawnRenderTree methods");
            }
        }

        [HarmonyPostfix]
        public static void Postfix(PawnRenderTree __instance)
        {
            try
            {
                if (__instance == null || __instance.pawn == null) return;
                if (!UnityData.IsInMainThread) return;

                if (__instance.pawn.equipment?.Primary == null) return;
                var lightsaberComp = __instance.pawn.equipment.Primary.TryGetComp<Comp_LightsaberBlade>();
                if (lightsaberComp == null) return;

                var nodesToAdd = lightsaberComp.activeRenderNodes;
                if (nodesToAdd == null || nodesToAdd.Count == 0) return;

                foreach (PawnRenderNode node in lightsaberComp.activeRenderNodes)
                {
                    if (node != null && (bool)shouldAddNodeMethod.Invoke(__instance, new object[] { node.Props }))
                    {
                        addChildMethod.Invoke(__instance, new object[] { node, null });
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error($"Exception in PawnRenderTree_Lightsaber_Patch: {ex}");
            }
        }
    }

    [HarmonyPatchCategory("Rendering")]
    [HarmonyPatch(typeof(Comp_LightsaberBlade), "Notify_Unequipped")]
    public static class PawnRenderTree_RenderNodePatch
    {
        [HarmonyPostfix]
        public static void Postfix(Pawn pawn)
        {
            pawn.Drawer?.renderer?.renderTree?.EnsureInitialized(PawnRenderFlags.None);
            pawn.Drawer.renderer.SetAllGraphicsDirty();
        }
    }


    [HarmonyPatchCategory("Rendering")]
    [HarmonyPatch(typeof(MentalState), nameof(MentalState.PostStart))]
    public static class MentalState_PostStart_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(MentalState __instance)
        {
            try
            {
                var pawn = __instance.pawn;
                if (pawn == null || !pawn.Spawned) return;

                // Get the mod extension
                var extension = __instance.def.GetModExtension<ModExtension_MentalBreakColor>();
                if (extension == null) return;

                // Check equipment
                var equipment = pawn.equipment?.Primary;
                if (equipment == null) return;

                var lightsaberComp = equipment.TryGetComp<Comp_LightsaberBlade>();
                if (lightsaberComp == null) return;

                lightsaberComp.bladeColor = extension.bladeColor;
                lightsaberComp.bladeColor2 = extension.bladeColor;
                lightsaberComp.SetShaderProperties();
            }
            catch (Exception ex)
            {
                Log.Error($"Error in MentalState PostStart postfix: {ex}");
            }
        }
    }

    
}
