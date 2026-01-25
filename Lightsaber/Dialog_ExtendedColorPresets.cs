using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace Lightsaber
{
    public class Dialog_ExtendedColorPresets : Window
    {
        private Action<Color> onColorSelected;
        private Vector2 scrollPosition = Vector2.zero;
        private List<(string category, Dictionary<string, Color> colors)> allColorSections;

        public Dialog_ExtendedColorPresets(Action<Color> onColorSelected)
        {
            this.onColorSelected = onColorSelected;
            this.doCloseX = true;
            this.absorbInputAroundWindow = true;
            this.forcePause = true;

            this.windowRect = new Rect(0, 0, 520f, 650f);
            InitializeColorSections();
        }

        private void InitializeColorSections()
        {
            allColorSections = new List<(string, Dictionary<string, Color>)>();
            // Section 2: RimWorld ColorDefs
            if (DefDatabase<ColorDef>.AllDefsListForReading != null)
            {
                var colorDefs = new Dictionary<string, Color>();
                foreach (var colorDef in DefDatabase<ColorDef>.AllDefsListForReading.OrderBy(cd => cd.defName))
                {
                    try
                    {
                        if (colorDef.color != null)
                        {
                            colorDefs[colorDef.defName] = colorDef.color;
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.Warning($"Failed to load color def {colorDef.defName}: {ex.Message}");
                    }
                }

                if (colorDefs.Count > 0)
                {
                    allColorSections.Add(("Game Colors", colorDefs));
                }
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            // Title
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0, 0, inRect.width, 35f), "Extended Color Presets");
            Text.Font = GameFont.Small;

            float currentY = 40f;
            const float sectionSpacing = 20f;

            foreach (var section in allColorSections)
            {
                // Draw section header
                Rect headerRect = new Rect(0, currentY, inRect.width, 25f);
                Widgets.Label(headerRect, section.category);
                currentY += 25f;

                // Draw section content
                float sectionHeight = DrawColorSection(new Rect(0, currentY, inRect.width, inRect.height - currentY - 10f),
                                                      section.colors,
                                                      out float usedHeight);

                currentY += usedHeight + sectionSpacing;
            }
        }

        private float DrawColorSection(Rect containerRect, Dictionary<string, Color> colors, out float usedHeight)
        {
            // Calculate layout
            const float buttonWidth = 120f;
            const float buttonHeight = 25f;
            const float colorSwatchSize = 20f;
            const float horizontalSpacing = 8f;
            const float verticalSpacing = 8f;
            const float columnPadding = 5f;

            float elementWidth = buttonWidth + colorSwatchSize + horizontalSpacing;
            int columns = Mathf.FloorToInt((containerRect.width - columnPadding) / elementWidth);
            columns = Mathf.Max(2, columns);

            // Calculate required height
            int rows = Mathf.CeilToInt((float)colors.Count / columns);
            float totalHeight = rows * (buttonHeight + verticalSpacing);

            usedHeight = Mathf.Min(totalHeight, containerRect.height - 20f);

            // Create a scroll view for this section if it's too tall
            bool needsScroll = totalHeight > containerRect.height;

            if (needsScroll)
            {
                Rect viewRect = new Rect(0, 0, containerRect.width - 20f, totalHeight);
                Widgets.BeginScrollView(new Rect(containerRect.x, containerRect.y, containerRect.width, containerRect.height),
                                        ref scrollPosition, viewRect);

                DrawColorGrid(viewRect, colors, buttonWidth, buttonHeight, colorSwatchSize,
                              horizontalSpacing, verticalSpacing, elementWidth, columns);

                Widgets.EndScrollView();
            }
            else
            {
                DrawColorGrid(containerRect, colors, buttonWidth, buttonHeight, colorSwatchSize,
                              horizontalSpacing, verticalSpacing, elementWidth, columns);
            }

            return usedHeight;
        }

        private void DrawColorGrid(Rect rect, Dictionary<string, Color> colors, float buttonWidth, float buttonHeight,
                                   float colorSwatchSize, float horizontalSpacing, float verticalSpacing,
                                   float elementWidth, int columns)
        {
            int index = 0;
            foreach (var preset in colors.OrderBy(c => c.Key))
            {
                int row = index / columns;
                int col = index % columns;

                float x = rect.x + col * elementWidth;
                float y = rect.y + row * (buttonHeight + verticalSpacing);

                // Button
                Rect buttonRect = new Rect(x, y, buttonWidth, buttonHeight);
                if (Widgets.ButtonText(buttonRect, preset.Key.Truncate(buttonRect.width, null)))
                {
                    onColorSelected?.Invoke(preset.Value);
                    this.Close();
                }

                // Color swatch
                Rect swatchRect = new Rect(
                    buttonRect.xMax + 2f,
                    buttonRect.y + (buttonHeight - colorSwatchSize) / 2,
                    colorSwatchSize,
                    colorSwatchSize
                );
                Widgets.DrawBoxSolid(swatchRect, preset.Value);
                Widgets.DrawBox(swatchRect);

                // Tooltip with both RGB (0-255) and normalized (0-1) values
                string rgb255 = $"RGB: {preset.Value.r * 255:F0}, {preset.Value.g * 255:F0}, {preset.Value.b * 255:F0}";
                string rgbNormalized = $"Normalized: {preset.Value.r:F3}, {preset.Value.g:F3}, {preset.Value.b:F3}";

                TooltipHandler.TipRegion(buttonRect, $"{preset.Key}\n{rgb255}\n{rgbNormalized}");

                index++;
            }
        }

        public override Vector2 InitialSize => new Vector2(520f, 650f);
    }
}