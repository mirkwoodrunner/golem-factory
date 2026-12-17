using System;
using System.Collections.Generic;
using System.Linq;
using GolemFactory.Buildings;
using GolemFactory.Compat;
using GolemFactory.Economy;
using GolemFactory.Golems;
using GolemFactory.Layouts;
using GolemFactory.PunchCards;
using GolemFactory.UI;

namespace GolemFactory.Player
{
    /// <summary>
    /// What the player has built and demolished, newest last, and the way back (docs/layouts-design.md
    /// §4). Undo takes back what was built, for its full price, and builds again what was demolished,
    /// for its price, through the same doors the player's own clicks use: it can't make goods.
    ///
    /// <para>
    /// A click, and the drag it starts, is one step. A step is undone whole or refused whole, and a
    /// refusal leaves it on top to try again. What can no longer be undone is passed over: a building
    /// that has gone some other way, or a golem the player has reprogrammed since, whose program an undo
    /// would throw away.
    /// </para>
    /// </summary>
    public sealed class BuildHistory
    {
        /// <summary>How many steps back undo reaches.</summary>
        public const int Depth = 20;

        public const string Nothing = "Nothing to undo";

        /// <summary>What an undo did, in the player's words; or why it did nothing.</summary>
        public readonly struct Result
        {
            public readonly bool Done;
            public readonly string Text;

            public Result(bool done, string text)
            {
                Done = done;
                Text = text;
            }
        }

        // One thing a step did. Built: Building or Golem stands because of it. Otherwise it went,
        // and the copy is how to build it again.
        private sealed class Piece
        {
            public bool Built;
            public PlaceableBuilding Building;
            public BuildingCopy BuildingCopy;
            public GolemEntity Golem;
            public GolemCopy GolemCopy;
        }

        // What one undo takes back. The outlines follow the pieces: they go back to what they were
        // once everything built is gone and everything demolished stands.
        private sealed class Step
        {
            public readonly List<Piece> Pieces = new List<Piece>();
            public readonly List<Outline> Drawn = new List<Outline>();
            public readonly List<Outline> Gone = new List<Outline>();
        }

        private readonly BuildModeController _build;
        private readonly List<Step> _steps = new List<Step>();
        private Step _gesture; // the step the live click or drag adds to
        private bool _inGesture;
        private bool _undoing;

        internal BuildHistory(BuildModeController build) => _build = build;

        /// <summary>
        /// Whether the player isn't the one building: a load, or the playtest kit. Nothing is
        /// noted then, so undo never takes back what they didn't do.
        /// </summary>
        public Func<bool> Suspended { get; set; }

        public int Count => _steps.Count;

        /// <summary>
        /// True while an undo works: the build mode floats no prices over the tiles then, since the
        /// undo says the whole of it in one line (<see cref="Result.Text"/>).
        /// </summary>
        internal bool Undoing => _undoing;

        public void Clear()
        {
            _steps.Clear();
            EndGesture();
        }

        /// <summary>A click: everything until <see cref="EndGesture"/> is one step.</summary>
        internal void BeginGesture()
        {
            _inGesture = true;
            _gesture = null;
        }

        internal void EndGesture()
        {
            _inGesture = false;
            _gesture = null;
        }

        internal void Placed(PlaceableBuilding building) => Note(new Piece { Built = true, Building = building });

        internal void Demolished(PlaceableBuilding building)
        {
            BuildingCopy copy = BuildingCopy.Of(building);
            if (copy != null)
            {
                Note(new Piece { Building = building, BuildingCopy = copy });
            }
        }

        /// <summary>A golem built at the station: a step of its own.</summary>
        public void GolemBuilt(GolemEntity golem)
        {
            GolemCopy copy = GolemCopy.Of(golem);
            if (copy != null)
            {
                EndGesture();
                Note(new Piece { Built = true, Golem = golem, GolemCopy = copy });
            }
        }

        /// <summary>A golem the wrecking bar took, copied before it went. Null for one nobody built.</summary>
        internal void GolemDismantled(GolemEntity golem, GolemCopy copy)
        {
            if (copy != null)
            {
                // A step of its own, even at the start of a sweep that goes on to take buildings.
                _gesture = null;
                Note(new Piece { Golem = golem, GolemCopy = copy });
                _gesture = null;
            }
        }

        /// <summary>A golem a stamp built: part of the stamp's step, with its buildings.</summary>
        internal void GolemStamped(GolemEntity golem) =>
            Note(new Piece { Built = true, Golem = golem, GolemCopy = GolemCopy.Of(golem) });

