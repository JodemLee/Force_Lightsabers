using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace Lightsaber
{
    public class Dialog_LightsaberStance : Window
    {
        private readonly Pawn pawn;
        private readonly Hediff hediff;
        private readonly Thing weapon;
        private readonly string[] severityTips;
        private readonly List<StanceData> stanceDataList;

        private Texture2D[] stanceTextures;
        private List<float> stanceAngles;
        private List<Vector3> drawOffsets;
        private int selectedStance;
        private int selectedTab = 0;

        private readonly List<float> defaultStanceAngles;
        private readonly List<Vector3> defaultDrawOffsets;
        private Vector2 scrollPosition = Vector2.zero;
        private Vector2 listScrollPosition = Vector2.zero;
        private Vector2 descriptionScrollPosition = Vector2.zero;
        private Vector2 statsScrollPosition = Vector2.zero;

        private List<float> lastSavedStanceAngles;
        private List<Vector3> lastSavedDrawOffsets;

        public Dialog_LightsaberStance(Pawn pawn, Hediff hediff, Thing weapon, List<StanceData> stanceDataList, string[] severityTips)
        {
            this.pawn = pawn;
            this.hediff = hediff;
            this.weapon = weapon;
            this.stanceDataList = stanceDataList ?? throw new ArgumentNullException(nameof(stanceDataList));
            this.severityTips = severityTips;

            stanceTextures = stanceDataList.Select(s => ContentFinder<Texture2D>.Get(s.StanceIconPath, true)).ToArray();

            defaultStanceAngles = stanceDataList.Select(s => s.Angle).ToList();
            defaultDrawOffsets = stanceDataList.Select(s => s.Offset).ToList();

            var lightsaberStanceComp = weapon.TryGetComp<Comp_LightsaberStance>();
            stanceAngles = lightsaberStanceComp?.savedStanceAngles ?? new List<float>(defaultStanceAngles);
            drawOffsets = lightsaberStanceComp?.savedDrawOffsets ?? new List<Vector3>(defaultDrawOffsets);

            lastSavedStanceAngles = new List<float>(stanceAngles);
            lastSavedDrawOffsets = new List<Vector3>(drawOffsets);

            InitializeLists();

            float currentSeverity = GetCurrentSeverity();
            selectedStance = GetClosestStanceIndex(currentSeverity);

            this.forcePause = true;
            this.doCloseX = true;
            this.absorbInputAroundWindow = true;
            this.closeOnClickedOutside = false;
        }

        private int GetClosestStanceIndex(float severity)
        {
            int closestIndex = 0;
            float closestDifference = float.MaxValue;

            for (int i = 0; i < stanceDataList.Count; i++)
            {
                float stanceSeverity = stanceDataList[i].MinSeverity;
                float difference = Mathf.Abs(severity - stanceSeverity);

                if (difference < closestDifference)
                {
                    closestDifference = difference;
                    closestIndex = i;
                }
            }

            return closestIndex;
        }

        private float GetCurrentSeverity()
        {
            return pawn.health.hediffSet.GetFirstHediffOfDef(hediff.def)?.Severity ?? 0f;
        }

        private void InitializeLists()
        {
            while (stanceAngles.Count < stanceDataList.Count)
            {
                stanceAngles.Add(lastSavedStanceAngles.Count > stanceAngles.Count ? lastSavedStanceAngles[stanceAngles.Count] : defaultStanceAngles[stanceAngles.Count]);
            }

            while (drawOffsets.Count < stanceDataList.Count)
            {
                drawOffsets.Add(lastSavedDrawOffsets.Count > drawOffsets.Count ? lastSavedDrawOffsets[drawOffsets.Count] : defaultDrawOffsets[drawOffsets.Count]);
            }
        }

        public override Vector2 InitialSize => new Vector2(800f, 650f);

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Small;

            if (stanceTextures.Length == 0 || stanceDataList.Count == 0)
            {
                Log.Warning("No stance textures or stance data available.");
                return;
            }

            selectedStance = Mathf.Clamp(selectedStance, 0, stanceTextures.Length - 1);

            float listWidth = 200f;
            float padding = 10f;

            Rect listRect = new Rect(0f, 0f, listWidth, inRect.height);
            Rect contentRect = new Rect(listRect.xMax + padding, 0f, inRect.width - listRect.width - padding, inRect.height);

            DrawStanceList(listRect);
            DrawStanceContentWithTabs(contentRect);
        }

        private void DrawStanceList(Rect listRect)
        {
            Widgets.DrawMenuSection(listRect);

            Rect headerRect = new Rect(listRect.x, listRect.y, listRect.width, 30f);
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(headerRect, "Stances");
            Text.Anchor = TextAnchor.UpperLeft;

            Rect scrollViewRect = new Rect(listRect.x, headerRect.yMax, listRect.width, listRect.height - headerRect.height);
            Rect scrollContentRect = new Rect(0f, 0f, scrollViewRect.width - 20f, stanceDataList.Count * 50f);

            Widgets.BeginScrollView(scrollViewRect, ref listScrollPosition, scrollContentRect);

            float yPos = 0f;
            for (int i = 0; i < stanceDataList.Count; i++)
            {
                Rect stanceEntryRect = new Rect(0f, yPos, scrollContentRect.width, 45f);

                if (i == selectedStance)
                {
                    Widgets.DrawHighlightSelected(stanceEntryRect);
                }
                else if (Mouse.IsOver(stanceEntryRect))
                {
                    Widgets.DrawHighlight(stanceEntryRect);
                }

                if (stanceTextures[i] != null)
                {
                    Rect iconRect = new Rect(stanceEntryRect.x + 5f, stanceEntryRect.y + 5f, 35f, 35f);
                    GUI.DrawTexture(iconRect, stanceTextures[i] ?? BaseContent.BadTex);
                }

                Rect labelRect = new Rect(stanceEntryRect.x + 45f, stanceEntryRect.y, stanceEntryRect.width - 45f, stanceEntryRect.height);
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(labelRect, stanceDataList[i].StanceID);
                Text.Anchor = TextAnchor.UpperLeft;

                if (Widgets.ButtonInvisible(stanceEntryRect))
                {
                    selectedStance = i;
                    ApplySelectedStanceTab();
                    ApplyStanceRotationAndOffset();
                }

                yPos += 50f;
            }

            Widgets.EndScrollView();
        }

        private void DrawStanceContentWithTabs(Rect contentRect)
        {
            float tabHeight = 35f;
            Rect tabRect = new Rect(contentRect.x, contentRect.y, contentRect.width, tabHeight);

            Widgets.DrawMenuSection(tabRect);

            float tabWidth = contentRect.width / 2f;
            Rect offsetsTabRect = new Rect(contentRect.x, contentRect.y, tabWidth, tabHeight);
            Rect statsTabRect = new Rect(contentRect.x + tabWidth, contentRect.y, tabWidth, tabHeight);

            GUI.color = selectedTab == 0 ? Color.white : Color.gray;
            if (Widgets.ButtonText(offsetsTabRect, "Offsets & Angles"))
            {
                selectedTab = 0;
            }

            GUI.color = selectedTab == 1 ? Color.white : Color.gray;
            if (Widgets.ButtonText(statsTabRect, "Stats & Matchups"))
            {
                selectedTab = 1;
            }
            GUI.color = Color.white;

            Rect indicatorRect = selectedTab == 0 ?
                new Rect(offsetsTabRect.x, offsetsTabRect.yMax - 3f, offsetsTabRect.width, 3f) :
                new Rect(statsTabRect.x, statsTabRect.yMax - 3f, statsTabRect.width, 3f);
            Widgets.DrawHighlightSelected(indicatorRect);

            Rect contentArea = new Rect(contentRect.x, contentRect.y + tabHeight + 5f, contentRect.width, contentRect.height - tabHeight - 5f);

            if (selectedTab == 0)
            {
                DrawOffsetsAndAnglesTab(contentArea);
            }
            else
            {
                DrawStatsAndMatchupsTab(contentArea);
            }
        }

        private void DrawStatsAndMatchupsTab(Rect contentRect)
        {
            if (selectedStance < 0 || selectedStance >= stanceDataList.Count) return;

            StanceData currentStance = stanceDataList[selectedStance];
            HediffStage currentStage = GetCurrentHediffStage();

            float sectionSpacing = 15f;
            float currentY = contentRect.y;

            // Stats Section
            Rect statsHeaderRect = new Rect(contentRect.x, currentY, contentRect.width, 25f);
            Text.Font = GameFont.Medium;
            Widgets.Label(statsHeaderRect, "Combat Statistics");
            Text.Font = GameFont.Small;
            currentY += 30f;

            if (currentStage != null)
            {
                Rect statsRect = new Rect(contentRect.x, currentY, contentRect.width, 200f);
                Widgets.DrawMenuSection(statsRect);
                Rect statsInnerRect = statsRect.ContractedBy(5f);

                var statEntries = HediffStatsUtility.SpecialDisplayStats(currentStage, hediff).ToList();

                if (statEntries.Count > 0)
                {
                    float entryHeight = 22f;
                    float maxHeight = statsInnerRect.height - 5f;
                    float totalHeight = statEntries.Count * entryHeight;

                    Rect scrollViewRect = new Rect(statsInnerRect.x, statsInnerRect.y, statsInnerRect.width, Mathf.Min(maxHeight, totalHeight));
                    Rect scrollContentRect = new Rect(0f, 0f, statsInnerRect.width - 16f, totalHeight);

                    Widgets.BeginScrollView(scrollViewRect, ref statsScrollPosition, scrollContentRect);

                    float yPos = 0f;
                    foreach (StatDrawEntry statEntry in statEntries)
                    {
                        if (statEntry.ShouldDisplay())
                        {
                            Rect statRect = new Rect(0f, yPos, scrollContentRect.width, entryHeight);

                            string statText = $"{statEntry.LabelCap}: {statEntry.ValueString}";

                            // Add effect multiplier if present
                            if (currentStage?.statOffsetEffectMultiplier != null)
                            {
                                statText += $" x {currentStage.statOffsetEffectMultiplier.LabelCap}";
                            }
                            else if (currentStage?.statFactorEffectMultiplier != null)
                            {
                                statText += $" x {currentStage.statFactorEffectMultiplier.LabelCap}";
                            }

                            Widgets.Label(statRect, statText);
                            yPos += entryHeight;
                        }
                    }
                    Widgets.EndScrollView();
                }
                else
                {

                    float statY = statsInnerRect.y;
                    if (currentStage.statOffsets != null)
                    {
                        foreach (StatModifier stat in currentStage.statOffsets)
                        {
                            if (stat.value != 0f)
                            {
                                string statText = $"{stat.stat.LabelCap}: {(stat.value > 0 ? "+" : "")}{stat.value:P0}";
                                Widgets.Label(new Rect(statsInnerRect.x, statY, statsInnerRect.width, 22f), statText);
                                statY += 22f;
                            }
                        }
                    }

                    if (currentStage.capMods != null)
                    {
                        foreach (PawnCapacityModifier capMod in currentStage.capMods)
                        {
                            if (capMod.offset != 0f)
                            {
                                string capText = $"{capMod.capacity.LabelCap}: {(capMod.offset > 0 ? "+" : "")}{capMod.offset:P0}";
                                Widgets.Label(new Rect(statsInnerRect.x, statY, statsInnerRect.width, 22f), capText);
                                statY += 22f;
                            }
                            else if (capMod.postFactor != 1f)
                            {
                                string capText = $"{capMod.capacity.LabelCap}: ×{capMod.postFactor:F2}";
                                Widgets.Label(new Rect(statsInnerRect.x, statY, statsInnerRect.width, 22f), capText);
                                statY += 22f;
                            }
                        }
                    }
                }
            }
            currentY += 205f + sectionSpacing; // Increased height for scrollable stats

            // Rest of your existing code for matchups and properties...
            Rect matchupsHeaderRect = new Rect(contentRect.x, currentY, contentRect.width, 25f);
            Text.Font = GameFont.Medium;
            Widgets.Label(matchupsHeaderRect, "Form Matchups");
            Text.Font = GameFont.Small;
            currentY += 30f;

            Rect strongRect = new Rect(contentRect.x, currentY, contentRect.width / 2f - 5f, 120f);
            Widgets.DrawMenuSection(strongRect);
            Rect strongInnerRect = strongRect.ContractedBy(5f);

            Text.Anchor = TextAnchor.UpperCenter;
            Widgets.Label(new Rect(strongInnerRect.x, strongInnerRect.y, strongInnerRect.width, 22f), "Strong Against");
            Text.Anchor = TextAnchor.UpperLeft;

            float strongY = strongInnerRect.y + 25f;
            if (currentStance.StrongAgainst != null && currentStance.StrongAgainst.Count > 0)
            {
                foreach (string strongForm in currentStance.StrongAgainst)
                {
                    Widgets.Label(new Rect(strongInnerRect.x, strongY, strongInnerRect.width, 22f), "• " + strongForm);
                    strongY += 20f;
                }
            }
            else
            {
                Widgets.Label(new Rect(strongInnerRect.x, strongY, strongInnerRect.width, 22f), "None");
            }

            Rect weakRect = new Rect(contentRect.x + contentRect.width / 2f + 5f, currentY, contentRect.width / 2f - 5f, 120f);
            Widgets.DrawMenuSection(weakRect);
            Rect weakInnerRect = weakRect.ContractedBy(5f);

            Text.Anchor = TextAnchor.UpperCenter;
            Widgets.Label(new Rect(weakInnerRect.x, weakInnerRect.y, weakInnerRect.width, 22f), "Weak Against");
            Text.Anchor = TextAnchor.UpperLeft;

            float weakY = weakInnerRect.y + 25f;
            if (currentStance.WeakAgainst != null && currentStance.WeakAgainst.Count > 0)
            {
                foreach (string weakForm in currentStance.WeakAgainst)
                {
                    Widgets.Label(new Rect(weakInnerRect.x, weakY, weakInnerRect.width, 22f), "• " + weakForm);
                    weakY += 20f;
                }
            }
            else
            {
                Widgets.Label(new Rect(weakInnerRect.x, weakY, weakInnerRect.width, 22f), "None");
            }

            currentY += 125f + sectionSpacing;

            Rect propertiesHeaderRect = new Rect(contentRect.x, currentY, contentRect.width, 25f);
            Text.Font = GameFont.Medium;
            Widgets.Label(propertiesHeaderRect, "Combat Properties");
            Text.Font = GameFont.Small;
            currentY += 30f;

            Rect propertiesRect = new Rect(contentRect.x, currentY, contentRect.width, 80f);
            Widgets.DrawMenuSection(propertiesRect);
            Rect propertiesInnerRect = propertiesRect.ContractedBy(5f);

            float propY = propertiesInnerRect.y;
            Widgets.Label(new Rect(propertiesInnerRect.x, propY, propertiesInnerRect.width, 22f),
                $"Attack Speed: {currentStance.AttackSpeed:F1}x");
            propY += 20f;

            Widgets.Label(new Rect(propertiesInnerRect.x, propY, propertiesInnerRect.width, 22f),
                $"Parry Chance: {currentStance.ParryChance:F1}x");
            propY += 20f;

            Widgets.Label(new Rect(propertiesInnerRect.x, propY, propertiesInnerRect.width, 22f),
                $"Minimum Severity: {currentStance.MinSeverity}");

            float buttonWidth = 120f;
            float buttonHeight = 40f;
            Rect applyButtonRect = new Rect(
                contentRect.x + (contentRect.width - buttonWidth) / 2f,
                contentRect.yMax - buttonHeight - 10f,
                buttonWidth, buttonHeight);

            if (Widgets.ButtonText(applyButtonRect, "Apply Stance"))
            {
                ApplySelectedStance();
            }
        }

        private HediffStage GetCurrentHediffStage()
        {
            if (hediff?.def?.stages == null) return null;

            int stageIndex = Mathf.Clamp(selectedStance, 0, hediff.def.stages.Count - 1);
            return hediff.def.stages[stageIndex];
        }

        private void ApplySelectedStance()
        {
            Hediff diff = pawn.health.hediffSet.GetFirstHediffOfDef(hediff.def);
            if (diff != null)
            {
                diff.Severity = selectedStance + 1;
            }
            else
            {
                pawn.health.AddHediff(hediff.def).Severity = selectedStance + 1;
            }
            ApplyStanceRotationAndOffset();
            Close();
        }
        private void ApplySelectedStanceTab()
        {
            Hediff diff = pawn.health.hediffSet.GetFirstHediffOfDef(hediff.def);
            if (diff != null)
            {
                diff.Severity = selectedStance + 1;
            }
            else
            {
                pawn.health.AddHediff(hediff.def).Severity = selectedStance + 1;
            }
            ApplyStanceRotationAndOffset();
        }

        private void DrawOffsetsAndAnglesTab(Rect contentRect)
        {
            float iconSize = 150f;
            float padding = 20f;

            Rect iconRect = new Rect(contentRect.x, contentRect.y, iconSize, iconSize);
            Rect descriptionRect = new Rect(iconRect.xMax + padding, contentRect.y, contentRect.width - iconSize - padding, iconSize);

            Texture2D selectedTexture = stanceTextures[selectedStance];
            if (selectedTexture != null)
            {
                Widgets.DrawTextureFitted(iconRect, selectedTexture, 1f);
            }
            else
            {
                Widgets.Label(iconRect, "No Texture");
            }

            string stanceTip = severityTips[selectedStance];
            float descriptionHeight = Text.CalcHeight(stanceTip, descriptionRect.width);
            Rect scrollContentRect = new Rect(0f, 0f, descriptionRect.width - 16f, Mathf.Max(descriptionHeight, descriptionRect.height));

            // Use medium font for the description
            Text.Font = GameFont.Small;
            Widgets.BeginScrollView(descriptionRect, ref descriptionScrollPosition, scrollContentRect);
            Widgets.Label(scrollContentRect, stanceTip);
            Widgets.EndScrollView();
            Text.Font = GameFont.Small; // Reset to small font

            // Use more vertical space for sliders
            Rect sliderRect = new Rect(contentRect.x, iconRect.yMax + 30f, contentRect.width, 250f);

            if (selectedStance >= 0 && selectedStance < drawOffsets.Count && selectedStance < stanceAngles.Count)
            {
                Vector3 currentOffset = drawOffsets[selectedStance];
                float angleRotation = stanceAngles[selectedStance];

                if (pawn != null)
                {
                    float sliderHeight = 40f;
                    float sliderSpacing = 45f;

                    currentOffset.x = Widgets.HorizontalSlider(
                        new Rect(sliderRect.x, sliderRect.y, sliderRect.width, sliderHeight),
                        currentOffset.x, -10f, 10f, true, "Grip X Offset: " + currentOffset.x.ToString("F1"));

                    currentOffset.y = Widgets.HorizontalSlider(
                        new Rect(sliderRect.x, sliderRect.y + sliderSpacing, sliderRect.width, sliderHeight),
                        currentOffset.y, -10f, 10f, true, "Grip Y Offset: " + currentOffset.y.ToString("F1"));

                    currentOffset.z = Widgets.HorizontalSlider(
                        new Rect(sliderRect.x, sliderRect.y + sliderSpacing * 2, sliderRect.width, sliderHeight),
                        currentOffset.z, -10f, 10f, true, "Grip Z Offset: " + currentOffset.z.ToString("F1"));

                    angleRotation = Widgets.HorizontalSlider(
                        new Rect(sliderRect.x, sliderRect.y + sliderSpacing * 3, sliderRect.width, sliderHeight),
                        angleRotation, -180f, 180f, true, "Grip Rotation: " + angleRotation.ToString("F1"));

                    drawOffsets[selectedStance] = currentOffset;
                    stanceAngles[selectedStance] = angleRotation;

                    ApplyStanceRotationAndOffset();

                    DrawApplyAndResetButtons(contentRect, sliderRect);
                    DrawFlipButton(contentRect, sliderRect);
                }
                else
                {
                    ApplyStanceRotationAndOffset();
                    ResetToDefault();

                    float buttonsY = sliderRect.yMax + 20f; 
                    DrawApplyButton(contentRect, buttonsY);
                    DrawFlipButton(contentRect, sliderRect);
                }
            }
            else
            {
                Log.Warning("Selected stance is out of bounds.");
            }
        }

        private void DrawApplyAndResetButtons(Rect inRect, Rect offsetSliderRect)
        {
            float buttonWidth = 140f;
            float buttonHeight = 45f;
            float spacing = 20f;

            // Position buttons higher to use empty space (reduced from 40f to 25f)
            float buttonsY = offsetSliderRect.yMax + 25f;

            Rect applyButtonRect = new Rect(
                inRect.x + (inRect.width - buttonWidth * 2 - spacing) / 2f,
                buttonsY, buttonWidth, buttonHeight);

            if (Widgets.ButtonText(applyButtonRect, "Apply"))
            {
                ApplySelectedStance();
            }

            Rect resetButtonRect = new Rect(
                applyButtonRect.xMax + spacing,
                buttonsY, buttonWidth, buttonHeight);

            if (Widgets.ButtonText(resetButtonRect, "Reset"))
            {
                ResetToDefault();
            }
        }

        private void DrawFlipButton(Rect inRect, Rect offsetSliderRect)
        {
            float buttonWidth = 140f;
            float buttonHeight = 45f;
            float spacing = 20f;

            Comp_LightsaberBlade lightsaberComp = weapon.TryGetComp<Comp_LightsaberBlade>();
            if (lightsaberComp == null) return;

            // Position flip button higher (reduced from 40f to 25f)
            float flipButtonY = offsetSliderRect.yMax + 25f + buttonHeight + spacing;

            Rect flipButtonRect = new Rect(
                inRect.x + (inRect.width - buttonWidth) / 2f,
                flipButtonY, buttonWidth, buttonHeight);

            if (Widgets.ButtonText(flipButtonRect, lightsaberComp.isFlipped ? "Flip Right" : "Flip Left"))
            {
                lightsaberComp.SetFlipped(!lightsaberComp.isFlipped);
                ApplyStanceRotationAndOffset();
            }
        }

        private void DrawApplyButton(Rect inRect, float yPosition)
        {
            float buttonWidth = 120f;
            float buttonHeight = 40f;

            Rect applyButtonRect = new Rect(
                inRect.x + (inRect.width - buttonWidth) / 2f,
                yPosition, buttonWidth, buttonHeight);

            if (Widgets.ButtonText(applyButtonRect, "Apply"))
            {
                ApplySelectedStance();
            }
        }

        private void ResetToDefault()
        {
            stanceAngles = new List<float>(defaultStanceAngles);
            drawOffsets = new List<Vector3>(defaultDrawOffsets);
            ApplyStanceRotationAndOffset();
        }

        private void ApplyStanceRotationAndOffset()
        {
            Comp_LightsaberStance lightsaberStanceComp = weapon.TryGetComp<Comp_LightsaberStance>();
            if (lightsaberStanceComp != null)
            {
                InitializeLists();

                if (selectedStance >= stanceAngles.Count || selectedStance >= drawOffsets.Count)
                {
                    stanceAngles = new List<float>(lastSavedStanceAngles);
                    drawOffsets = new List<Vector3>(lastSavedDrawOffsets);
                }
                else
                {
                    lastSavedStanceAngles = new List<float>(stanceAngles);
                    lastSavedDrawOffsets = new List<Vector3>(drawOffsets);
                }

                lightsaberStanceComp.savedStanceAngles[selectedStance] = stanceAngles[selectedStance];
                lightsaberStanceComp.savedDrawOffsets[selectedStance] = drawOffsets[selectedStance];

                Comp_LightsaberBlade lightsaberComp = weapon.TryGetComp<Comp_LightsaberBlade>();
                if (lightsaberComp != null)
                {
                    lightsaberComp.UpdateRotationForStance(lightsaberStanceComp.savedStanceAngles[selectedStance]);
                    lightsaberComp.UpdateDrawOffsetForStance(lightsaberStanceComp.savedDrawOffsets[selectedStance]);
                }
            }
        }
    }
}