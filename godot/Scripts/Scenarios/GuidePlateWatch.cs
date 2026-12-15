using Godot;

namespace GolemFactory.Nodes.Scenarios
{
    /// <summary>
    /// Looks at every frame as it will be drawn while the Workbench is open, for the guide's plate over
    /// the vault or the lever: a step reads only the frames it runs in, and a plate that docks a frame
    /// late is wrong for one frame between them. Last of the frame's nodes, then past the layout the
    /// engine does after them (RenderingServer.FramePreDraw would say the same, but not headless).
    /// </summary>
    internal sealed partial class GuidePlateWatch : Node
    {
        private TutorialPanel _panel;
        private WorkbenchScreen _bench;

        /// <summary>Frames with the plate and the Workbench both up: 0 means nothing was checked.</summary>
        public int Frames { get; private set; }

        /// <summary>The first frame that had the plate over the vault or the lever, said; or null.</summary>
        public string Failure { get; private set; }

        public static GuidePlateWatch Start(Node parent, TutorialPanel panel, WorkbenchScreen bench)
        {
            var watch = new GuidePlateWatch { _panel = panel, _bench = bench, ProcessPriority = int.MaxValue };
            parent.AddChild(watch);
            return watch;
        }

        /// <summary>Ends the watch. Why it failed, a watch that saw nothing included; null if it passed.</summary>
        public string Finish()
        {
            QueueFree();
            return Failure ?? (Frames > 0 ? null : "no frame had the plate over the Workbench");
        }

        // Twice deferred: the first lands among the frame's layout calls, the second after them.
        public override void _Process(double delta) =>
            Callable.From(() => Callable.From(Look).CallDeferred()).CallDeferred();

        private void Look()
        {
            if (!IsInstanceValid(this) || !_bench.RootControl.IsVisibleInTree() || !_panel.Plate.IsVisibleInTree())
            {
                return;
            }
            Frames++;
            Rect2 plate = _panel.Plate.GetGlobalRect();
            foreach (Control control in new[] { _bench.VaultView, _bench.Lever })
            {
                if (Failure == null && plate.Intersects(control.GetGlobalRect()))
                {
                    Failure = $"on frame {Frames} with the Workbench open, the plate {plate} was over {control.Name} {control.GetGlobalRect()}";
                }
            }
        }
    }
}
