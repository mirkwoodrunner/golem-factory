using System;
using System.Collections.Generic;
using System.Linq;
using GolemFactory.Buildings;
using GolemFactory.Compat;
using GolemFactory.World;

namespace GolemFactory.Layouts
{
    /// <summary>
    /// What it takes to build a building again as it stood: which one, where, facing which way,
    /// and the labels on its crate (docs/layouts-design.md §0.5). Not what was in it: a
    /// demolition hands that to the pack.
    /// </summary>
    public sealed class BuildingCopy
    {
        public string PrefabKey { get; private set; }
        public Vector2Int Cell { get; private set; }
        public Facing Facing { get; private set; }
        public IReadOnlyList<string> Labels { get; private set; }

        /// <summary>A copy of <paramref name="building"/>, or null for one the player didn't build.</summary>
        public static BuildingCopy Of(PlaceableBuilding building)
        {
            if (building == null || !building.IsRuntimePlaced)
            {
                return null;
            }
            ICrate crate = building.GetPart<ICrate>();
            return new BuildingCopy
            {
                PrefabKey = building.PrefabKey,
                Cell = building.Cell,
                Facing = building.Facing,
                Labels = crate != null && crate.CanLabel ? crate.Labels.ToArray() : Array.Empty<string>(),
            };
        }

        /// <summary>A copy read back from a save.</summary>
        internal static BuildingCopy Of(string prefabKey, Vector2Int cell, Facing facing, IEnumerable<string> labels) => new BuildingCopy
        {
            PrefabKey = prefabKey,
            Cell = cell,
            Facing = facing,
            Labels = labels?.ToArray() ?? Array.Empty<string>(),
        };

        /// <summary>The same building to build on another cell, facing another way.</summary>
        public BuildingCopy At(Vector2Int cell, Facing facing)
        {
            var moved = (BuildingCopy)MemberwiseClone();
            moved.Cell = cell;
            moved.Facing = facing;
            return moved;
        }

        /// <summary>Puts the copy's labels on the crate of <paramref name="building"/>.</summary>
        public void Label(PlaceableBuilding building)
        {
            if (Labels.Count > 0)
            {
                building.GetPart<ICrate>()?.SetLabels(Labels.ToArray());
            }
        }
    }
}
