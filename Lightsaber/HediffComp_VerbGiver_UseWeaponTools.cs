using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Lightsaber
{

    public class HediffComp_WeaponVerbGiver : HediffComp, IVerbOwner
    {
        public VerbTracker verbTracker;
        private List<Tool> cachedWeaponTools;
        private Thing lastWeapon;

        public HediffCompProperties_WeaponVerbGiver Props => (HediffCompProperties_WeaponVerbGiver)props;
        public VerbTracker VerbTracker
        {
            get
            {
                if (verbTracker == null)
                {
                    verbTracker = new VerbTracker(this);
                }
                return verbTracker;
            }
        }

        public List<VerbProperties> VerbProperties
        {
            get
            {
                var weapon = base.Pawn?.equipment?.Primary;
                if (weapon == null)
                    return Props?.verbs ?? new List<VerbProperties>();

                var compEquippable = weapon.TryGetComp<CompEquippable>();
                if (compEquippable != null && compEquippable.VerbProperties != null)
                {
                    return compEquippable.VerbProperties;
                }

                return Props?.verbs ?? new List<VerbProperties>();
            }
        }

        public List<Tool> Tools
        {
            get
            {
                var currentWeapon = base.Pawn?.equipment?.Primary;
                if (currentWeapon != lastWeapon || cachedWeaponTools == null)
                {
                    UpdateWeaponToolsCache(currentWeapon);
                    lastWeapon = currentWeapon;
                }

                return cachedWeaponTools ?? Props?.tools ?? new List<Tool>();
            }
        }

        Thing IVerbOwner.ConstantCaster => base.Pawn;

        ImplementOwnerTypeDef IVerbOwner.ImplementOwnerTypeDef =>
            Props?.ownerTypeOverride ?? ImplementOwnerTypeDefOf.Hediff;

        public HediffComp_WeaponVerbGiver()
        {
            verbTracker = new VerbTracker(this);
        }

        private void UpdateWeaponToolsCache(Thing weapon)
        {
            if (weapon == null)
            {
                cachedWeaponTools = null;
                return;
            }

            var newTools = new List<Tool>();
            var thingDef = weapon.def as ThingDef;
            if (thingDef?.tools != null)
            {
                newTools.AddRange(thingDef.tools);
            }

            cachedWeaponTools = newTools.Count > 0 ? newTools : null;
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Deep.Look(ref verbTracker, "verbTracker", this);

            if (Scribe.mode == LoadSaveMode.PostLoadInit && verbTracker == null)
            {
                verbTracker = new VerbTracker(this);
            }

            cachedWeaponTools = null;
            lastWeapon = null;
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            verbTracker?.VerbsTick();
            var currentWeapon = base.Pawn?.equipment?.Primary;
            if (currentWeapon != lastWeapon)
            {
                UpdateWeaponToolsCache(currentWeapon);
                lastWeapon = currentWeapon;
            }
        }

        string IVerbOwner.UniqueVerbOwnerID()
        {
            return parent.GetUniqueLoadID() + "_WeaponGiver_" + parent.comps.IndexOf(this);
        }

        bool IVerbOwner.VerbsStillUsableBy(Pawn p)
        {
            return p.health.hediffSet.hediffs.Contains(parent) &&
                   p.equipment?.Primary != null;
        }
    }

    // Properties class
    public class HediffCompProperties_WeaponVerbGiver : HediffCompProperties
    {
        public List<VerbProperties> verbs;
        public List<Tool> tools;
        public ImplementOwnerTypeDef ownerTypeOverride;
        public HediffCompProperties_WeaponVerbGiver()
        {
            compClass = typeof(HediffComp_WeaponVerbGiver);
        }
    }
}
