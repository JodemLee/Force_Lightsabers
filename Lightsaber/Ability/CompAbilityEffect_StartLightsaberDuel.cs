using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Lightsaber.Ability
{
    internal class CompAbilityEffect_StartLightsaberDuel : CompAbilityEffect
    {
        public new CompProperties_AbilityStartLightsaberDuel Props => (CompProperties_AbilityStartLightsaberDuel)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);

            Pawn caster = parent.pawn;
            Pawn targetPawn = target.Pawn;

            if (caster == null || targetPawn == null)
                return;

            // Start mental state for both pawns
            if (caster.mindState.mentalStateHandler.TryStartMentalState(Props.duelMentalState, null, false, false, false))
            {
                MentalState_LightsaberDuel casterState = caster.MentalState as MentalState_LightsaberDuel;
                if (casterState != null)
                {
                    casterState.opponent = targetPawn;
                    casterState.duelCenter = caster.Position;
                }
            }

            if (targetPawn.mindState.mentalStateHandler.TryStartMentalState(Props.duelMentalState, null, false, false, false))
            {
                MentalState_LightsaberDuel targetState = targetPawn.MentalState as MentalState_LightsaberDuel;
                if (targetState != null)
                {
                    targetState.opponent = caster;
                    targetState.duelCenter = caster.Position;
                }
            }

            // Optional: Send message
            if (!Props.duelStartMessage.NullOrEmpty())
            {
                Messages.Message(Props.duelStartMessage.Formatted(caster.NameShortColored, targetPawn.NameShortColored),
                    caster, MessageTypeDefOf.NeutralEvent);
            }
        }

        public override bool CanApplyOn(LocalTargetInfo target, LocalTargetInfo dest)
        {
            if (!base.CanApplyOn(target, dest))
                return false;

            Pawn targetPawn = target.Pawn;
            return targetPawn != null &&
                   targetPawn != parent.pawn &&
                   targetPawn.RaceProps.Humanlike &&
                   !targetPawn.Dead &&
                   !targetPawn.Downed;
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn targetPawn = target.Pawn;
            if (targetPawn != null && targetPawn == parent.pawn)
            {
                if (throwMessages)
                {
                    Messages.Message("CannotTargetSelf".Translate(), parent.pawn, MessageTypeDefOf.RejectInput, false);
                }
                return false;
            }

            return base.Valid(target, throwMessages);
        }
    }

    public class CompProperties_AbilityStartLightsaberDuel : CompProperties_AbilityEffect
    {
        public MentalStateDef duelMentalState;
        public SoundDef duelStartSound;
        public string duelStartMessage;

        public CompProperties_AbilityStartLightsaberDuel()
        {
            compClass = typeof(CompAbilityEffect_StartLightsaberDuel);
        }
    }
}
