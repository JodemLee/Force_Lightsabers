using RimWorld;
using System.Linq;
using Verse;
using Verse.AI;

namespace Lightsaber
{
    public class MentalState_LightsaberDuel : MentalState
    {
        // Configuration properties (set via XML)
        public float minDistOpponentWhenMoving = 1.9f;
        public float maxFightMoveDist = 2.3f;
        public float chanceToMoveClose = 0.2f;
        public float chanceToRetreat = 0.3f;
        public float chanceToSprint = 0.5f;
        public IntRange retreatDistanceRange = new IntRange(2, 4);
        public IntRange expiryIntervalRange = new IntRange(30, 60);

        // The opponent pawn
        public Pawn opponent;

        // Duel center (where the duel started)
        public IntVec3 duelCenter;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref opponent, "opponent");
            Scribe_Values.Look(ref duelCenter, "duelCenter");

            // Save configuration if needed, though usually set via XML
            Scribe_Values.Look(ref minDistOpponentWhenMoving, "minDistOpponentWhenMoving", 1.9f);
            Scribe_Values.Look(ref maxFightMoveDist, "maxFightMoveDist", 2.3f);
            Scribe_Values.Look(ref chanceToMoveClose, "chanceToMoveClose", 0.2f);
            Scribe_Values.Look(ref chanceToRetreat, "chanceToRetreat", 0.3f);
            Scribe_Values.Look(ref chanceToSprint, "chanceToSprint", 0.5f);
            Scribe_Values.Look(ref retreatDistanceRange, "retreatDistanceRange", new IntRange(2, 4));
            Scribe_Values.Look(ref expiryIntervalRange, "expiryIntervalRange", new IntRange(30, 60));
        }

        public override void PostStart(string reason)
        {
            base.PostStart(reason);

            // Set duel center to current position
            duelCenter = pawn.Position;


            if (opponent != null)
            {
                // Make the opponent also enter this mental state
                if (opponent.mindState.mentalStateHandler.TryStartMentalState(def, null, false, false, false))
                {
                    MentalState_LightsaberDuel opponentState = opponent.MentalState as MentalState_LightsaberDuel;
                    if (opponentState != null)
                    {
                        opponentState.opponent = pawn;
                        opponentState.duelCenter = duelCenter;
                    }
                }
            }
        }

        public override void MentalStateTick(int delta)
        {
            base.MentalStateTick(delta);

            // Check if duel should end
            if (opponent == null || opponent.Dead || opponent.Downed ||
                !pawn.Spawned || !opponent.Spawned ||
                pawn.Position.DistanceTo(opponent.Position) > 25f)
            {
                RecoverFromState();
                opponent?.MentalState?.RecoverFromState();
            }
        }

        public override void PostEnd()
        {
            base.PostEnd();

            // Clear enemy target
            pawn.mindState.enemyTarget = null;

            // Stop any combat jobs
            pawn.jobs.StopAll();
        }

        public override bool ForceHostileTo(Thing t)
        {
            // Only be hostile to the specific opponent
            return t == opponent;
        }

        public override TaggedString GetBeginLetterText()
        {
            if (opponent != null)
            {
                return "LightsaberDuelStarted".Translate(pawn.NameShortColored, opponent.NameShortColored);
            }
            return base.GetBeginLetterText();
        }
    }

    public class JobGiver_LightsaberDuelMental : ThinkNode_JobGiver
    {
        // Configuration properties
        public float minDistOpponentWhenMoving = 1.9f;
        public float maxFightMoveDist = 2.3f;
        public float chanceToMoveClose = 0.2f;
        public float chanceToRetreat = 0.3f;
        public float chanceToSprint = 0.5f;
        public IntRange retreatDistanceRange = new IntRange(2, 4);
        public IntRange expiryIntervalRange = new IntRange(30, 60);
        public IntRange meleeAttackExpiryInterval = new IntRange(300, 500);
        public bool enablePathValidation = true;
        public bool checkOpponentPath = true;

        public override ThinkNode DeepCopy(bool resolve = true)
        {
            JobGiver_LightsaberDuelMental obj = (JobGiver_LightsaberDuelMental)base.DeepCopy(resolve);
            obj.minDistOpponentWhenMoving = minDistOpponentWhenMoving;
            obj.maxFightMoveDist = maxFightMoveDist;
            obj.chanceToMoveClose = chanceToMoveClose;
            obj.chanceToRetreat = chanceToRetreat;
            obj.chanceToSprint = chanceToSprint;
            obj.retreatDistanceRange = retreatDistanceRange;
            obj.expiryIntervalRange = expiryIntervalRange;
            obj.meleeAttackExpiryInterval = meleeAttackExpiryInterval;
            obj.enablePathValidation = enablePathValidation;
            obj.checkOpponentPath = checkOpponentPath;
            return obj;
        }

        protected override Job TryGiveJob(Pawn pawn)
        {
            MentalState_LightsaberDuel duelState = pawn.MentalState as MentalState_LightsaberDuel;
            if (duelState == null || duelState.opponent == null || duelState.opponent.Dead)
                return CreateIdleJob(pawn);

            // Update enemy target
            pawn.mindState.enemyTarget = duelState.opponent;

            if (pawn.CanReach(duelState.opponent, PathEndMode.Touch, Danger.Deadly) &&
                pawn.Position.DistanceTo(duelState.opponent.Position) <= 1.5f)
            {
                // Attack if in melee range
                return CreateMeleeAttackJob(pawn, duelState.opponent);
            }
            else
            {
                // Move tactically if not in range
                LocalTargetInfo moveTarget = GetMoveTarget(pawn, duelState);
                return CreateDuelMovementJob(pawn, moveTarget, duelState.opponent);
            }
        }

        private Job CreateIdleJob(Pawn pawn)
        {
            Job job = JobMaker.MakeJob(JobDefOf.Wait);
            job.expiryInterval = 60;
            return job;
        }

        private Job CreateMeleeAttackJob(Pawn pawn, Thing enemyTarget)
        {
            Job job = JobMaker.MakeJob(JobDefOf.AttackMelee, enemyTarget);
            job.expiryInterval = meleeAttackExpiryInterval.RandomInRange;
            job.checkOverrideOnExpire = true;
            job.expireRequiresEnemiesNearby = true;
            job.killIncappedTarget = false;
            return job;
        }

        private Job CreateDuelMovementJob(Pawn pawn, LocalTargetInfo target, Pawn opponent)
        {
            Job job = JobMaker.MakeJob(JobDefOf.Goto, target, opponent);
            job.checkOverrideOnExpire = true;
            job.expiryInterval = expiryIntervalRange.RandomInRange;

            // Use configurable sprint chance
            job.locomotionUrgency = Rand.Value < chanceToSprint
                ? LocomotionUrgency.Sprint
                : LocomotionUrgency.Walk;

            return job;
        }

        private LocalTargetInfo GetMoveTarget(Pawn pawn, MentalState_LightsaberDuel duelState)
        {
            Pawn opponent = duelState.opponent;
            if (opponent == null || opponent.Dead)
                return pawn.Position;

            float rand = Rand.Value;
            IntVec3 baseTarget = duelState.duelCenter;

            if (rand < chanceToMoveClose)
            {
                // Move closer to opponent
                IntVec3 target = GenRadial.RadialCellsAround(opponent.Position, minDistOpponentWhenMoving * 0.8f, false)
                    .Where(c => IsValidDuelMoveCell(pawn, c, opponent, baseTarget, opponent.Position))
                    .RandomElementWithFallback(IntVec3.Invalid);

                if (target.IsValid) return target;
            }
            else if (rand < chanceToRetreat) // Retreat
            {
                // Calculate direction away from opponent
                IntVec3 retreatDir = (pawn.Position - opponent.Position);

                if (retreatDir.LengthHorizontalSquared > 0)
                {
                    retreatDir = new IntVec3(
                        retreatDir.x > 0 ? 1 : (retreatDir.x < 0 ? -1 : 0),
                        retreatDir.y > 0 ? 1 : (retreatDir.y < 0 ? -1 : 0),
                        retreatDir.z > 0 ? 1 : (retreatDir.z < 0 ? -1 : 0)
                    );

                    // Use configurable retreat distance
                    IntVec3 target = pawn.Position + (retreatDir * retreatDistanceRange.RandomInRange);

                    if (IsValidDuelMoveCell(pawn, target, opponent, baseTarget, opponent.Position))
                        return target;
                }
            }

            // Default: Circle opponent
            return RCellFinder.RandomWanderDestFor(
                pawn, baseTarget, maxFightMoveDist,
                (p, c, r) => IsValidDuelMoveCell(p, c, opponent, baseTarget, opponent.Position),
                Danger.Deadly
            );
        }

        private bool IsValidDuelMoveCell(Pawn pawn, IntVec3 cell, Pawn opponent, IntVec3 duelCenter, IntVec3 opponentTarget)
        {
            // Early exit if cell is invalid
            if (cell == pawn.Position ||
                !cell.Standable(pawn.Map) ||
                !pawn.CanReserveAndReach(cell, PathEndMode.OnCell, Danger.Deadly) ||
                cell.DistanceTo(duelCenter) > maxFightMoveDist)
            {
                return false;
            }

            // Avoid moving too close to the opponent
            if (cell.DistanceTo(opponent.Position) < minDistOpponentWhenMoving ||
                (opponentTarget.IsValid && cell.DistanceTo(opponentTarget) < minDistOpponentWhenMoving))
            {
                return false;
            }

            // Optional path validation
            if (enablePathValidation)
            {
                using (PawnPath path = pawn.Map.pathFinder.FindPathNow(pawn.Position, cell, pawn))
                {
                    foreach (IntVec3 node in path.NodesReversed)
                    {
                        if (node.DistanceTo(opponent.Position) < minDistOpponentWhenMoving ||
                            node.DistanceTo(duelCenter) > maxFightMoveDist)
                        {
                            return false;
                        }
                    }

                    // Optional opponent path checking
                    if (checkOpponentPath && opponentTarget.IsValid && opponent.pather.curPath != null)
                    {
                        foreach (IntVec3 opponentNode in opponent.pather.curPath.NodesReversed)
                        {
                            if (opponentNode.DistanceTo(pawn.Position) < minDistOpponentWhenMoving ||
                                opponentNode.DistanceTo(duelCenter) > maxFightMoveDist)
                            {
                                return false;
                            }
                        }
                    }
                }
            }

            return true;
        }
    }
}