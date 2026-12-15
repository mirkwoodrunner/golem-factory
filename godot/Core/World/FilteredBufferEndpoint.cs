using System.Collections.Generic;
using System.Linq;
using GolemFactory.Belts;
using GolemFactory.Economy;

namespace GolemFactory.World
{
    /// <summary>
    /// A depot tile that has been given a label: <b>this crate is for Iron Plate</b>, or for
    /// several goods (docs/inventory-screens-design.md §10).
    ///
    /// <para>
    /// One concept doing two jobs, and the second one is the valuable half. A filter restricts
    /// what may be pushed IN, which makes a depot a sorter. It also names what comes OUT --
    /// which is the thing that was actually broken: <see cref="StorageBufferEndpoint"/> has
    /// carried a <c>PreferredItemType</c> since it was written and NOTHING HAS EVER SET IT, so a
    /// golem hauling from a depot has always pulled whichever good the buffer happened to
    /// enumerate first. With a label, a player can run two lines off one stockpile.
    /// </para>
    ///
    /// <para>
    /// <b>Why a wrapper rather than a flag on <see cref="StorageBufferEndpoint"/>.</b> That class
    /// is published by depots, freight masts and every buffer the bootstrap authors, and its own
    /// comments are careful about why its typed and untyped <c>CanGive</c> answer differently.
    /// Putting a branch for a depot-only feature on all of those would spread that reasoning
    /// around; wrapping keeps it in one place and makes the filtered case its own testable
    /// object. Everything except the two typed questions delegates.
    /// </para>
    /// </summary>
    public sealed class FilteredBufferEndpoint : IItemEndpoint, IFilteredEndpoint
    {
        private readonly StorageBuffer _buffer;
        private readonly IReadOnlyList<string> _labels;

        public FilteredBufferEndpoint(StorageBuffer buffer, params string[] labels)
        {
            _buffer = buffer;
            _labels = DepotFilterOptions.Normalise(labels);
        }

        public StorageBuffer Buffer => _buffer;

        /// <summary>The goods this crate is labelled for, in tier order. Never empty on a published endpoint.</summary>
        public IReadOnlyList<string> AcceptedGoods => _labels;

        public string DisplayName => _buffer != null ? _buffer.BufferId : "depot";

        // A loop, not a closure: golems ask on every retry.
        private bool Accepts(string itemType)
        {
            for (int i = 0; i < _labels.Count; i++)
            {
                if (string.Equals(itemType, _labels[i], System.StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        // --- Take ---------------------------------------------------------------------------

        public bool TryTake(out ItemStack item)
        {
            item = default;
            string good = PeekAvailableType();
            if (good == null || !_buffer.TryWithdraw(good))
            {
                return false;
            }

            item = new ItemStack { ItemType = good };
            return true;
        }

        /// <summary>
        /// The first labelled good the crate holds, or null when it is empty of them all.
        /// Deliberately NOT "whatever else is in the shared stockpile": the whole point of
        /// labelling a crate is that what comes out of it is predictable, and an untyped take that
        /// reached past the label would make a filtered depot dispense a good the player
        /// specifically excluded.
        /// </summary>
        public string PeekAvailableType()
        {
            for (int i = 0; _buffer != null && i < _labels.Count; i++)
            {
                if (_buffer.GetQuantity(_labels[i]) > 0)
                {
                    return _labels[i];
                }
            }
            return null;
        }

        public bool TryTake(string itemType, int quantity, out int taken)
        {
            taken = 0;
            if (_buffer == null || quantity <= 0 || !Accepts(itemType))
            {
                return false;
            }

            int held = _buffer.GetQuantity(itemType);
            int wanted = quantity < held ? quantity : held;
            if (wanted <= 0)
            {
                return false;
            }

            // One clamped withdrawal, not a loop -- StorageBuffer.TryWithdraw is all-or-nothing,
            // and clamping first is what turns that into the partial take the contract promises.
            if (!_buffer.TryWithdraw(itemType, wanted))
            {
                return false;
            }

            taken = wanted;
            return true;
        }

        // --- Give ---------------------------------------------------------------------------

        /// <summary>
        /// "Could this crate accept ANYTHING at all?" -- and for a labelled crate the honest
        /// answer is "only if there is room for one of its own goods".
        ///
        /// <para>
        /// THIS DIVERGES FROM <see cref="StorageBufferEndpoint.CanGive()"/> ON PURPOSE, and the
        /// divergence is not a §10 deadlock. That rule -- a full Slag slot must never block Iron
        /// Plate -- is about one type blocking a DIFFERENT type, and this is false only once every
        /// labelled good is full. Answering false then is what lets <c>PushStockInto</c>'s
        /// early-out skip a full labelled crate in one question instead of walking every type in
        /// the golem's hold to be told no each time, exactly as it already does for a full belt.
        /// </para>
        /// </summary>
        public bool CanGive()
        {
            for (int i = 0; _buffer != null && i < _labels.Count; i++)
            {
                if (_buffer.RoomFor(_labels[i]) > 0)
                {
                    return true;
                }
            }
            return false;
        }

        public bool CanGive(string itemType) =>
            _buffer != null && Accepts(itemType) && _buffer.RoomFor(itemType) > 0;

        public bool TryGive(ItemStack item)
        {
            if (_buffer == null || !Accepts(item.ItemType))
            {
                return false;
            }

            // Deposit returns what it accepted, so a full slot refuses the unit rather than
            // swallowing it -- the no-item-loss invariant, unchanged from the unfiltered case.
            return _buffer.Deposit(item.ItemType, 1) > 0;
        }
    }
}
