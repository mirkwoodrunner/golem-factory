using System;
using System.Collections.Generic;
using System.Linq;
using GolemFactory.Buildings;
using GolemFactory.Compat;
using GolemFactory.Golems;
using GolemFactory.Layouts;
using GolemFactory.PunchCards;
using GolemFactory.World;

namespace GolemFactory.Save
{
    /// <summary>
    /// A piece of a factory that isn't standing, as a save keeps it: the same entries a standing one
    /// has, without what it would hold (docs/layouts-design.md §7).
    /// </summary>
    [Serializable]
    public sealed class LayoutEntry
    {
        public List<BuildingEntry> buildings = new List<BuildingEntry>();
        public List<GolemEntry> golems = new List<GolemEntry>();
    }

    /// <summary>A layout the player kept, and its name (docs/layouts-design.md §5).</summary>
    [Serializable]
    public sealed class SavedLayoutEntry
    {
        public string name;
        public LayoutEntry layout = new LayoutEntry();
    }

    /// <summary>Copies to a save's entries and back.</summary>
    public static class LayoutEntries
    {
        public static LayoutEntry Of(IEnumerable<BuildingCopy> buildings, IEnumerable<GolemCopy> golems) => new LayoutEntry
        {
            buildings = buildings.Select(b => new BuildingEntry
            {
                prefabKey = b.PrefabKey,
                cellX = b.Cell.x,
                cellY = b.Cell.y,
                facing = (int)b.Facing,
                depotLabels = b.Labels.ToList(),
            }).ToList(),
            golems = golems.Select(g => new GolemEntry
            {
                chassisName = g.Chassis.name,
                logicCoreName = g.LogicCore?.name,
                appendageNames = g.Cards.Select(c => c.name).ToList(),
                appendageItemTypes = g.ItemTypes.ToList(),
                appendageQuantities = g.Quantities.ToList(),
                cellX = g.Cell.x,
                cellY = g.Cell.y,
                facing = (int)g.Facing,
                wasRuntimeSpawned = true,
            }).ToList(),
        };

        /// <summary>
        /// What <paramref name="entry"/> describes, by this build's names. A building or a chassis it
        /// doesn't know any more is left out, and a card is dropped from its program, as a load does
        /// with a golem that stands.
        /// </summary>
        public static void Read(LayoutEntry entry, DefinitionCatalog catalog, Func<string, PlaceableBuilding> prefabs,
            out List<BuildingCopy> buildings, out List<GolemCopy> golems)
        {
            buildings = (entry.buildings ?? new List<BuildingEntry>()).Where(b => prefabs(b.prefabKey) != null)
                .Select(b => BuildingCopy.Of(b.prefabKey, new Vector2Int(b.cellX, b.cellY), (Facing)b.facing, b.depotLabels)).ToList();
            golems = new List<GolemCopy>();
            foreach (GolemEntry g in entry.golems ?? new List<GolemEntry>())
            {
                ChassisDefinition chassis = catalog.FindChassis(g.chassisName);
                if (chassis == null)
                {
                    continue;
                }
                var program = new GolemProgram();
                program.TryAssignChassis(chassis);
                SaveLoadService.RestoreProgram(g, program, catalog);
                golems.Add(GolemCopy.Of(program, null, new Vector2Int(g.cellX, g.cellY), (Facing)g.facing));
            }
        }
    }
}
