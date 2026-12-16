using System;
using System.Collections.Generic;
using System.Linq;
using GolemFactory.Compat;
using GolemFactory.Economy;
using GolemFactory.World;

namespace GolemFactory.Buildings
{
    /// <summary>
    /// A depot: a crate on its cell, so a routed chain has somewhere to end. Ported from Unity's
    /// sibling component (G2b).
    ///
    /// <para>
    /// <b>A depot holds its own goods</b> (docs/crates-design.md §4.1). With no authored
    /// <c>bufferId</c> it publishes its own crate, <c>Crate(x,y)</c>, which golems on its
    /// neighbouring tiles reach and nothing else does. An explicit id publishes that shared buffer
    /// instead: a Post crate (§10), or a test keeping the old one-stockpile behaviour.
    /// </para>
    ///
    /// <para>
    /// <b>A labelled depot publishes a different endpoint.</b> With no label it publishes
    /// the plain <see cref="StorageBufferEndpoint"/>; with any, a
    /// <see cref="FilteredBufferEndpoint"/> over the same crate that accepts and dispenses only
    /// those goods. Changing the label re-publishes on the same cell.
    /// </para>
    /// </summary>
    public sealed class PlaceableDepot : IBuildingPart, ICrate
    {
        private string bufferId = "";

        // Empty means this depot accepts and dispenses anything. Goods here make it a sorter: it
        // takes only those, and hands out only those.
        private IReadOnlyList<string> _labels = Array.Empty<string>();

        private SpatialEndpointRegistry _endpoints;
        private StorageBufferRegistry _buffers;
        private Vector2Int _registeredCell;
        private bool _isRegistered;
        private string _ownCrateId; // made once, at placement: every crate on screen reads Buffer each frame

        /// <summary>The authored id: empty for a depot with its own crate.</summary>
        public string BufferId => bufferId;

        /// <summary>The id of the crate a cell's own: <c>Crate(3,-2)</c>, the shape <c>Mast(x,y)</c> has.</summary>
        public static string CrateIdFor(Vector2Int cell) => "Crate(" + cell.x + "," + cell.y + ")";

        public bool OwnsBuffer => string.IsNullOrEmpty(bufferId);

        public string CrateId => !_isRegistered ? null : OwnsBuffer ? _ownCrateId : bufferId;

        // Read, never created: a demolished depot's crate is removed from the registry, and a
        // reader must not bring it back. Placement creates it (PublishEndpoint).
        public StorageBuffer Buffer => _buffers != null && _buffers.TryGetBuffer(CrateId, out StorageBuffer b) ? b : null;

        public bool CanLabel => true;

        public IReadOnlyList<string> Labels => _labels;

        /// <summary>Authoring setter (Unity set these in the Inspector).</summary>
        public void Configure(string buffer, string filter = "")
        {
            bufferId = buffer ?? "";
            _labels = DepotFilterOptions.Normalise(new[] { filter });
        }

        public IBuildingPart CloneForInstance() =>
            new PlaceableDepot { bufferId = bufferId, _labels = _labels };

        /// <summary>
        /// Registers this depot's crate on <paramref name="cell"/>. Called by build mode when
        /// the depot is placed.
        /// </summary>
        public bool RegisterAsSpatialEndpoint(
            SpatialEndpointRegistry endpoints, StorageBufferRegistry buffers, Vector2Int cell)
        {
            if (endpoints == null || buffers == null)
            {
                return false;
            }

            _endpoints = endpoints;
            _buffers = buffers;
            _registeredCell = cell;
            _ownCrateId = CrateIdFor(cell);
            _isRegistered = true;
            PublishEndpoint();
            return true;
        }

        /// <summary>Labels the depot for these goods (none clears it) and re-publishes its endpoint.</summary>
        public void SetLabels(params string[] goods)
        {
            _labels = DepotFilterOptions.Normalise(goods);
            PublishEndpoint();
        }

        private void PublishEndpoint()
        {
            if (!_isRegistered || _endpoints == null)
            {
                return;
            }

            StorageBuffer buffer = _buffers.GetOrCreate(CrateId);
            IItemEndpoint endpoint = _labels.Count == 0
                ? (IItemEndpoint)new StorageBufferEndpoint(buffer)
                : new FilteredBufferEndpoint(buffer, _labels.ToArray());
            _endpoints.Register(_registeredCell, endpoint);
        }
    }
}
