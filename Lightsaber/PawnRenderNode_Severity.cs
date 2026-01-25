using RimWorld;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Lightsaber
{
    public class PawnRenderNodeProperties_Severity : PawnRenderNodeProperties_Weapons
    {
        public HediffDef requiredHediff;
        public float minSeverity = 0f;
        public float maxSeverity = 1f;
        public bool useSeverityForOpacity = false;
        public bool mirrorWeaponPosition = false;

        public PawnRenderNodeProperties_Severity()
        {
            nodeClass = typeof(PawnRenderNode_SeverityWeapon);
            workerClass = typeof(PawnRenderNodeWorker_SeverityWeapon);
        }
    }

    public class PawnRenderNode_SeverityWeapon : PawnRenderNode_AnimatedWeapon
    {
        public PawnRenderNode_SeverityWeapon(Pawn pawn, PawnRenderNodeProperties props, PawnRenderTree tree)
            : base(pawn, props, tree)
        {
        }

        public bool IsValidForHediff(Pawn pawn)
        {
            if (props is not PawnRenderNodeProperties_Severity severityProps)
                return true;

            if (severityProps.requiredHediff == null)
                return true;

            var hediff = pawn.health?.hediffSet?.GetFirstHediffOfDef(severityProps.requiredHediff);
            if (hediff == null)
                return false;

            return hediff.Severity >= severityProps.minSeverity &&
                   hediff.Severity <= severityProps.maxSeverity;
        }

        public float GetSeverityOpacity(Pawn pawn)
        {
            if (props is not PawnRenderNodeProperties_Severity severityProps)
                return 1f;

            if (!severityProps.useSeverityForOpacity || severityProps.requiredHediff == null)
                return 1f;

            var hediff = pawn.health?.hediffSet?.GetFirstHediffOfDef(severityProps.requiredHediff);
            if (hediff == null)
                return 0f;

            if (severityProps.maxSeverity <= severityProps.minSeverity)
                return 1f;

            return Mathf.Clamp01((hediff.Severity - severityProps.minSeverity) /
                                (severityProps.maxSeverity - severityProps.minSeverity));
        }

    }

    public class PawnRenderNodeWorker_SeverityWeapon : PawnRenderNodeWorker_AnimatedWeapon
    {
        public override bool CanDrawNow(PawnRenderNode node, PawnDrawParms parms)
        {
            if (!base.CanDrawNow(node, parms))
                return false;

            if (node is PawnRenderNode_SeverityWeapon severityNode)
            {
                return severityNode.IsValidForHediff(parms.pawn);
            }

            return true;
        }

        public override void PostDraw(PawnRenderNode node, PawnDrawParms parms, Mesh mesh, Matrix4x4 matrix)
        {
            if (!(node is PawnRenderNode_SeverityWeapon severityNode) ||
                !severityNode.IsValidForHediff(parms.pawn) ||
                parms.pawn?.equipment?.Primary == null)
            {
                base.PostDraw(node, parms, mesh, matrix);
                return;
            }

            var lightsaberComp = parms.pawn.equipment.Primary.TryGetComp<Comp_LightsaberBlade>();
            if (lightsaberComp == null)
            {
                base.PostDraw(node, parms, mesh, matrix);
                return;
            }

            var props = node.Props as PawnRenderNodeProperties_Severity;
            if (props == null)
            {
                base.PostDraw(node, parms, mesh, matrix);
                return;
            }

            Vector3 drawLoc = parms.pawn.DrawPos;
            float aimAngle = parms.facing.AsAngle;

            // Check if weapon is carried openly
            bool isCarriedOpenly = PawnRenderUtility.CarryWeaponOpenly(parms.pawn);

            if (isCarriedOpenly)
            {
                // Apply the same Z offsets as PawnRenderUtility.DrawCarriedWeapon
                float equipmentDrawDistanceFactor = parms.pawn.ageTracker.CurLifeStage.equipmentDrawDistanceFactor;

                switch (parms.facing.AsInt)
                {
                    case 0: // North
                        drawLoc += new Vector3(0f, 0f, -0.11f) * equipmentDrawDistanceFactor;
                        aimAngle = 143f;
                        break;
                    case 1: // East
                        drawLoc += new Vector3(0.22f, 0f, -0.22f) * equipmentDrawDistanceFactor;
                        aimAngle = 143f;
                        break;
                    case 2: // South
                        drawLoc += new Vector3(0f, 0f, -0.22f) * equipmentDrawDistanceFactor;
                        aimAngle = 143f;
                        break;
                    case 3: // West
                        drawLoc += new Vector3(-0.22f, 0f, -0.22f) * equipmentDrawDistanceFactor;
                        aimAngle = 217f;
                        break;
                }
            }

            float angle = aimAngle - 90f;
            bool flip = false;

            if (aimAngle > 20f && aimAngle < 160f)
            {
                angle += parms.pawn.equipment.Primary.def.equippedAngleOffset;
            }
            else if (aimAngle > 200f && aimAngle < 340f)
            {
                flip = true;
                angle -= 180f;
                angle -= parms.pawn.equipment.Primary.def.equippedAngleOffset;
            }
            else
            {
                angle += parms.pawn.equipment.Primary.def.equippedAngleOffset;
            }

            angle %= 360f;
            angle = lightsaberComp.CurrentRotation;

            CompEquippable compEquippable = parms.pawn.equipment.Primary.TryGetComp<CompEquippable>();
            if (compEquippable != null)
            {
                EquipmentUtility.Recoil(parms.pawn.equipment.Primary.def,
                    EquipmentUtility.GetRecoilVerb(compEquippable.AllVerbs),
                    out Vector3 drawOffset, out float angleOffset, aimAngle);
                drawLoc += drawOffset;
                angle += angleOffset;
            }

            if (lightsaberComp.IsAnimatingNow)
            {
                float animationTicks = lightsaberComp.AnimationDeflectionTicks;
                if (!Find.TickManager.Paused && lightsaberComp.IsAnimatingNow)
                    lightsaberComp.AnimationDeflectionTicks -= 10;

                float targetAngle = lightsaberComp.LastInterceptAngle;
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

            Vector3 offset = lightsaberComp?.CurrentDrawOffset ?? Vector3.zero;

            if (props.mirrorWeaponPosition)
            {
                offset = new Vector3(-offset.x, offset.y, offset.z);
            }

            bool shouldFlipGraphic = props.mirrorWeaponPosition ? true : flip;

            LightsaberGraphicsUtil.DrawLightsaberGraphics(
                parms.pawn.equipment.Primary,
                drawLoc + offset,
                angle,
                shouldFlipGraphic,
                lightsaberComp
            );
        }

        public override Vector3 OffsetFor(PawnRenderNode node, PawnDrawParms parms, out Vector3 pivot)
        {
            var props = node.Props as PawnRenderNodeProperties_Severity;
            if (props != null && props.mirrorWeaponPosition)
            {
                pivot = Vector3.zero;
                return Vector3.zero;
            }

            return base.OffsetFor(node, parms, out pivot);
        }

        public override Quaternion RotationFor(PawnRenderNode node, PawnDrawParms parms)
        {
            var props = node.Props as PawnRenderNodeProperties_Severity;
            if (props != null && props.mirrorWeaponPosition)
            {
                return Quaternion.identity;
            }

            return base.RotationFor(node, parms);
        }

        public override Vector3 ScaleFor(PawnRenderNode node, PawnDrawParms parms)
        {
            var props = node.Props as PawnRenderNodeProperties_Severity;
            if (props != null && props.mirrorWeaponPosition)
            {
                return Vector3.one;
            }

            return base.ScaleFor(node, parms);
        }
    }
}