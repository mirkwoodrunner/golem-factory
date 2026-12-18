using GolemFactory.Golems;
using GolemFactory.Layouts;

namespace GolemFactory.Buildings
{
    /// <summary>
    /// Builds a golem from a copy of one, at its price: undo's way back from the wrecking bar, and a
    /// layout's golems (docs/layouts-design.md §2, §4). The counterpart of <see cref="IGolemDismantler"/>, on the
    /// station for the same reason: a golem's birth and death stay in one file.
    /// </summary>
    public interface IGolemRebuilder
    {
        /// <summary>
        /// Charges the chassis and stands the golem on the copy's tile, programmed. Refuses whole,
        /// with nothing charged, and <paramref name="refusalReason"/> is a sentence for the player.
        /// Whether the tile is free is the caller's question.
        /// </summary>
        bool TryRebuildGolem(GolemCopy copy, out GolemEntity golem, out string refusalReason);

        /// <summary>As <see cref="TryRebuildGolem"/>, but another golem like the copy's, with a number of its own.</summary>
        bool TryStampGolem(GolemCopy copy, out GolemEntity golem, out string refusalReason);

        /// <summary>How many more golems the workshop holds.</summary>
        int GolemRoom { get; }
    }
}
