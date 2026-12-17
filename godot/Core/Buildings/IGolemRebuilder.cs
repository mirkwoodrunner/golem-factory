using GolemFactory.Golems;
using GolemFactory.Layouts;

namespace GolemFactory.Buildings
{
    /// <summary>
    /// Builds a golem again from a copy of it, at its price: undo's way back from the wrecking bar
    /// (docs/layouts-design.md §4). The counterpart of <see cref="IGolemDismantler"/>, on the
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
    }
}
