using System.Collections.Generic;
using System.Linq;
using GolemFactory.Compat;
using GolemFactory.Golems;
using GolemFactory.PunchCards;
using GolemFactory.World;

namespace GolemFactory.Layouts
{
    /// <summary>
    /// What it takes to build a golem again as it stood: its chassis, its whole program, its tile
    /// and its facing (docs/layouts-design.md §0.5). Not what it held: a dismantle hands that to
    /// the pack. <c>GolemConstructionStation.TryRebuildGolem</c> builds from it.
    /// </summary>
    public sealed class GolemCopy
    {
        /// <summary>The golem's name, kept so "Scavenger #4" comes back as #4.</summary>
        public string GolemId { get; private set; }
        public ChassisDefinition Chassis { get; private set; }
        public LogicCoreDefinition LogicCore { get; private set; }
        public IReadOnlyList<AppendageActionDefinition> Cards { get; private set; }
        public IReadOnlyList<string> ItemTypes { get; private set; }
        public IReadOnlyList<int> Quantities { get; private set; }
        public Vector2Int Cell { get; private set; }
        public Facing Facing { get; private set; }

        /// <summary>The golem's own record, for an undo to give back; null in a layout. A stamped golem never takes it.</summary>
        public GolemRecord Record { get; private set; }

        /// <summary>A copy of <paramref name="golem"/>, or null for one the player didn't build.</summary>
        public static GolemCopy Of(GolemEntity golem)
        {
            GolemProgram program = golem?.Program;
            if (program?.chassis == null || !golem.IsRuntimeSpawned)
            {
                return null;
            }
            GolemCopy copy = Of(program, golem.GolemId, golem.Cell, golem.Facing);
            copy.Record = golem.Record;
            return copy;
        }

        internal static GolemCopy Of(GolemProgram program, string golemId, Vector2Int cell, Facing facing)
        {
            int[] slots = Enumerable.Range(0, program.appendages.Count).ToArray();
            return new GolemCopy
            {
                GolemId = golemId,
                Chassis = program.chassis,
                LogicCore = program.logicCore,
                Cards = program.appendages.ToArray(),
                ItemTypes = slots.Select(program.GetItemTypeAt).ToArray(),
                Quantities = slots.Select(program.GetQuantityAt).ToArray(),
                Cell = cell,
                Facing = facing,
            };
        }

        /// <summary>The same golem to build on another cell, facing another way.</summary>
        public GolemCopy At(Vector2Int cell, Facing facing)
        {
            var moved = (GolemCopy)MemberwiseClone();
            moved.Cell = cell;
            moved.Facing = facing;
            return moved;
        }

        /// <summary>Whether <paramref name="golem"/> still runs exactly this program.</summary>
        public bool SameProgram(GolemEntity golem)
        {
            GolemCopy now = Of(golem);
            return now != null && SameProgram(now);
        }

        internal bool SameProgram(GolemCopy now)
        {
            return now.Chassis == Chassis && now.LogicCore == LogicCore && now.Cards.SequenceEqual(Cards)
                && now.ItemTypes.SequenceEqual(ItemTypes) && now.Quantities.SequenceEqual(Quantities);
        }
    }
}
