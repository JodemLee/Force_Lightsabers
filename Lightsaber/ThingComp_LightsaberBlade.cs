using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Remoting.Messaging;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace Lightsaber
{
    [StaticConstructorOnStartup]
    public class Comp_LightsaberBlade : ThingComp
    {
        #region Fields and Properties

        // Blade Graphics and Colors
        public Graphic bladeGraphic; // Single field for blade graphic
        public Color bladeColor = Color.white;
        public Color coreColor = Color.white;
        public Color bladeColor2 = Color.white;
        public Color coreColor2 = Color.white;
        public bool isRGB = false;
        private CompGlower compGlower;

        private List<Tuple<Effecter, TargetInfo, TargetInfo>> maintainedEffecters = new List<Tuple<Effecter, TargetInfo, TargetInfo>>();

        private Texture2D _cachedBladeTexture;
        private bool dirty;
        private Map map;
        private float curRadius;
        private IntVec3 prevPosition;


        // Blade Lengths
        public float bladeLength = 1;
        public float bladeLength2 = 1;

        public float BladeLength
        {
            get => bladeLength;
            set
            {
                bladeLength = value;
                targetScaleForCore1AndBlade1 = new Vector3(1, 1f, 1) * bladeLength;
                SetShaderProperties();
            }
        }

        public float BladeLength2
        {
            get => bladeLength2;
            set
            {
                bladeLength2 = value;
                targetScaleForCore2AndBlade2 = new Vector3(1, 1f, 1) * bladeLength;
                SetShaderProperties();
            }
        }

        public float minBladeLength;
        public float maxBladeLength;
        public float minBladeLength2;
        public float maxBladeLength2;

        // Animation and Rotation
        public bool IsThrowingWeapon = false;
        public float lastInterceptAngle;
        public float vibrationrate;
        public float vibrationrate2;
        private int animationDeflectionTicks;
        private float stanceRotation;
        private Vector3 drawOffset;


        public Vector3 currentDrawOffset;
        public Vector3 targetDrawOffset;
        public Vector3 currentScaleForCore1AndBlade1 = Vector3.zero;
        public Vector3 currentScaleForCore2AndBlade2 = Vector3.zero;
        public Vector3 targetScaleForCore1AndBlade1;
        public Vector3 targetScaleForCore2AndBlade2;

        public bool colorsInitialized; // Flag to track if colors have been initialized
        private bool _graphicsInitialized; // Flag to track if graphics have been initialized

        // Hilt Management
        private HiltManager _hiltManager = new HiltManager();


        // Sound and Effects
        public List<SoundDef> lightsaberSound => Props.lightsaberSound ?? new List<SoundDef>();
        public SoundDef selectedSoundEffect;
        public int selectedSoundIndex = 0;
        public FleckDef Fleck => Props.Fleck;

        // Utility
        private const int TicksPerGlowerUpdate = 60;
        public float scaleTimer;
        public static readonly MaterialPropertyBlock propertyBlock = new();
        public bool isFlipped = false;

        // Properties
        public float LastInterceptAngle
        {
            get => lastInterceptAngle;
            set => lastInterceptAngle = value;
        }

        public int AnimationDeflectionTicks
        {
            get => animationDeflectionTicks;
            set => animationDeflectionTicks = value;
        }

        public Pawn cachedWearer;

        private CompEquippable compEquippable;
        public CompEquippable GetEquippable
        {
            get
            {
                // Always re-validate the cache before returning
                if (compEquippable != null && (compEquippable.parent != parent || !parent.Spawned))
                {
                    compEquippable = null;
                    gettingEquippable = false;
                }

                if (compEquippable == null && !gettingEquippable)
                {
                    gettingEquippable = true;
                    try
                    {
                        CacheComps();
                    }
                    finally
                    {
                        gettingEquippable = false;
                    }
                }
                return compEquippable;
            }
        }
        private bool gettingEquippable = false;

        private void CacheComps()
        {
            var comps = parent.AllComps;
            for (int i = 0; i < comps.Count; i++)
            {
                var comp = comps[i];
                if (comp is CompEquippable equippable)
                {
                    compEquippable = equippable;
                }
            }
        }


        private bool IsActuallyEquippedBy(Pawn pawn)
        {
            if (pawn == null || pawn.equipment == null || !pawn.Spawned)
                return false;

            // Check if this weapon is in the pawn's equipment list
            var equipmentList = pawn.equipment.AllEquipmentListForReading;
            for (int i = 0; i < equipmentList.Count; i++)
            {
                if (equipmentList[i] == parent)
                    return true;
            }
            return false;
        }

        public Pawn Wearer
        {
            get
            {
                // Clear cache if parent holder changed
                if (cachedWearer != null && parent.ParentHolder != cachedWearer)
                {
                    cachedWearer = null;
                }

                // Return cached wearer if valid
                if (cachedWearer != null && cachedWearer.Spawned)
                    return cachedWearer;

                // Check different holder types
                if (parent?.ParentHolder is Pawn_EquipmentTracker tracker)
                    cachedWearer = tracker.pawn;
                else if (parent?.ParentHolder is Pawn_InventoryTracker inventory)
                    cachedWearer = inventory.pawn;
                else
                    cachedWearer = null;

                return cachedWearer;
            }
        }

        public bool IsAnimatingNow => animationDeflectionTicks > 0;
        public float CurrentRotation => stanceRotation;
        public Vector3 CurrentDrawOffset => drawOffset;
        public CompProperties_LightsaberBlade Props => (CompProperties_LightsaberBlade)props;

        public HiltManager HiltManager => _hiltManager;
        public List<HiltPartCategoryDef> AllowedCategories => Props?.allowedCategories ?? new List<HiltPartCategoryDef>();
        private Dictionary<HiltPartDef, bool> _hiltPartAbilitiesGranted = new Dictionary<HiltPartDef, bool>();
        private Dictionary<HediffDef, bool> _hiltPartHediffsGranted = new Dictionary<HediffDef, bool>();
        public void DebugParentHolderChain()
        {
            Log.Message($"=== Parent Holder Chain Debug ===");
            Log.Message($"Weapon: {parent.LabelCap}");

            IThingHolder currentHolder = parent.ParentHolder;
            int depth = 0;

            while (currentHolder != null && depth < 10) // safety limit
            {
                Log.Message($"Level {depth}: {currentHolder.GetType().Name}");

                if (currentHolder is Pawn pawn)
                {
                    Log.Message($"  -> Pawn: {pawn.LabelShort}");
                    break;
                }
                else if (currentHolder is Thing thing)
                {
                    Log.Message($"  -> Thing: {thing.LabelCap}");
                }

                // Try to get next level
                if (currentHolder is IThingHolder holderHolder)
                {
                    currentHolder = holderHolder.ParentHolder;
                }
                else
                {
                    break;
                }

                depth++;
            }

            Log.Message($"Final wearer detection: {Wearer?.LabelShort ?? "null"}");
            Log.Message($"=================================");
        }

        #endregion

        #region Initialization and Setup

        public override void Initialize(CompProperties props)
        {
            base.Initialize(props);

            _hiltManager = new HiltManager();
            if (props is CompProperties_LightsaberBlade lightsaberProps)
            {
                _hiltManager.AvailableHilts = lightsaberProps.availableHiltGraphics;
                minBladeLength = lightsaberProps.minBladeLength1;
                maxBladeLength = lightsaberProps.maxBladeLength1;
                minBladeLength2 = lightsaberProps.minBladeLength2;
                maxBladeLength2 = lightsaberProps.maxBladeLength2;
            }

            if (lightsaberSound != null && lightsaberSound.Count > 0)
            {
                int randomIndex = Rand.Range(0, lightsaberSound.Count);
                selectedSoundEffect = lightsaberSound[randomIndex];
            }
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            targetScaleForCore1AndBlade1 = new Vector3(bladeLength, 1f, bladeLength);
            targetScaleForCore2AndBlade2 = new Vector3(bladeLength2, 1f, bladeLength2);
        }

        private bool creatingGraphic = false;

        public Graphic BladeGraphic
        {
            get
            {
                if (creatingGraphic) return bladeGraphic; // Prevent recursion

                if (bladeGraphic == null || bladeColor != previousBladeColor || coreColor != previousCoreColor)
                {
                    creatingGraphic = true;
                    try
                    {
                        bladeGraphic = null;
                        GetOrCreateGraphic(ref bladeGraphic, Props?.bladeGraphicData, bladeColor, Props?.bladeGraphicData?.Graphic?.Shader ?? null);
                        previousBladeColor = bladeColor;
                        previousCoreColor = coreColor;
                    }
                    finally
                    {
                        creatingGraphic = false;
                    }
                }
                return bladeGraphic;
            }
        }

        private Color previousBladeColor = Color.white;
        private Color previousCoreColor = Color.white;

        public Graphic GetOrCreateGraphic(ref Graphic graphicField, GraphicData graphicData, Color color, Shader shaderOverride)
        {
            if (graphicField == null && graphicData != null)
            {
                var newColor = color == Color.white ? parent.DrawColor : color;
                var shader = graphicData.Graphic.Shader ?? shaderOverride;
                graphicField = graphicData.Graphic.GetColoredVersion(shader, newColor, newColor);
                SetShaderProperties();
            }
            return graphicField;
        }

        private float hue = 0f;
        private const float HueChangeRate = 1f;


        public override void CompTickInterval(int delta)
        {
            if (parent.MapHeld != null)
            {
                if (map == null)
                {
                    map = parent.MapHeld;
                    dirty = true;
                }
                if (prevPosition != parent.PositionHeld)
                {
                    prevPosition = parent.PositionHeld;
                    dirty = true;
                }
                bool shouldGlow = ShouldGlow();
                if ((compGlower == null && shouldGlow) || !shouldGlow)
                {
                    dirty = true;
                }
                if (dirty)
                {
                    UpdateGlower();
                    dirty = false;
                }

                if (Wearer != null && Wearer.MapHeld != null)
                {
                    if (parent.MapHeld.weatherManager.curWeather.rainRate > 0 && PawnRenderUtility.CarryWeaponOpenly(Wearer))
                    {
                        Vector3 spawnOffset = Wearer.Position.ToVector3();
                        Vector3 spawnPos = spawnOffset;
                        spawnPos = new Vector3(
                                   Mathf.Round(spawnPos.x),
                                   Mathf.Round(spawnPos.y),
                                   Mathf.Round(spawnPos.z)
                               );

                        float steamAngle = CurrentRotation + Rand.Range(-15f, 15f);
                        if (Find.TickManager.TicksGame % Rand.RangeInclusive(60, 300) == 0)
                        {
                            Effecter effecter = new Effecter(LightsaberDefOf.Force_SteamVapor);
                            effecter.scale = 0.25f;
                            effecter.offset = CurrentDrawOffset;
                            effecter.Trigger(new TargetInfo(spawnPos.ToIntVec3(), Wearer.Map), TargetInfo.Invalid);
                            effecter.Cleanup();

                        }
                    }
                    if (isRGB)
                    {
                        float ticksPerBeat = (60f * 60f) / 165f;

                        if (Find.TickManager.TicksGame % (int)ticksPerBeat == 0)
                        {
                            hue += HueChangeRate / 360f;
                            if (hue >= 1f) hue = 0f;
                            bladeColor = Color.HSVToRGB(hue, 1f, 1f);
                            bladeColor2 = bladeColor;
                            SetShaderProperties();
                        }
                    }
                }

                if (Wearer != null && Wearer.MapHeld != null && PawnRenderUtility.CarryWeaponOpenly(Wearer) && !IsThrowingWeapon)
                {
                    if (HiltManager.SelectedHiltParts != null)
                    {
                        foreach (var hiltPart in HiltManager.SelectedHiltParts)
                        {
                            if (hiltPart?.effects == null) continue;

                            Vector3 spawnOffset = Wearer.Position.ToVector3();
                            Vector3 spawnPos = spawnOffset;
                            spawnPos = new Vector3(
                                Mathf.Round(spawnPos.x),
                                Mathf.Round(spawnPos.y),
                                Mathf.Round(spawnPos.z)
                            );

                            float steamAngle = CurrentRotation + Rand.Range(-15f, 15f);

                            foreach (var hiltEffect in hiltPart.effects)
                            {
                                if (hiltEffect?.EffecterDef == null) continue;

                                if (hiltEffect.shouldMaintain && Find.TickManager.TicksGame % Rand.RangeInclusive(
    hiltEffect.EffecterDef.maintainTicks != 0 ? hiltEffect.EffecterDef.maintainTicks : (int)hiltEffect.minTime,
    hiltEffect.EffecterDef.maintainTicks != 0 ? hiltEffect.EffecterDef.maintainTicks : (int)hiltEffect.maxTime) == 0)
                                {
                                    Effecter effecter = new Effecter(hiltEffect.EffecterDef);
                                    effecter.offset = CurrentDrawOffset;
                                    effecter.offset.RotatedBy(CurrentRotation);
                                    effecter.def.SpawnMaintained(spawnPos.ToIntVec3(), Wearer.Map);
                                    effecter?.EffectTick(parent, parent);
                                }


                                else if (Find.TickManager.TicksGame % Rand.RangeInclusive(
                                     Mathf.RoundToInt(hiltEffect.minTime),
                                     Mathf.RoundToInt(hiltEffect.maxTime)) == 0 && !hiltEffect.shouldMaintain)
                                {
                                    Effecter effecter = new Effecter(hiltEffect.EffecterDef);
                                    effecter.offset = CurrentDrawOffset;
                                    effecter.offset.RotatedBy(CurrentRotation);

                                    effecter.Trigger(
                                        new TargetInfo(spawnPos.ToIntVec3(), Wearer.Map),
                                        new TargetInfo(spawnPos.ToIntVec3(), Wearer.Map)
                                    );

                                    effecter.Cleanup();
                                }
                            }
                        }
                    }
                }
            }
        }

        public void AddEffecterToMaintain(Effecter eff, IntVec3 posA, IntVec3 posB, int ticks, Map map = null)
        {
            eff.ticksLeft = ticks;
            TargetInfo item = new TargetInfo(posA, map ?? Wearer.Map);
            TargetInfo item2 = new TargetInfo(posB, map ?? Wearer.Map);
            maintainedEffecters.Add(new Tuple<Effecter, TargetInfo, TargetInfo>(eff, item, item2));
        }


        private IntVec3 GetPosition() => Wearer != null ? Wearer.Position : parent.PositionHeld;

        public bool ShouldGlow()
        {

            if (Wearer == null || parent.MapHeld == null || !ForceLightsabers_ModSettings.shouldGlow)
            {
                RemoveGlower(parent.MapHeld);
                return false;
            }

            if (!Wearer.Spawned || !Wearer.Position.IsValid || !Wearer.Position.InBounds(Wearer.Map))
            {
                RemoveGlower(parent.MapHeld);
                return false;
            }

            if (!PawnRenderUtility.CarryWeaponOpenly(Wearer) || IsThrowingWeapon)
            {
                RemoveGlower(parent.MapHeld);
                return false;
            }

            try
            {
                if (!Find.CameraDriver.InViewOf(Wearer))
                {
                    RemoveGlower(parent.MapHeld);
                    return false;
                }
            }
            catch
            {
                RemoveGlower(parent.MapHeld);
                return false;
            }

            return true;
        }

        private void UpdateGlower()
        {
            IntVec3 position = GetPosition();
            position.y += (int)1f;
            Map mapHeld = parent.MapHeld;
            if (mapHeld == null || !position.IsValid || mapHeld.glowGrid == null)
            {
                RemoveGlower(mapHeld);
                return;
            }
            RemoveGlower(mapHeld);
            if (ShouldGlow())
            {
                try
                {
                    compGlower = new CompGlower();
                    var glowerProps = new CompProperties_Glower
                    {
                        glowColor = new ColorInt(bladeColor),
                        glowRadius = 1.5f,
                        overlightRadius = 1.5f
                    };

                    compGlower.parent = Wearer ?? parent;
                    compGlower.Initialize(glowerProps);

                    mapHeld.glowGrid.RegisterGlower(compGlower);
                    mapHeld.mapDrawer.MapMeshDirty(position, MapMeshFlagDefOf.Things);
                }
                catch (Exception ex)
                {
                    Log.Error($"Failed to update lightsaber glower: {ex}");
                    compGlower = null;
                }
            }
        }


        public void RemoveGlower(Map prevMap)
        {
            if (compGlower != null)
            {
                try
                {
                    if (prevMap != null && prevMap.glowGrid != null)
                    {
                        prevMap.glowGrid.DeRegisterGlower(compGlower);
                        prevMap.mapDrawer.MapMeshDirty(GetPosition(), MapMeshFlagDefOf.Things);
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning($"Failed to remove lightsaber glower: {ex}");
                }
                finally
                {
                    compGlower = null;
                }
            }
        }

        public void SetShaderProperties()
        {
            if (bladeGraphic == null) return;

            Material bladeMaterial = BladeGraphic.MatSingle;
            if (bladeMaterial == null) return;

            propertyBlock.Clear();

            propertyBlock.SetColor(ShaderPropertyIDAddon.CoreColor1, coreColor);
            propertyBlock.SetColor(ShaderPropertyIDAddon.Color1, bladeColor);
            propertyBlock.SetColor(ShaderPropertyIDAddon.Color2, bladeColor2);
            propertyBlock.SetColor(ShaderPropertyIDAddon.CoreColor2, coreColor2);
            propertyBlock.SetFloat(ShaderPropertyIDAddon.MainTexScale, bladeLength);
            propertyBlock.SetFloat(ShaderPropertyIDAddon.MainTexScale2, bladeLength2);
            propertyBlock.SetFloat(ShaderPropertyIDAddon.GlowSpeed1, vibrationrate);
            propertyBlock.SetFloat(ShaderPropertyIDAddon.GlowSpeed2, vibrationrate2);


            if (Props.bladeGraphicData?.shaderParameters != null)
            {
                foreach (var param in Props.bladeGraphicData.shaderParameters)
                {
                    param.Apply(bladeMaterial);
                }
            }
        }

        public void InitializeColors(Pawn forcedPawn = null)
        {
            if (colorsInitialized) return;

            colorsInitialized = true;
            var pawn = forcedPawn ?? Wearer;

            if (pawn != null)
            {
                var modExt = pawn.kindDef.GetModExtension<ModExtension_LightsaberPresets>();
                if (modExt != null)
                {
                    SetColors(modExt);
                }
                else
                {
                    SetColors();
                }
            }
            else
            {
                SetColors();
            }

            colorsInitialized = true;
            isFlipped = Rand.Chance(0.5f);
            parent.Notify_ColorChanged();
        }

        private void SetColors(ModExtension_LightsaberPresets modExt = null)
        {

            if (modExt != null && modExt.preferredHiltParts != null && modExt.preferredHiltParts.Count > 0)
            {
                var allHiltParts = DefDatabase<HiltPartDef>.AllDefsListForReading;
                var validPreferredParts = modExt.preferredHiltParts
                    .Where(part => part != null && allHiltParts.Contains(part))
                    .Distinct()
                    .ToList();

                if (!validPreferredParts.Any())
                {
                    validPreferredParts = allHiltParts;
                }

                // Filter by allowed categories
                HiltManager.SelectedHiltParts = AllowedCategories
                    .Select(category =>
                    {
                        var preferredForCategory = validPreferredParts
                            .Where(def => def.category == category)
                            .ToList();

                        if (preferredForCategory.Count > 0 && Rand.Chance(0.9f))
                        {
                            return preferredForCategory.RandomElementByWeight(def => def.commonality * 2f);
                        }

                        var allCategoryParts = allHiltParts
                            .Where(def => def.category == category)
                            .ToList();

                        return allCategoryParts.RandomElementByWeight(def =>
                            validPreferredParts.Contains(def) ? def.commonality * 1.5f : def.commonality);
                    })
                    .Where(part => part != null)
                    .ToList();
                OnHiltPartsChanged(Wearer);
            }



            Color? crystalColor = null;

            HiltPartDef crystalPart = HiltManager.SelectedHiltParts.FirstOrDefault(p => p.colorGenerator != null);
            if (crystalPart == LightsaberDefOf.Force_SyntheticKyberCrystalHiltPart)
            {
                crystalColor = ColorUtility.GetSyntheticCrystalColor(Wearer);
            }
            else
            {
                crystalColor = crystalPart?.colorGenerator?.NewRandomizedColor();
            }

            if (modExt?.bladeColors != null && modExt.bladeColors.Any())
            {
                bladeColor = modExt.bladeColors.RandomElement();
            }
            else if (crystalColor.HasValue)
            {
                bladeColor = crystalColor.Value;
            }
            else
            {
                bladeColor = GetRandomRGBColor();
            }

            HiltPartDef crystalPart2 = HiltManager.SelectedHiltParts.FirstOrDefault(p => p.colorGenerator2 != null);
            Color? crystalColor2 = null;

            if (crystalPart == LightsaberDefOf.Force_SyntheticKyberCrystalHiltPart)
            {
                crystalColor2 = ColorUtility.GetSyntheticCrystalColor(Wearer);
            }
            else
            {
                crystalColor2 = crystalPart?.colorGenerator?.NewRandomizedColor();
            }
            if (modExt?.coreColors != null && modExt.coreColors.Any())
            {
                coreColor = modExt.coreColors.RandomElement();
            }
            else if (crystalColor2.HasValue)
            {
                coreColor2 = crystalColor2.Value;
            }
            else
            {
                coreColor = GetBlackOrWhiteCore();
            }

            if (modExt != null)
            {
                if (modExt.defaultBladeLength1 != null)
                {
                    BladeLength = Mathf.Clamp(modExt.defaultBladeLength1, minBladeLength, maxBladeLength);
                }
                if (modExt.defaultBladeLength2 != null)
                {
                    BladeLength2 = Mathf.Clamp(modExt.defaultBladeLength2, minBladeLength2, maxBladeLength2);
                }
            }
            else
            {
                BladeLength = Props.defaultBladeLength > 0 ? Props.defaultBladeLength : Mathf.Lerp(minBladeLength, maxBladeLength, 0.5f);
                BladeLength2 = Props.defaultBladeLength2 > 0 ? Props.defaultBladeLength2 : Mathf.Lerp(minBladeLength, maxBladeLength, 0.5f);
            }


            bladeColor2 = bladeColor;
            coreColor2 = coreColor;
            if (modExt != null)
            {
                if (modExt.hiltColorOne != null)
                {
                    HiltManager.HiltColorOne = (Color)modExt.hiltColorOne;
                }
                else if (modExt.validStuffCategoriesHiltColorOne != null)
                {
                    HiltManager.HiltColorOne = StuffColorUtility.GetRandomColorFromStuffCategories(modExt.validStuffCategoriesHiltColorOne);
                }
                if (modExt.hiltColorTwo != null)
                {
                    HiltManager.HiltColorTwo = (Color)modExt.hiltColorTwo;
                }
                else if (modExt.validStuffCategoriesHiltColorTwo != null)
                {
                    HiltManager.HiltColorTwo = StuffColorUtility.GetRandomColorFromStuffCategories(modExt.validStuffCategoriesHiltColorTwo);
                }
            }
            else
            {
                if (parent.Stuff != null && Props.useStuffColor)
                {
                    HiltManager.HiltColorOne = parent.Stuff.GetColorForStuff(parent.Stuff);
                }
                else
                {
                    HiltManager.HiltColorOne = GetRandomRGBColor();
                }
                if (parent.Stuff != null && Props.useStuffColor2)
                {
                    HiltManager.HiltColorTwo = parent.Stuff.GetColorForStuff(parent.Stuff);
                }
                else
                {

                    HiltManager.HiltColorTwo = GetRandomRGBColor();
                }

            }

            // Handle preferred hilts
            if (modExt != null && modExt.preferredHilts != null && Props.availableHiltGraphics != null)
            {
                var matchingHilts = modExt.preferredHilts
                    .Where(hilt => Props.availableHiltGraphics.Contains(hilt))
                    .ToList();

                if (matchingHilts.Any())
                {
                    HiltManager.SelectedHilt = matchingHilts.RandomElement();
                }
            }
            if (HiltManager.SelectedHilt == null && Props.availableHiltGraphics != null && Props.availableHiltGraphics.Any())
            {
                HiltManager.SelectedHilt = Props.availableHiltGraphics.RandomElement();
            }

            bool hasOdysseyDLC = ModLister.CheckOdyssey("Unique Weapons");
            bool hasRoyaltyDLC = ModLister.CheckRoyalty("Persona weapon");

            // Handle Odyssey DLC
            if (hasOdysseyDLC)
            {
                HandleOdysseyDLC();
            }

            // Handle Royalty DLC
            if (hasRoyaltyDLC)
            {
                HandleRoyaltyDLC();
            }

            OnHiltPartsChanged(Wearer);
        }


        private void HandleOdysseyDLC()
        {
            if (!parent.TryGetComp<CompUniqueWeapon>(out var uniqueWeaponComp))
                return;

            var lightsaberPresetTrait = uniqueWeaponComp.TraitsListForReading
                .FirstOrDefault(trait => trait is LightsaberPresetDef) as LightsaberPresetDef;

            ApplyLightsaberPreset(lightsaberPresetTrait);
        }

        private void HandleRoyaltyDLC()
        {
            if (!parent.TryGetComp<CompBladelinkWeapon>(out var bladelinkWeaponComp))
                return;

            var lightsaberPresetTrait = bladelinkWeaponComp.TraitsListForReading?
                .FirstOrDefault(trait => trait is LightsaberPresetDef) as LightsaberPresetDef;

            ApplyLightsaberPreset(lightsaberPresetTrait);
        }

        private void ApplyLightsaberPreset(LightsaberPresetDef lightsaberPresetTrait)
        {
            if (lightsaberPresetTrait?.LightsaberPreset == null)
                return;

            var preset = lightsaberPresetTrait.LightsaberPreset;

            // Apply hilt parts
            if (preset.preferredHiltParts != null && preset.preferredHiltParts.Count > 0)
            {
                var allHiltParts = DefDatabase<HiltPartDef>.AllDefsListForReading;
                var validPresetParts = preset.preferredHiltParts
                    .Where(part => part != null && allHiltParts.Contains(part))
                    .Distinct()
                    .ToList();

                if (validPresetParts.Any())
                {
                    HiltManager.SelectedHiltParts = AllowedCategories
                        .Select(category =>
                            validPresetParts.FirstOrDefault(def => def.category == category))
                        .Where(part => part != null)
                        .ToList();
                }
            }

            // Apply hilt graphic
            if (preset.preferredHilts != null && Props.availableHiltGraphics != null)
            {
                var matchingHilts = preset.preferredHilts
                    .Where(hilt => Props.availableHiltGraphics.Contains(hilt))
                    .ToList();

                if (matchingHilts.Any())
                {
                    HiltManager.SelectedHilt = matchingHilts.FirstOrDefault();
                }
            }

            // Apply colors
            if (preset.HiltColor1 != null)
                HiltManager.HiltColorOne = preset.HiltColor1;

            if (preset.HiltColor2 != null)
                HiltManager.HiltColorTwo = preset.HiltColor2;

            if (preset.BladeColor1 != null)
                bladeColor = preset.BladeColor1;

            if (preset.BladeColor2 != null)
                bladeColor2 = preset.BladeColor2;

            if (preset.CoreColor1 != null)
                coreColor = preset.CoreColor1;

            if (preset.CoreColor2 != null)
                coreColor2 = preset.CoreColor2;
        }
        

        private Color GetRandomRGBColor()
        {
            return new Color(UnityEngine.Random.value, UnityEngine.Random.value, UnityEngine.Random.value);
        }

        private Color GetBlackOrWhiteCore()
        {
            return UnityEngine.Random.value < 1f ? Color.white : Color.black;
        }

        public void SetSoundEffect(SoundDef soundDef)
        {
            if (soundDef != null)
            {
                selectedSoundEffect = soundDef;
            }
        }



        #endregion

        #region Save/Load Data

        public override void PostExposeData()
        {
            base.PostExposeData();

            // Save and restore blade colors
            Scribe_Values.Look(ref bladeColor, "bladeColor", Color.white);
            Scribe_Values.Look(ref coreColor, "coreColor", Color.white);
            Scribe_Values.Look(ref bladeColor2, "bladeColor2", Color.white);
            Scribe_Values.Look(ref coreColor2, "coreColor2", Color.white);

            // Save and restore blade lengths
            Scribe_Values.Look(ref bladeLength, "bladeLength", 1.5f);
            Scribe_Values.Look(ref bladeLength2, "bladeLength2", 1.5f);

            // Save and restore flip state
            Scribe_Values.Look(ref isFlipped, "isFlipped", false);

            // Save and restore initialization flags
            Scribe_Values.Look(ref colorsInitialized, "colorsInitialized", false);
            Scribe_Values.Look(ref _graphicsInitialized, "graphicsInitialized", false);

            // Save and restore hilt colors
            Scribe_Values.Look(ref _hiltManager._hiltColorOne, "hiltColorOne", Color.white);
            Scribe_Values.Look(ref _hiltManager._hiltColorTwo, "hiltColorTwo", Color.white);

            // Save and restore selected hilt
            var selectedHilt = HiltManager.SelectedHilt;
            Scribe_Defs.Look(ref selectedHilt, "selectedHilt");
            HiltManager.SelectedHilt = selectedHilt;

            // Save and restore selected hilt parts
            var selectedHiltParts = HiltManager.SelectedHiltParts ?? new List<HiltPartDef>();
            Scribe_Collections.Look(ref selectedHiltParts, "selectedHiltParts", LookMode.Def);
            HiltManager.SelectedHiltParts = selectedHiltParts;

            // Save and restore current scaling values
            Scribe_Values.Look(ref currentScaleForCore1AndBlade1, "currentScaleForCore1AndBlade1", Vector3.zero);
            Scribe_Values.Look(ref currentScaleForCore2AndBlade2, "currentScaleForCore2AndBlade2", Vector3.zero);

            // Save and restore target scaling values
            Scribe_Values.Look(ref targetScaleForCore1AndBlade1, "targetScaleForCore1AndBlade1", new Vector3(bladeLength, 1f, bladeLength));
            Scribe_Values.Look(ref targetScaleForCore2AndBlade2, "targetScaleForCore2AndBlade2", new Vector3(bladeLength2, 1f, bladeLength2));

            // Save and restore current draw offset
            Scribe_Values.Look(ref currentDrawOffset, "currentDrawOffset", Vector3.zero);
            Scribe_Values.Look(ref targetDrawOffset, "targetDrawOffset", Vector3.zero);

            Scribe_Values.Look(ref stanceRotation, "stanceRotation", 0f);
            Scribe_Values.Look(ref drawOffset, "drawOffset", Vector3.zero);

            Scribe_Collections.Look(ref _hiltPartAbilitiesGranted, "hiltPartAbilitiesGranted", LookMode.Def, LookMode.Value);
            Scribe_Collections.Look(ref _hiltPartHediffsGranted, "hiltPartHediffsGranted", LookMode.Def, LookMode.Value);
        }

        #endregion

        #region Gizmos

        public IEnumerable<Gizmo> EquippedGizmos()
        {
            // Return if critical objects are null
            if (Wearer == null || parent == null || Props == null)
            {
                yield break;
            }

            // Safely return base gizmos
            var baseGizmos = base.CompGetGizmosExtra();
            if (baseGizmos != null)
            {
                foreach (Gizmo gizmo in baseGizmos)
                {
                    if (gizmo != null) yield return gizmo;
                }
            }

            bool showCustomization = (Wearer.Drafted && (!ForceLightsabers_ModSettings.lightsaberCustomizationUndrafted)) ||
                                   (!Wearer.Drafted && (ForceLightsabers_ModSettings.lightsaberCustomizationUndrafted));

            if (showCustomization && Props.canCustomize)
            {
                yield return new Command_Action
                {
                    defaultLabel = "Customize Lightsaber",
                    defaultDesc = "Customize the blade lengths, colors, and hilt of the lightsaber.",
                    icon = ContentFinder<Texture2D>.Get("UI/Icons/Gizmo/LightsaberCustomization", false) ?? BaseContent.BadTex,
                    action = () =>
                    {
                        Find.WindowStack.Add(new Dialog_LightsaberCustomization(
                            Wearer,
                            this,
                            (bladeColor, coreColor, bladeColor2, coreColor2) =>
                            {
                                this.bladeColor = bladeColor;
                                this.coreColor = coreColor;
                                this.bladeColor2 = bladeColor2;
                                this.coreColor2 = coreColor2;
                                SetShaderProperties();
                            }
                        ));
                    }
                };
            }

            if (Wearer != null && Prefs.DevMode && DebugSettings.godMode)
            {
                yield return new Command_Action
                {
                    defaultLabel = "Spin Lightsaber",
                    defaultDesc = "Perform a spinning lightsaber animation that can deflect incoming projectiles.",
                    icon = ContentFinder<Texture2D>.Get("UI/Icons/Gizmo/LightsaberSpin", false) ?? BaseContent.BadTex,
                    action = () =>
                    {
                        // Start spinning animation
                        StartSpinAnimation();
                    },
                    hotKey = KeyBindingDefOf.Misc2
                };

                yield return new Command_Toggle
                {
                    defaultLabel = "RGB Mode",
                    defaultDesc = "Toggle rainbow color cycling mode",
                    icon = ContentFinder<Texture2D>.Get("UI/Icons/Gizmo/LightsaberRGB", false) ?? BaseContent.BadTex,
                    isActive = () => isRGB,
                    toggleAction = () =>
                    {
                        isRGB = !isRGB;
                        if (!isRGB) hue = 0f;
                    },
                    hotKey = KeyBindingDefOf.Misc3
                };

                yield return new Command_Target
                {
                    defaultLabel = "Copy Hilt Parts From",
                    defaultDesc = "Target another lightsaber to copy its hilt configuration.",
                    icon = ContentFinder<Texture2D>.Get("UI/Icons/Gizmo/CopyHilt", false) ?? BaseContent.BadTex,
                    targetingParams = new TargetingParameters
                    {
                        canTargetItems = true,
                        canTargetBuildings = false,
                        canTargetPawns = false,
                        canTargetAnimals = false,
                        canTargetHumans = false,
                        mapObjectTargetsMustBeAutoAttackable = false,
                        validator = (target) =>
                        {
                            if (target.Thing == parent) return false; // Can't target self
                            var targetComp = target.Thing.TryGetComp<Comp_LightsaberBlade>();
                            return targetComp != null && targetComp.HiltManager?.SelectedHiltParts != null;
                        }
                    },
                    action = (target) =>
                    {
                        var targetComp = target.Thing.TryGetComp<Comp_LightsaberBlade>();
                        if (targetComp != null)
                        {
                            CopyHiltPartsFrom(targetComp);
                            Messages.Message($"Hilt parts copied from {target.Thing.LabelCap}", MessageTypeDefOf.PositiveEvent);
                        }
                    },
                    hotKey = KeyBindingDefOf.Misc4
                };
            }
        }

        public void CopyHiltPartsFrom(Comp_LightsaberBlade sourceLightsaber)
        {
            if (sourceLightsaber == null || sourceLightsaber.HiltManager?.SelectedHiltParts == null)
                return;

            HiltManager.SelectedHiltParts = new List<HiltPartDef>(sourceLightsaber.HiltManager.SelectedHiltParts);
            HiltManager.HiltColorOne = sourceLightsaber.HiltManager.HiltColorOne;
            HiltManager.HiltColorTwo = sourceLightsaber.HiltManager.HiltColorTwo;
            HiltManager.SelectedHilt = sourceLightsaber.HiltManager.SelectedHilt;
            OnHiltPartsChanged(Wearer);
            parent.Notify_ColorChanged();
        }


        private void StartSpinAnimation()
        {
            if (Wearer == null) return;
            AnimationDeflectionTicks = 600;
        }


        #endregion

        #region Combat and Effects

        public List<PawnRenderNode> activeRenderNodes;

        public void RecoverWearerAfterLoad()
        {
            if (cachedWearer == null)
            {
                cachedWearer = (parent.ParentHolder as Pawn_EquipmentTracker)?.pawn;
            }
        }

        public override void Notify_Equipped(Pawn pawn)
        {
            base.Notify_Equipped(pawn);

            targetScaleForCore1AndBlade1 = new Vector3(1, 1f, 1);
            targetScaleForCore2AndBlade2 = new Vector3(1, 1f, 1);
            ResetToZero();
            cachedWearer = pawn;
            GrantHiltPartAbilities(pawn);
            if (Props.useTraitColors)
            {
                bladeColor = ColorUtility.GetSyntheticCrystalColor(Wearer);
                bladeColor2 = ColorUtility.GetSyntheticCrystalColor(Wearer);
            }

            if (lightsaberSound != null && lightsaberSound.Count > 0 && selectedSoundEffect != null)
            {
                selectedSoundEffect.PlayOneShot(pawn);
            }

            if (!colorsInitialized)
            {
                InitializeColors();
            }

            if (!UnityData.IsInMainThread)
            {
                return;
            }
            else
            {
                activeRenderNodes = CompRenderNodes();
                pawn.Drawer?.renderer?.renderTree?.SetDirty();
            }
        }

        public override void Notify_Unequipped(Pawn pawn)
        {
            base.Notify_Unequipped(pawn);
            cachedWearer = null;
            compEquippable = null;
            gettingEquippable = false;
            if (pawn != null && pawn.MapHeld != null)
            {
                RemoveGlower(pawn.MapHeld);
            }
            else
            {
                RemoveGlower(parent.MapHeld);
            }

            RemoveHiltPartAbilities(pawn);
            activeRenderNodes = null;
            dirty = true;
        }

        public override List<PawnRenderNode> CompRenderNodes()
        {
            try
            {
                if (!Props.renderNodeProperties.NullOrEmpty() &&
                    parent != null &&
                    parent.ParentHolder != null &&
                    parent.ParentHolder.ParentHolder is Pawn pawn)
                {
                    List<PawnRenderNode> list = new List<PawnRenderNode>();
                    foreach (PawnRenderNodeProperties renderNodeProperty in Props.renderNodeProperties)
                    {
                        if (renderNodeProperty?.nodeClass != null && pawn.Drawer?.renderer?.renderTree != null)
                        {
                            try
                            {
                                PawnRenderNode node = (PawnRenderNode)Activator.CreateInstance(
                                    renderNodeProperty.nodeClass,
                                    pawn,
                                    renderNodeProperty,
                                    pawn.Drawer.renderer.renderTree
                                );
                                if (node != null)
                                {
                                    list.Add(node);
                                }
                            }
                            catch (Exception ex)
                            {
                                Log.Error($"Failed to create render node: {ex}");
                            }
                        }
                    }
                    return list;
                }
            }
            catch (Exception ex)
            {
                Log.Error($"Error in CompRenderNodes: {ex}");
            }

            return base.CompRenderNodes();
        }



        public void ForceUpdateScaling()
        {
            currentScaleForCore1AndBlade1 = targetScaleForCore1AndBlade1;
            currentScaleForCore2AndBlade2 = targetScaleForCore2AndBlade2;
            scaleTimer = 1f; // Mark interpolation as "complete"
            SetShaderProperties(); // Update shader
        }

        public void ResetToZero()
        {
            scaleTimer = 0f;
            currentScaleForCore1AndBlade1 = Vector3.zero;
            currentScaleForCore2AndBlade2 = Vector3.zero;
            currentDrawOffset = Vector3.zero;
        }

        public void UpdateRotationForStance(float angle)
        {
            if (isFlipped)
            {
                float standardAngle = (angle - 45) % 360;
                if (standardAngle < 0) standardAngle += 360;

                float mirroredStandardAngle = (180 - standardAngle) % 360;
                if (mirroredStandardAngle < 0) mirroredStandardAngle += 360;

                float mirroredAngle = (mirroredStandardAngle + 45) % 360;
                if (mirroredAngle < 0) mirroredAngle += 360;
                stanceRotation = mirroredAngle;
            }
            else
            {
                stanceRotation = angle;
            }
        }

        public void UpdateDrawOffsetForStance(Vector3 offset)
        {
            drawOffset = new Vector3(isFlipped ? -offset.x : offset.x, offset.y, offset.z);
            targetDrawOffset = drawOffset;
        }

        public void UpdateScalingAndOffset()
        {
            if (targetScaleForCore1AndBlade1 == null) targetScaleForCore1AndBlade1 = Vector3.zero;
            if (targetScaleForCore2AndBlade2 == null) targetScaleForCore2AndBlade2 = Vector3.zero;

            scaleTimer += 5f / TicksPerGlowerUpdate;
            float t = Mathf.Clamp(scaleTimer, 0f, 1f);
            if (IsAnimatingNow)
            {
                currentScaleForCore1AndBlade1 = Vector3.Lerp(targetScaleForCore1AndBlade1, targetScaleForCore1AndBlade1, t);
                currentScaleForCore2AndBlade2 = Vector3.Lerp(targetScaleForCore2AndBlade2, targetScaleForCore2AndBlade2, t);
            }
            else
            {
                currentScaleForCore1AndBlade1 = Vector3.Lerp(Vector3.zero, targetScaleForCore1AndBlade1, t);
                currentScaleForCore2AndBlade2 = Vector3.Lerp(Vector3.zero, targetScaleForCore2AndBlade2, t);
            }
            currentDrawOffset = Vector3.Lerp(Vector3.zero, targetDrawOffset, t);
        }

        public void SetFlipped(bool flipped)
        {
            isFlipped = flipped;
        }
        #endregion

        private void GrantHiltPartAbilities(Pawn pawn)
        {
            if (pawn?.abilities == null) return;

            var hiltParts = HiltManager?.SelectedHiltParts;
            if (hiltParts == null || !hiltParts.Any()) return;

            foreach (var hiltPart in hiltParts)
            {
                if (hiltPart?.abilities == null) continue;

                foreach (var abilityDef in hiltPart.abilities)
                {
                    if (abilityDef != null && !pawn.abilities.abilities.Any(a => a.def == abilityDef))
                    {
                        pawn.abilities.GainAbility(abilityDef);
                        _hiltPartAbilitiesGranted[hiltPart] = true;
                    }
                }
            }

            foreach (var hiltPart in hiltParts)
            {
                if (hiltPart?.hediffDefs == null) continue;

                foreach (var hiltHediff in hiltPart.hediffDefs)
                {
                    if (hiltHediff?.hediff == null) continue;

                    var hediffDef = hiltHediff.hediff;
                    var targetPartDef = hiltHediff.part;
                    if (pawn.health.hediffSet.GetFirstHediffOfDef(hediffDef) != null) continue;
                    BodyPartRecord targetPart = null;
                    if (targetPartDef != null)
                    {
                        targetPart = pawn.health.hediffSet.GetNotMissingParts()
                            .FirstOrDefault(p => p.def == targetPartDef);
                    }
                    if (targetPart == null)
                    {
                        targetPart = pawn.health.hediffSet.GetNotMissingParts()
                            .FirstOrDefault(p => p.groups?.Contains(BodyPartGroupDefOf.Torso) == true)
                            ?? pawn.health.hediffSet.GetNotMissingParts().FirstOrDefault();
                    }

                    Hediff newHediff = HediffMaker.MakeHediff(hediffDef, pawn, targetPart);
                    newHediff.Severity = hiltHediff.severity;
                    pawn.health.AddHediff(newHediff);
                }
            }
        }

        private void RemoveHiltPartAbilities(Pawn pawn)
        {
            if (pawn?.abilities == null) return;

            // Remove hediffs first
            RemoveHediffs(pawn);

            var hiltParts = HiltManager?.SelectedHiltParts;
            if (hiltParts == null || !hiltParts.Any())
            {
                _hiltPartAbilitiesGranted.Clear();
                return;
            }

            foreach (var hiltPart in hiltParts)
            {
                if (hiltPart?.abilities == null) continue;

                foreach (var abilityDef in hiltPart.abilities)
                {
                    if (abilityDef != null && _hiltPartAbilitiesGranted.ContainsKey(hiltPart))
                    {
                        var ability = pawn.abilities.abilities.FirstOrDefault(a => a.def == abilityDef);
                        if (ability != null)
                        {
                            pawn.abilities.RemoveAbility(abilityDef);
                        }
                    }
                }
            }

            _hiltPartAbilitiesGranted.Clear();
        }

        private void RemoveHediffs(Pawn pawn)
        {
            if (pawn?.health?.hediffSet == null) return;

            // Get all hediff defs from all hilt parts
            var hediffDefsToRemove = new HashSet<HediffDef>();
            var hiltParts = HiltManager?.SelectedHiltParts;

            foreach (var hiltPart in hiltParts)
            {
                if (hiltPart?.hediffDefs == null) continue;

                foreach (var hiltHediff in hiltPart.hediffDefs)
                {
                    if (hiltHediff?.hediff != null)
                    {
                        hediffDefsToRemove.Add(hiltHediff.hediff);
                    }
                }
            }

            // Remove the hediffs
            foreach (var hediffDef in hediffDefsToRemove)
            {
                var hediffs = pawn.health.hediffSet.hediffs.Where(h => h.def == hediffDef).ToList();
                foreach (var hediff in hediffs)
                {
                    pawn.health.RemoveHediff(hediff);
                }
            }
        }

        public void OnHiltPartsChanged(Pawn pawn)
        {
            if (pawn == null) return;

            RemoveHiltPartAbilities(pawn);
            GrantHiltPartAbilities(pawn);

        }

        public void ValidateAndRecoverState()
        {
            try
            {
                if (cachedWearer == null || cachedWearer.Destroyed)
                {
                    RecoverWearerAfterLoad();
                }
                if (!colorsInitialized)
                {
                    InitializeColors();
                }
                if (bladeGraphic == null)
                {
                    bladeGraphic = null; // Force recreation
                    var graphic = BladeGraphic; // This will recreate it
                }
                SetShaderProperties();
                dirty = true;
            }
            catch (Exception ex)
            {
                Log.Error($"Error recovering lightsaber state: {ex}");
            }
        }

        public void ForceReinitialize()
        {
            colorsInitialized = false;
            bladeGraphic = null;
            _graphicsInitialized = false;
            InitializeColors();
            SetShaderProperties();
        }

        public override IEnumerable<StatDrawEntry> SpecialDisplayStats()
        {
            // First, get and yield base stats
            foreach (var baseStat in base.SpecialDisplayStats() ?? Enumerable.Empty<StatDrawEntry>())
            {
                yield return baseStat;
            }

            var hiltParts = HiltManager?.SelectedHiltParts;
            if (hiltParts != null && hiltParts.Any())
            {
                // Just show a simple header for all hilt parts
                yield return new StatDrawEntry(
                    category: StatCategoryDefOf.Weapon,
                    label: "Hilt Parts",
                    valueString: hiltParts.Count.ToString(),
                    reportText: $"{hiltParts.Count} hilt parts installed",
                    displayPriorityWithinCategory: 100
                );

                // Each hilt part
                foreach (var hiltPart in hiltParts.Where(part => part != null))
                {
                    string reportText = hiltPart.description ?? "No description available.";

                    // Add hyperlink hint
                    reportText += "\n\n" + $"Click to view {hiltPart.LabelCap} details";

                    if (hiltPart.equippedStatOffsets != null && hiltPart.equippedStatOffsets.Any())
                    {
                        reportText += "\n\nStat Modifiers:";
                        foreach (var statMod in hiltPart.equippedStatOffsets)
                        {
                            if (statMod?.stat != null)
                            {
                                string sign = statMod.value >= 0 ? "+" : "";
                                reportText += $"\n• {statMod.stat.LabelCap}: {sign}{statMod.value.ToStringByStyle(statMod.stat.toStringStyle)}";
                            }
                        }
                    }

                    // Add abilities section
                    if (hiltPart.abilities != null && hiltPart.abilities.Any())
                    {
                        reportText += "\n\nGrants Abilities:";
                        foreach (var ability in hiltPart.abilities.Where(ab => ab != null))
                        {
                            reportText += $"\n• {ability.LabelCap}";
                        }
                    }

                    // Add hediff effects section
                    if (hiltPart.hediffDefs != null && hiltPart.hediffDefs.Any())
                    {
                        reportText += "\n\nHediff Effects:";
                        foreach (var hediffDef in hiltPart.hediffDefs)
                        {
                            if (hediffDef?.hediff != null)
                            {
                                string severityText = hediffDef.severity != 0 ?
                                    $" (Severity: {hediffDef.severity:0.##})" : "";
                                reportText += $"\n• {hediffDef.hediff.LabelCap}{severityText}";
                            }
                        }
                    }

                    // Add special effects section
                    if (hiltPart.effects != null && hiltPart.effects.Any())
                    {
                        reportText += "\n\nSpecial Effects:";
                        foreach (var effect in hiltPart.effects.Where(e => e != null && e.EffecterDef != null))
                        {
                            reportText += $"\n• {effect.EffecterDef.LabelCap}";
                            if (effect.minTime > 0 || effect.maxTime > 0)
                            {
                                reportText += $" ({effect.minTime}-{effect.maxTime} ticks)";
                            }
                        }
                    }

                    yield return new StatDrawEntry(
                        category: StatCategoryDefOf.Weapon,
                        label: $"  {hiltPart.LabelCap}",
                        valueString: "", // Leave value empty for the part itself
                        reportText: reportText,
                        displayPriorityWithinCategory: 150,
                        hyperlinks: new List<Dialog_InfoCard.Hyperlink> { new Dialog_InfoCard.Hyperlink(hiltPart) }
                    );
                }
            }
            else
            {
                // Show if no hilt parts are installed
                yield return new StatDrawEntry(
                    category: StatCategoryDefOf.Weapon,
                    label: "Hilt Parts",
                    valueString: "None",
                    reportText: "No hilt parts installed",
                    displayPriorityWithinCategory: 100
                );
            }

            // Blade Configuration Section
            string bladeReportText = $"Primary Blade:\n• Length: {BladeLength:0.0}m\n• Color: {GetColorName(bladeColor)}\n• Core: {GetColorName(coreColor)}";

            if (bladeLength2 > 0)
            {
                bladeReportText += $"\n\nSecondary Blade:\n• Length: {BladeLength2:0.0}m\n• Color: {GetColorName(bladeColor2)}\n• Core: {GetColorName(coreColor2)}";
            }

            if (vibrationrate > 0 || vibrationrate2 > 0)
            {
                bladeReportText += $"\n\nVibration Rates:\n• Primary: {vibrationrate:0.0}\n• Secondary: {vibrationrate2:0.0}";
            }

            yield return new StatDrawEntry(
                category: StatCategoryDefOf.Weapon,
                label: "Blade Configuration",
                valueString: $"{BladeLength:0.0}m",
                reportText: bladeReportText,
                displayPriorityWithinCategory: 500
            );

            // Special Features Section
            List<string> features = new List<string>();
            if (isRGB) features.Add("RGB Color Cycling");
            if (Props.useTraitColors) features.Add("Trait-Based Colors");

            if (features.Any())
            {
                yield return new StatDrawEntry(
                    category: StatCategoryDefOf.Weapon,
                    label: "Special Features",
                    valueString: features.Count.ToString(),
                    reportText: string.Join("\n", features.Select(f => $"• {f}")),
                    displayPriorityWithinCategory: 550
                );
            }

            if (selectedSoundEffect != null && lightsaberSound != null && lightsaberSound.Count > 1)
            {
                string soundReportText = $"Current sound: {selectedSoundEffect.LabelCap}\n\nAvailable Sounds:";
                foreach (var sound in lightsaberSound.Where(s => s != null))
                {
                    soundReportText += $"\n• {sound.LabelCap}";
                }

                yield return new StatDrawEntry(
                    category: StatCategoryDefOf.Weapon,
                    label: "Sound Profile",
                    valueString: selectedSoundEffect.LabelCap,
                    reportText: soundReportText,
                    displayPriorityWithinCategory: 600,
                    hyperlinks: new List<Dialog_InfoCard.Hyperlink> { new Dialog_InfoCard.Hyperlink(selectedSoundEffect) }
                );
            }
        }

        // Helper method to get color names
        private string GetColorName(Color color)
        {
            // Simple color name detection
            if (color == Color.red) return "Red";
            if (color == Color.blue) return "Blue";
            if (color == Color.green) return "Green";
            if (color == Color.yellow) return "Yellow";
            if (color == Color.cyan) return "Cyan";
            if (color == Color.magenta) return "Magenta";
            if (color == Color.white) return "White";
            if (color == Color.black) return "Black";
            if (color == Color.gray) return "Gray";
            if (color == new Color(1f, 0.5f, 0f)) return "Orange";
            if (color == new Color(0.5f, 0f, 1f)) return "Purple";

            // Try to match common lightsaber colors
            float r = color.r, g = color.g, b = color.b;

            if (r > 0.9f && g < 0.3f && b < 0.3f) return "Red";
            if (r < 0.3f && g < 0.3f && b > 0.9f) return "Blue";
            if (r < 0.3f && g > 0.9f && b < 0.3f) return "Green";
            if (r > 0.9f && g > 0.9f && b < 0.3f) return "Yellow";
            if (r < 0.3f && g > 0.9f && b > 0.9f) return "Cyan";
            if (r > 0.9f && g < 0.3f && b > 0.9f) return "Magenta";

            // For custom colors, show RGB values
            return $"Custom (R:{r:0.##}, G:{g:0.##}, B:{b:0.##})";
        }

    }




    public class CompProperties_LightsaberBlade : CompProperties
    {
        public GraphicData bladeGraphicData;
        public float defaultBladeLength;
        public float defaultBladeLength2;
        public float maxBladeLength2 = 1f;
        public float minBladeLength2 = 1f;
        public float minBladeLength1 = 1f;
        public float maxBladeLength1 = 1f;
        public bool useStuffColor = false;
        public bool useStuffColor2 = false;
        public FleckDef Fleck;
        public List<SoundDef> lightsaberSound;
        public List<HiltDef> availableHiltGraphics;
        public List<HiltPartCategoryDef> allowedCategories;
        public List<PawnRenderNodeProperties> renderNodeProperties;
        public bool canCustomize = true;
        public bool useTraitColors = false;

        public DialogOptions dialogOptions = new DialogOptions();
        public CompProperties_LightsaberBlade()
        {
            this.compClass = typeof(Comp_LightsaberBlade);
        }
    }

    public class DialogOptions
    {
        public bool showColorMenu = true;
        public bool showHiltMenu = true;
        public bool showColorPresets = true;
        public bool showSoundMenu = true;

        public bool showBladeCustomization = true;
        public bool showBladeLength1Slider = true;
        public bool showBladeLength2Slider = true;
        public bool showBlade1VibrationSlider = true;
        public bool showBlade2VibrationSlider = true;


    }
}