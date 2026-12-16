using Godot;
using GolemFactory.UI;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// The full screens: the Workbench, Management, the Pack and the rest. Anything that must
    /// yield to one -- the player's movement and keys, the HUD, the build bar -- asks
    /// <see cref="AnyOpen"/> instead of knowing every screen by name. The world's
    /// <see cref="ScreenCoordinator"/> keeps the list, where every full screen registers.
    /// </summary>
    public static class ModalScreens
    {
        public static bool AnyOpen(SceneTree tree) =>
            (tree.GetFirstNodeInGroup(WorldNode.GroupName) as WorldNode)?.Sandbox?.Screens.AnyOpen ?? false;
    }
}
