using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Verse;

namespace Lightsaber.Quests
{
    internal class GenStep_Prefab : GenStep_Scatterer
    {
        public PrefabDef prefabDef;
        public bool spawnAsBlueprint = false;
        public Faction spawnFaction = null;

        // Store the actual prefab size once loaded
        private int prefabWidth;
        private int prefabHeight;

        public override int SeedPart => 913432592;

        protected override bool CanScatterAt(IntVec3 c, Map map)
        {
            if (!base.CanScatterAt(c, map))
            {
                return false;
            }

            // If no prefab defined, we can't spawn anything
            if (prefabDef == null)
            {
                Log.Warning("GenStep_PrefabStash: No prefabDef specified");
                return false;
            }

            // Update prefab dimensions before checking
            prefabWidth = prefabDef.size.x;
            prefabHeight = prefabDef.size.z;

            // Calculate the rect that the prefab will occupy
            CellRect rect = GetPrefabRectAt(c);

            // Check if this overlaps with any already used areas
            if (MapGenerator.TryGetVar<List<CellRect>>("UsedRects", out var usedRects)
                && usedRects.Any(x => x.Overlaps(rect)))
            {
                return false;
            }

            // Check all cells in the rect are valid
            foreach (IntVec3 cell in rect)
            {
                if (!cell.InBounds(map))
                {
                    return false;
                }

                // Check terrain can support structures
                if (!cell.SupportsStructureType(map, TerrainAffordanceDefOf.Heavy))
                {
                    return false;
                }

                // Check if cell is blocked by existing buildings
                Building building = cell.GetEdifice(map);
                if (building != null && building.def.passability == Traversability.Impassable)
                {
                    return false;
                }

                // Check if cell has terrain that would prevent building
                TerrainDef terrain = cell.GetTerrain(map);
                if (terrain.HasTag("Water") || terrain.HasTag("MarshyTerrain"))
                {
                    return false;
                }
            }

            return true;
        }

        protected override void ScatterAt(IntVec3 loc, Map map, GenStepParams parms, int count = 1)
        {
            if (prefabDef == null)
            {
                Log.Error("GenStep_PrefabStash: Attempted to spawn null prefab");
                return;
            }

            // Update prefab dimensions
            prefabWidth = prefabDef.size.x;
            prefabHeight = prefabDef.size.z;

            CellRect prefabRect = GetPrefabRectAt(loc).ClipInsideMap(map);

            // Add to used rects so other generation steps don't overlap
            List<CellRect> usedRects = MapGenerator.GetOrGenerateVar<List<CellRect>>("UsedRects");

            PrepareTerrain(loc, map, prefabDef);

            Faction faction = spawnFaction ?? map.ParentFaction;
            PrefabUtility.SpawnPrefab(
                prefab: prefabDef,
                map: map,
                pos: loc,
                rot: Rot4.North,
                faction: faction,
                blueprint: false
            );

            // Mark the area as used
            MapGenerator.SetVar("RectOfInterest", prefabRect);
            usedRects.Add(prefabRect);

            Log.Message($"Spawned prefab {prefabDef.defName} at {loc} with size {prefabWidth}x{prefabHeight}");
        }

        private CellRect GetPrefabRectAt(IntVec3 center)
        {
            // For even-sized prefabs, we need to handle the offset correctly
            int xOffset = prefabWidth % 2 == 0 ? 1 : 0;
            int zOffset = prefabHeight % 2 == 0 ? 1 : 0;

            return new CellRect(
                center.x - (prefabWidth / 2) + xOffset,
                center.z - (prefabHeight / 2) + zOffset,
                prefabWidth,
                prefabHeight
            );
        }

        private void PrepareTerrain(IntVec3 center, Map map, PrefabDef def)
        {
            CellRect cellRect = GetPrefabRectAt(center);
            foreach (IntVec3 cell in cellRect.Cells)
            {
                if (cell.InBounds(map))
                {
                    List<Thing> things = cell.GetThingList(map);
                    for (int i = things.Count - 1; i >= 0; i--)
                    {
                        Thing thing = things[i];
                        if (thing.def.category == ThingCategory.Item ||
                            thing.def.category == ThingCategory.Plant ||
                            thing.def.IsFilth ||
                            thing.def.passability == Traversability.Impassable)
                        {
                            thing.Destroy();
                        }
                    }
                }
            }
        }

        public override void Generate(Map map, GenStepParams parms)
        {
            if (preferMapCenter)
            {
                TrySpawnNearMapCenter(map, parms);
            }
            else
            {
                base.Generate(map, parms);
            }
        }

        private void TrySpawnNearMapCenter(Map map, GenStepParams parms)
        {
            IntVec3 center = map.Center;
            int maxRadius = Mathf.Min(map.Size.x, map.Size.z) / 4; // Search within quarter of map

            for (int radius = 0; radius <= maxRadius; radius += 5)
            {
                int locationsToTry = Mathf.Max(8, radius * 2);

                for (int i = 0; i < locationsToTry; i++)
                {
                    float angle = Rand.Range(0f, 360f);
                    float distance = radius;

                    IntVec3 candidate = new IntVec3(
                        center.x + (int)(Mathf.Cos(angle * Mathf.Deg2Rad) * distance),
                        0,
                        center.z + (int)(Mathf.Sin(angle * Mathf.Deg2Rad) * distance)
                    );

                    if (candidate.InBounds(map) && CanScatterAt(candidate, map))
                    {
                        ScatterAt(candidate, map, parms, 1);
                        return;
                    }
                }
            }

            Log.Warning($"Could not find valid location near center for prefab {prefabDef?.defName}, trying anywhere...");
            base.Generate(map, parms);
        }

        private bool preferMapCenter = true;
    }
}