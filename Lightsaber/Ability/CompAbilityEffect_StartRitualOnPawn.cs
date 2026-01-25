using RimWorld;
using System;
using System.Collections.Generic;
using Verse;

namespace Lightsaber.Ability
{
    internal class CompAbilityEffect_StartRitualOnPawn : CompAbilityEffect_StartRitual
    {
        public new CompProperties_AbilityStartRitualOnPawn Props => (CompProperties_AbilityStartRitualOnPawn)props;

        protected virtual Precept_Ritual RitualForTarget(Pawn pawn)
        {
            return base.Ritual;
        }

        public override Window ConfirmationDialog(LocalTargetInfo target, Action confirmAction)
        {
            Pawn pawn = target.Pawn;
            Precept_Ritual precept_Ritual = RitualForTarget(pawn);
            TargetInfo targetInfo = TargetInfo.Invalid;
            if (precept_Ritual.targetFilter != null)
            {
                targetInfo = precept_Ritual.targetFilter.BestTarget(parent.pawn, target.ToTargetInfo(parent.pawn.MapHeld));
            }

            var roles = new Dictionary<string, Pawn>();

            // Add target role if specified
            if (!string.IsNullOrEmpty(Props.targetRoleId))
            {
                roles.Add(Props.targetRoleId, pawn);
            }

            // Add caster role if specified
            if (!string.IsNullOrEmpty(Props.casterRoleId))
            {
                roles.Add(Props.casterRoleId, parent.pawn);
            }

            return precept_Ritual.GetRitualBeginWindow(targetInfo, null, confirmAction, parent.pawn, roles);
        }
    }

    public class CompProperties_AbilityStartRitualOnPawn : CompProperties_AbilityStartRitual
    {
        [NoTranslate]
        public string targetRoleId;

        [NoTranslate]
        public string casterRoleId;

        public CompProperties_AbilityStartRitualOnPawn()
        {
            compClass = typeof(CompAbilityEffect_StartRitualOnPawn);
        }
    }

}