        /// <summary>Outlines that came and went with what the player did: part of its step, or one of its own.</summary>
        internal void Outlined(IReadOnlyCollection<Outline> drawn, IReadOnlyCollection<Outline> gone)
        {
            if (NextStep() is Step step)
            {
                // One that came and went in the same step was never there.
                step.Gone.AddRange(gone.Where(o => !step.Drawn.Remove(o)));
                step.Drawn.AddRange(drawn);
            }
        }

        private void Note(Piece piece) => NextStep()?.Pieces.Add(piece);

        // The step to add to, or null while nothing is noted.
        private Step NextStep()
        {
            if (_undoing || Suspended?.Invoke() == true)
            {
                return null;
            }
            if (_inGesture && _gesture != null)
            {
                return _gesture;
            }
            var step = new Step();
            _steps.Add(step);
            if (_steps.Count > Depth)
            {
                _steps.RemoveAt(0);
            }
            _gesture = _inGesture ? step : null;
            return step;
        }

        /// <summary>Undoes the newest step that still can be.</summary>
        public Result Undo()
        {
            _build.EndDrag(); // a run being laid is finished first, then taken back whole
            while (_steps.Count > 0)
            {
                Step last = _steps[_steps.Count - 1];
                List<Piece> step = last.Pieces;
                step.RemoveAll(IsStale);
                last.Drawn.RemoveAll(o => !_build.Outlines.IsDrawn(o));
                if (step.Count == 0 && last.Drawn.Count == 0 && !last.Gone.Any(_build.Outlines.CanReturn))
                {
                    _steps.RemoveAt(_steps.Count - 1);
                    continue;
                }

                var refunded = new List<RecipeIngredient>();
                var charged = new List<RecipeIngredient>();
                string outlines = "";
                _undoing = true;
                try
                {
                    // A golem is a step of its own, or part of a stamp, where everything was built.
                    string refusal = step.Count == 1 && step[0].GolemCopy != null ? UndoGolem(step[0], refunded, charged)
                        : step.Any(p => p.GolemCopy != null) ? UndoStamp(step, refunded)
                        : UndoBuildings(step, refunded, charged);
                    if (refusal != null)
                    {
                        return new Result(false, refusal);
                    }
                    _build.Outlines.Remove(last.Drawn);
                    int back = _build.Outlines.PutBack(last.Gone);
                    outlines = last.Drawn.Count > 0 ? "Took back " + Outlines(last.Drawn.Count) : "Put back " + Outlines(back);
                }
                finally
                {
                    _undoing = false;
                }
                _steps.RemoveAt(_steps.Count - 1);
                return new Result(true, (step.Count == 0 ? outlines : Describe(step)) + Goods("+", refunded) + Goods("-", charged));
            }
            return new Result(false, Nothing);
        }

        private static string Outlines(int count) => count + (count == 1 ? " outline" : " outlines");

        private static bool IsStale(Piece piece) =>
            piece.Built && (piece.Golem != null
                ? piece.Golem.IsRemoved || !piece.GolemCopy.SameProgram(piece.Golem)
                : piece.Building.IsRemoved);

        // Null when done, else why not.
        private string UndoGolem(Piece piece, List<RecipeIngredient> refunded, List<RecipeIngredient> charged)
        {
            if (piece.Built)
            {
                return _build.TakeBack(piece.Golem, refunded);
            }
            Vector2Int cell = piece.GolemCopy.Cell;
            if (_build.OccupantAt(cell) != null || _build.TryFindGolemAt(cell, out _))
            {
                return $"Can't put {GolemNames.Short(piece.Golem)} back: its tile is taken";
            }
            string refusal = _build.PutBack(piece.GolemCopy, out GolemEntity golem);
            if (refusal == null)
            {
                charged.AddRange(piece.GolemCopy.Chassis.cost);
                // An older step may be the one that built it.
                foreach (Piece older in _steps.SelectMany(s => s.Pieces).Where(p => p.Golem == piece.Golem && p != piece))
                {
                    older.Golem = golem;
                }
            }
            return refusal;
        }

