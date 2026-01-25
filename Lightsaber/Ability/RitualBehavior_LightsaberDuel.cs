using Lightsaber.Dueling_System;
using RimWorld;
using System.Collections.Generic;
using Verse;
using Verse.AI.Group;
using Verse.Sound;

namespace Lightsaber
{
    internal class RitualBehavior_LightsaberDuel : RitualBehaviorWorker
    {
        private Sustainer soundPlaying;

        public override Sustainer SoundPlaying => soundPlaying;

        private int MinSpectatorCells => Props?.minSpectatorCells ?? 20;
        private int RequiredDuelistCells => Props?.requiredDuelistCells ?? 2;
        private float PreviewRingRadius => Props?.previewRingRadius ?? 5.9f;

        private IntRange RadiusRangeSpectators => Props?.radiusRangeSpectators ?? new IntRange(5, 7);
        private int RadiusRangeLeader => Props?.radiusRangeLeader ?? 3;
        private int RadiusRangeDuelists => Props?.radiusRangeDuelists ?? 2;

        private SoundDef DuelMusicSoundDef => Props?.duelMusicSoundDef ?? SoundDefOf.DuelMusic;

        private RitualBehaviorProperties_LightsaberDuel Props =>
            def.GetModExtension<RitualBehaviorProperties_LightsaberDuel>();

        public RitualBehavior_LightsaberDuel() { }

        public RitualBehavior_LightsaberDuel(RitualBehaviorDef def) : base(def) { }

        public override string CanStartRitualNow(TargetInfo target, Precept_Ritual ritual, Pawn selectedPawn = null, Dictionary<string, Pawn> forcedForRole = null)
        {
            string baseError = base.CanStartRitualNow(target, ritual, selectedPawn, forcedForRole);
            if (baseError != null)
            {
                return baseError;
            }

            if (target.Map == null)
            {
                return "Invalid target map.";
            }

            Room room = target.Cell.GetRoom(target.Map);
            if (room == null)
            {
                return "Target must be indoors.";
            }

            if (CountStandableCellsInRange(target, room, new IntRange(RadiusRangeLeader, RadiusRangeLeader)) < 1)
            {
                return "CantStartNotEnoughSpaceDuelSpeaker".Translate(RadiusRangeLeader.Named("MINRADIUS"));
            }

            if (CountStandableCellsInRange(target, room, new IntRange(RadiusRangeDuelists, RadiusRangeDuelists)) < RequiredDuelistCells)
            {
                return "CantStartNotEnoughSpaceDuelDuelists".Translate(RadiusRangeSpectators.Average.Named("MINRADIUS"), RequiredDuelistCells);
            }

            if (CountStandableCellsInRange(target, room, RadiusRangeSpectators) < MinSpectatorCells)
            {
                return "CantStartNotEnoughSpaceDuelSpectators".Translate(RadiusRangeSpectators.Average.Named("MINRADIUS"), MinSpectatorCells);
            }

            return null;
        }

        private int CountStandableCellsInRange(TargetInfo target, Room room, IntRange range)
        {
            int count = 0;
            foreach (IntVec3 cell in CellRect.CenteredOn(target.Cell, range.max))
            {
                float distance = cell.DistanceTo(target.Cell);
                if (distance >= range.min &&
                    distance <= range.max &&
                    cell.Standable(target.Map) &&
                    cell.GetRoom(target.Map) == room)
                {
                    count++;
                }
            }
            return count;
        }

        protected override LordJob CreateLordJob(TargetInfo target, Pawn organizer, Precept_Ritual ritual, RitualObligation obligation, RitualRoleAssignments assignments)
        {
            return new LordJob_Ritual_LightsaberDuel(target, ritual, obligation, def.stages, assignments, organizer);
        }

        public override void Tick(LordJob_Ritual ritual)
        {
            base.Tick(ritual);
            if (ritual?.StageIndex == 4)
            {
                if (soundPlaying == null || soundPlaying.Ended)
                {
                    TargetInfo selectedTarget = ritual.selectedTarget;
                    soundPlaying = DuelMusicSoundDef.TrySpawnSustainer(
                        SoundInfo.InMap(new TargetInfo(selectedTarget.Cell, selectedTarget.Map),
                        MaintenanceType.PerTick));
                }
                soundPlaying?.Maintain();
            }
        }

        public override void Cleanup(LordJob_Ritual ritual)
        {
            soundPlaying?.End();
            soundPlaying = null;
        }

        public override void DrawPreviewOnTarget(TargetInfo targetInfo)
        {
            base.DrawPreviewOnTarget(targetInfo);
            GenDraw.DrawRadiusRing(targetInfo.CenterCell, PreviewRingRadius);
        }
    }
}
