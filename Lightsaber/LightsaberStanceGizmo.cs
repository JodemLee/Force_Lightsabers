using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace Lightsaber
{
    [StaticConstructorOnStartup]
    public class Gizmo_LightsaberStance : Gizmo
    {
        private readonly Pawn pawn;
        private readonly Hediff hediff;
        private readonly Thing weapon;
        public List<StanceData> stanceDataList;
        private string[] severityTips;
        private const float ButtonWidth = 75f;
        private const float ButtonHeight = 75f;
        private DefStanceAngles extension;


        public Gizmo_LightsaberStance(Pawn pawn, Hediff hediff, Thing weapon)
        {
            this.pawn = pawn;
            this.hediff = hediff;
            this.weapon = weapon;

            // Cache the extension
            extension = weapon.def.GetModExtension<DefStanceAngles>() ?? hediff.def.GetModExtension<DefStanceAngles>();
            stanceDataList = extension?.stanceData ?? new List<StanceData>();

            // Initialize severityTips
            severityTips = stanceDataList.Count > 0
                ? stanceDataList.Select(s => s.StanceString ?? "Unknown").ToArray()
                : new string[] { "Default Tooltip" };
        }

        public override float GetWidth(float maxWidth) => ButtonWidth;

        private string GetTipForSeverity(float severity)
        {
            var stanceData = extension?.GetStanceDataForSeverity(severity);
            return stanceData?.StanceString ?? "Default Tip";
        }

        private Texture2D GetStanceIconForSeverity(float severity)
        {
            var stanceData = extension?.GetStanceDataForSeverity(severity);
            if (stanceData != null)
            {
                if (string.IsNullOrEmpty(stanceData.StanceIconPath))
                {
                    return null;
                }
                return ContentFinder<Texture2D>.Get(stanceData.StanceIconPath, true);
            }
            return null;
        }

        public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms parms)
        {
            Rect rect = new Rect(topLeft.x, topLeft.y, GetWidth(maxWidth), ButtonHeight);
            Widgets.DrawMenuSection(rect);

            float currentSeverity = GetCurrentSeverity();
            Texture2D texture = GetStanceIconForSeverity(currentSeverity);

            if (texture != null)
            {
                Rect buttonRect = new Rect(rect.x, rect.y, texture.width, texture.height);
                Widgets.DrawTextureFitted(buttonRect, texture, 1f);
                Widgets.DrawHighlightIfMouseover(buttonRect);
                TooltipHandler.TipRegion(buttonRect, GetTipForSeverity(currentSeverity));
            }
            else
            {
                Log.Warning("Texture for severity " + currentSeverity + " is null.");
            }

            if (Widgets.ButtonInvisible(new Rect(rect.x, rect.y, ButtonWidth, ButtonHeight)))
            {
                Find.WindowStack.Add(new Dialog_LightsaberStance(pawn, hediff, weapon, stanceDataList, severityTips));
            }

            return new GizmoResult(GizmoState.Clear);
        }

        public override bool GroupsWith(Gizmo other)
        {
            return other is Gizmo_LightsaberStance otherGizmo && otherGizmo.weapon == this.weapon;
        }

        public float GetCurrentSeverity()
        {
            float severity = pawn.health.hediffSet.GetFirstHediffOfDef(hediff.def)?.Severity ?? 0f;
            return severity;
        }
    }


    public class DefStanceAngles : DefModExtension
    {
        public List<StanceData> stanceData;
        public float transitionDuration = 0.3f;  // Smooth transition between saber stances
        public string defaultStanceID = "neutral";

        private Dictionary<string, StanceData> stanceLookup;

        public void InitializeLookup()
        {
            if (stanceLookup != null) return;

            stanceLookup = new Dictionary<string, StanceData>();
            foreach (var stance in stanceData)
            {
                if (!string.IsNullOrEmpty(stance.StanceID))
                    stanceLookup[stance.StanceID] = stance;
            }
        }

        public StanceData GetStanceDataForSeverity(float severity)
        {
            if (stanceData == null || stanceData.Count == 0)
                return null;

            StanceData closestMatch = null;
            float smallestDifference = float.MaxValue;

            foreach (StanceData stance in stanceData)
            {
                if (severity >= stance.MinSeverity)
                {
                    float difference = severity - stance.MinSeverity;
                    if (difference < smallestDifference)
                    {
                        smallestDifference = difference;
                        closestMatch = stance;
                    }
                }
            }

            return closestMatch ?? GetStanceByID(defaultStanceID) ?? stanceData[0];
        }

        public StanceData GetStanceByID(string stanceID)
        {
            if (stanceLookup == null) InitializeLookup();
            if (string.IsNullOrEmpty(stanceID)) return null;
            return stanceLookup.TryGetValue(stanceID, out var stance) ? stance : null;
        }

        public Texture2D GetStanceIcon(StanceData stance)
        {
            if (stance == null || string.IsNullOrEmpty(stance.StanceIconPath))
                return BaseContent.BadTex;
            return ContentFinder<Texture2D>.Get(stance.StanceIconPath, false) ?? BaseContent.BadTex;
        }

        // Lightsaber combat effectiveness
        public bool IsStrongAgainst(string attackerStance, string defenderStance)
        {
            if (attackerStance == defenderStance) return false;
            var data = GetStanceByID(attackerStance);
            return data?.StrongAgainst.Contains(defenderStance) ?? false;
        }

        public bool IsWeakAgainst(string attackerStance, string defenderStance)
        {
            if (attackerStance == defenderStance) return false;
            var data = GetStanceByID(attackerStance);
            return data?.WeakAgainst.Contains(defenderStance) ?? false;
        }

        public float GetSaberCombatMultiplier(string attackerStance, string defenderStance)
        {
            if (IsStrongAgainst(attackerStance, defenderStance))
                return 1.3f;  // 30% advantage in lightsaber clashes
            if (IsWeakAgainst(attackerStance, defenderStance))
                return 0.7f;  // 30% disadvantage
            return 1f;
        }
    }

    public class StanceData : IExposable
    {
        // Core stance info
        public string StanceID;
        public float MinSeverity;
        public string StanceIconPath = BaseContent.BadTexPath;
        public string StanceString;
        public string ShortLabel;

        // Lightsaber positioning
        public float Angle;       // Blade angle in degrees
        public Vector3 Offset;    // Blade position offset

        // Lightsaber combat traits
        public List<string> StrongAgainst = new List<string>();
        public List<string> WeakAgainst = new List<string>();

        // Melee combat modifiers
        public float AttackSpeed = 1f;      // Multiplier for swing speed
        public float ParryChance = 1f;      // Chance to deflect incoming attacks

        public void ExposeData()
        {
            Scribe_Values.Look(ref StanceID, "StanceID");
            Scribe_Values.Look(ref MinSeverity, "MinSeverity");
            Scribe_Values.Look(ref StanceIconPath, "StanceIconPath");
            Scribe_Values.Look(ref StanceString, "StanceString");
            Scribe_Values.Look(ref ShortLabel, "ShortLabel");
            Scribe_Values.Look(ref Angle, "Angle");
            Scribe_Values.Look(ref Offset, "Offset");

            Scribe_Values.Look(ref AttackSpeed, "AttackSpeed", 1f);
            Scribe_Values.Look(ref ParryChance, "ParryChance", 1f);

            Scribe_Collections.Look(ref StrongAgainst, "StrongAgainst", LookMode.Value);
            Scribe_Collections.Look(ref WeakAgainst, "WeakAgainst", LookMode.Value);
        }
    }
}