        // Everything a stamp built, taken back at once: the room for all of it is asked first.
        private string UndoStamp(List<Piece> step, List<RecipeIngredient> refunded)
        {
            GolemEntity held = step.Select(p => p.Golem).FirstOrDefault(g => g != null && g.IsHeld);
            if (held != null)
            {
                return $"Can't undo: put {GolemNames.Short(held)} down first";
            }
            List<RecipeIngredient> refund = BuildModeController.Totals(step.SelectMany(p =>
                p.Golem != null ? _build.RefundFor(p.Golem) : BuildModeController.RefundFor(p.Building)));
            string misfit = _build.Wallet?.FirstMisfit(refund);
            if (misfit != null)
            {
                return $"Can't undo: pack full of {ItemTiers.DisplayName(misfit)}";
            }
            _build.Batch(() =>
            {
                foreach (Piece p in step)
                {
                    if (p.Golem != null)
                    {
                        _build.TakeBack(p.Golem, new List<RecipeIngredient>());
                    }
                    else
                    {
                        _build.TakeBack(p.Building);
                    }
                }
            });
            refunded.AddRange(refund);
            return null;
        }

        // Everything is asked before anything moves, so a refused step leaves the world as it was.
        private string UndoBuildings(List<Piece> step, List<RecipeIngredient> refunded, List<RecipeIngredient> charged)
        {
            List<Piece> back = step.Where(p => p.Built).ToList();
            List<Piece> again = step.Where(p => !p.Built).ToList();
            PlayerWallet wallet = _build.Wallet;

            List<RecipeIngredient> refund = BuildModeController.Totals(back.SelectMany(p => BuildModeController.RefundFor(p.Building)));
            string misfit = wallet?.FirstMisfit(refund);
            if (misfit != null)
            {
                return $"Can't undo: pack full of {ItemTiers.DisplayName(misfit)}";
            }

            var prices = new List<RecipeIngredient>();
            foreach (BuildingCopy copy in again.Select(p => p.BuildingCopy))
            {
                object there = _build.OccupantAt(copy.Cell);
                if (there != null && back.All(b => b.Building != there) && !_build.CanStandAgain(copy.PrefabKey, copy.Cell))
                {
                    return $"Can't put the {BuildMenuLabels.NameFor(copy.PrefabKey)} back: its tile is taken";
                }
                prices.AddRange(_build.FindPrefab(copy.PrefabKey)?.Cost ?? Array.Empty<RecipeIngredient>());
            }
            List<RecipeIngredient> price = BuildModeController.Totals(prices);
            if (wallet != null && !wallet.CostsWaived)
            {
                int After(string good) => wallet.Quantity(good) + refund.Where(r => r.itemType == good).Sum(r => r.quantity);
                if (price.Any(r => After(r.itemType) < r.quantity))
                {
                    return "Can't undo. " + ConstructionCostPolicy.FormatShortfall(After, price, wallet.PackCapacity);
                }
            }

            refunded.AddRange(refund);
            charged.AddRange(price);
            foreach (Piece p in back)
            {
                _build.TakeBack(p.Building);
            }
            foreach (Piece p in again)
            {
                PlaceableBuilding rebuilt = _build.PutBack(p.BuildingCopy);
                foreach (Piece older in _steps.SelectMany(s => s.Pieces).Where(o => o.Building == p.Building && o != p))
                {
                    older.Building = rebuilt;
                }
            }
            return null;
        }

        // "  ·  +15 Scrap"; nothing for a free building, or in Creative, where no goods move.
        private string Goods(string sign, List<RecipeIngredient> goods) =>
            goods.Count == 0 || _build.Wallet == null || _build.Wallet.CostsWaived ? "" : "  ·  " + sign + ConstructionCostPolicy.FormatCost(goods);

        // "Took back 5 Belts", "Put back Scavenger #4", "Put back 12 buildings".
        private static string Describe(List<Piece> step)
        {
            int golems = step.Count(p => p.GolemCopy != null);
            if (golems > 0 && step.Count > 1)
            {
                return "Took back " + FactoryLayout.Describe(golems, step.Count - golems);
            }
            if (golems > 0)
            {
                return (step[0].Built ? "Took back " : "Put back ") + GolemNames.Short(step[0].Golem);
            }
            var parts = new List<string>();
            foreach (IGrouping<bool, Piece> side in step.GroupBy(p => p.Built))
            {
                string[] names = side.Select(p => BuildMenuLabels.NameFor(p.Building.PrefabKey)).ToArray();
                string what = names.Length == 1 ? names[0]
                    : names.Length + " " + (names.Distinct().Count() == 1 ? Plural(names[0]) : "buildings");
                parts.Add((side.Key ? "took back " : "put back ") + what);
            }
            string text = string.Join(", ", parts);
            return char.ToUpperInvariant(text[0]) + text.Substring(1);
        }

        private static string Plural(string name) =>
            name.EndsWith("ch", StringComparison.Ordinal) ? name + "es"
            : name.EndsWith("y", StringComparison.Ordinal) ? name.Substring(0, name.Length - 1) + "ies"
            : name + "s";
    }
}
