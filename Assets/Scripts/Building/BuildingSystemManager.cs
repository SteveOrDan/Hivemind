using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

namespace Building
{
    public enum PlayerNumTag
    {
        P1,
        P2,
        P3,
        P4
    }
    
    /// <summary>
    /// <para><b>Preview</b>: Pending cells to be added on confirmation</para>
    /// <para><b>Deletion</b>: Pending cells to be deleted on confirmation</para>
    /// <para><b>Available</b>: Cells from where a player can start building (cells adjacent to the borers)</para>
    /// <para><b>Paint frontier</b>: Cells that can be built, based on pending additions (empty with no additions)</para>
    /// </summary>
    public class BuildingSystemManager : NetworkBehaviour
    {
        public static BuildingSystemManager Instance { get; private set; }
        [HideInInspector] public UnityEvent onHiveChanged = new();
        
        /// The player ID I am building for. Set when starting the painting based on _playerIdToAvailableCells
        public ulong currentTargetId;

        private bool IsInitialized { get; set; }

        // Can change if:
        //  - Service is initialized 
        //  - Player is not alone in the game (Herobrine not included)
        //  - The player has no pending changes (additions nor deletions)
        public bool CanChangeTarget => 
            IsInitialized && HiveRegistry.GetAllPlayerIds().Count > 1 && 
            _builderStates.TryGetValue(NetworkManager.Singleton.LocalClientId, out var builderState) &&
            builderState.PendingAdditions.Count == 0 && builderState.PendingDeletions.Count == 0;
        
        // --- References ----------------------------------------------------------------------------------------------
        
        [Header("References")]
        [SerializeField] private Grid grid;
        [SerializeField] private RuleTile hexRuleTile;
        [Tooltip("Tilemaps whose cells can never be deleted. Assign in the Inspector.")]
        [SerializeField] private List<Tilemap> lockedTilemaps = new();
        
        // --- Hive state ----------------------------------------------------------------------------------------------
        
        /// The whole hive (visible)
        private readonly HashSet<Vector3Int> _occupiedCells = new();
        /// Non deletable cells
        private readonly HashSet<Vector3Int> _lockedCells = new();
        /// The available cells when player has pending additions (Updated on new cell painted)
        private readonly HashSet<Vector3Int> _paintFrontier = new();
        /// The available cells of a player dependent on all players' additions / deletions
        private readonly HashSet<Vector3Int> _availableFrontier = new();
        
        /// Cell's position -> Cell's tilemap
        private readonly Dictionary<Vector3Int, Tilemap> _cellToTilemap = new();
        
        /// Map of player ID to building state with pending additions and deletions
        private readonly Dictionary<ulong, BuilderState> _builderStates = new();
        
        /// Map from player ID to list of starting points for construction.
        /// Updated only when committing changes, not when adding / removing pending cells
        private readonly Dictionary<ulong, HashSet<Vector3Int>> _playerIdToAvailableCells = new();
        
        private class BuilderState
        {
            public ulong TargetPlayerId;
            public HashSet<Vector3Int> PendingAdditions = new();
            public HashSet<Vector3Int> PendingDeletions = new();
        }
        
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            if (Keyboard.current.aKey.wasPressedThisFrame)
            {
                foreach (var playerIdToAvailableCell in _playerIdToAvailableCells)
                {
                    Debug.Log("=================================================");
                    Debug.Log($"Available cells of {playerIdToAvailableCell.Key}");
                    foreach (var cell in playerIdToAvailableCell.Value)
                    {
                        Debug.Log($"{cell.x}, {cell.y}, {cell.z}");
                    }
                }
            }
            if (Keyboard.current.oKey.wasPressedThisFrame)
            {
                Debug.Log("=================================================");
                Debug.Log($"Occupied cells of {NetworkManager.Singleton.LocalClientId}");
                foreach (var occupiedCell in _occupiedCells)
                {
                    Debug.Log($"{occupiedCell.x}, {occupiedCell.y}, {occupiedCell.z}");
                }
            }
        }

        public void EnterBuildMode()
        {
            if (IsSpawned) EnterBuildModeServerRpc();
        }

        public void ExitBuildMode()
        {
            // if (IsSpawned) ExitBuildModeServerRpc();
        }

        private void TryPaintCell(Vector3Int cell)
        {
            TryPaintCellServerRpc(cell);
        }
        
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void EnterBuildModeServerRpc(RpcParams rpcParams = default)
        {
            if (!IsInitialized) return;

            ulong builderId = rpcParams.Receive.SenderClientId;

            // Ensure builder has a state and a default target (own player)
            if (!_builderStates.ContainsKey(builderId))
            {
                _builderStates[builderId] = new BuilderState
                {
                    TargetPlayerId = builderId
                };
            }

            // Serialize current pending snapshot so the entering builder is up to date
            string snapshot = SerializeBuildModeSnapshot();
            EnterBuildModeClientRpc(builderId, snapshot);
        }
        
        [Rpc(SendTo.ClientsAndHost)]
        private void EnterBuildModeClientRpc(ulong builderId, string snapshotJson)
        {
            ulong localId = NetworkManager.Singleton.LocalClientId;

            // Apply snapshot only for the local player entering build mode
            if (builderId == localId)
            {
                Debug.Log("Showing available cells");
                currentTargetId = localId;
                ApplyBuildModeSnapshot(snapshotJson);
                ShowAvailableCells();
            }
            
            // Notify other players to update their _builderStates dictionary
            if (!_builderStates.ContainsKey(builderId))
            {
                _builderStates[builderId] = new BuilderState
                {
                    TargetPlayerId = builderId
                };
            }
        }
        
        // Sends the server the position of the cell the client is trying to build
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void TryPaintCellServerRpc(Vector3Int cell, RpcParams rpcParams = default)
        {
            // Check if cell can be painted and notify everyone (builder included)
            foreach (var builderState in _builderStates.Values)
            {
                if (builderState.PendingAdditions.Contains(cell))
                {
                    return;
                }
            }

            ulong builderId = rpcParams.Receive.SenderClientId;
            
            // Update data on server
            _builderStates[builderId].PendingAdditions.Add(cell);
            
            // The cell can be built -> notify
            PaintCellClientRpc(cell, builderId);
        }

        // Sends to the client who tried 
        [Rpc(SendTo.ClientsAndHost)]
        private void PaintCellClientRpc(Vector3Int cell, ulong builderPlayerId)
        {
            if (!BuildingInputManager.Instance.IsBuildMode) return;
            
            ulong localId = NetworkManager.Singleton.LocalClientId;
            
            // Add it to the builder's preview tilemap
            HiveRegistry.TryGet(builderPlayerId, out var builderEntry);

            builderEntry.PlayerHive.previewTilemap.SetTile(cell, hexRuleTile);
            _builderStates[builderPlayerId].PendingAdditions.Add(cell);

            if (builderPlayerId == localId)
            {
                // The builder is getting feedback for a cell he was trying to build
                if (_paintFrontier.Count == 0)
                {
                    builderEntry.PlayerHive.availableTilemap.ClearAllTiles();
                }
                
                // Recompute painting frontier
                _paintFrontier.Remove(cell);
                builderEntry.PlayerHive.availableTilemap.SetTile(cell, null);
                
                foreach (Vector3Int neighbour in HexGrid.GetNeighbours(cell))
                {
                    bool canBeAdded = true;
                    
                    // Check all pending additions for all players
                    foreach (var builderState in _builderStates.Values)
                    {
                        if (builderState.PendingAdditions.Contains(neighbour))
                        {
                            canBeAdded = false;
                            break;
                        }
                    }
                    
                    if (!canBeAdded) continue;
                    
                    // Check for occupied cells
                    if (!_occupiedCells.Contains(neighbour))
                    {
                        _paintFrontier.Add(neighbour);
                        builderEntry.PlayerHive.availableTilemap.SetTile(neighbour, hexRuleTile);
                    }
                }
            }
            else
            {
                // Someone else has built a cell
                // Update paint frontier and available tilemap if needed
                if (_paintFrontier.Contains(cell) || _playerIdToAvailableCells[currentTargetId].Contains(cell))
                {
                    _paintFrontier.Remove(cell);
                    
                    HiveRegistry.TryGet(localId, out var entry);
                    
                    entry.PlayerHive.availableTilemap.SetTile(cell, null);
                }
            }
        }

        // Called once by HiveLoader.BuildHives() when all hives are ready at session start
        public void OnHivesLoaded()
        {
            foreach (ulong playerId in HiveRegistry.GetAllPlayerIds())
                RegisterPlayerHive(playerId);

            ComputeAllAvailableCells();
            
            IsInitialized = true;
            onHiveChanged?.Invoke();
        }

        // Called when a new player joins mid-session and their hive is built
        public void OnPlayerHiveAdded(ulong playerId)
        {
            RegisterPlayerHive(playerId);

            ComputeAllAvailableCells();
            
            onHiveChanged?.Invoke();

            Debug.Log($"[BuildingSystem] Hive added for player {playerId}.");
        }

        /// Set up building system's variables by accessing HiveRegistry
        private void RegisterPlayerHive(ulong playerId)
        {
            if (!HiveRegistry.TryGet(playerId, out var entry))
            {
                Debug.LogError($"[BuildingSystem] RegisterPlayerHive called for unregistered player {playerId}.");
                return;
            }

            PlayerHive playerHive = entry.PlayerHive;

            foreach (Tilemap tm in playerHive.roomsParent.GetComponentsInChildren<Tilemap>())
            {
                tm.CompressBounds();

                foreach (Vector3Int cell in tm.cellBounds.allPositionsWithin)
                {
                    if (!tm.HasTile(cell)) continue;
                    _occupiedCells.Add(cell);
                    _cellToTilemap[cell] = tm;
                }
            }

            foreach (Tilemap tm in lockedTilemaps)
            {
                if (!HiveRegistry.TryGetOwner(tm, out ulong owner) || owner != playerId) continue;
                foreach (Vector3Int cell in tm.cellBounds.allPositionsWithin)
                    if (tm.HasTile(cell)) _lockedCells.Add(cell);
            }

            playerHive.SetPlayerNumTag(entry.PlayerNumTag);
        }
        
        private void ComputeAllAvailableCells()
        {
            foreach (ulong playerId in HiveRegistry.GetAllPlayerIds())
            {
                var availableForPlayer = new HashSet<Vector3Int>();
                foreach (Vector3Int cell in _occupiedCells)
                {
                    if (_cellToTilemap.TryGetValue(cell, out var ownerTm) &&
                        HiveRegistry.TryGetOwner(ownerTm, out ulong cellOwner) &&
                        cellOwner != playerId) continue;

                    foreach (Vector3Int n in HexGrid.GetNeighbours(cell))
                        if (!_occupiedCells.Contains(n))
                            availableForPlayer.Add(n);
                }

                _playerIdToAvailableCells[playerId] = availableForPlayer;
            }
        }
        
        /// <summary>
        /// <para>Shows the available cells for the current build target by setting the corresponding tiles in the
        /// available tilemap.</para>
        /// <para>Excludes cells that are in any pending additions list</para>
        /// </summary>
        public void ShowAvailableCells()
        {
            if (!HiveRegistry.TryGet(NetworkManager.Singleton.LocalClientId, out var entry)) return;
            entry.PlayerHive.availableTilemap.ClearAllTiles();
 
            if (!_playerIdToAvailableCells.TryGetValue(currentTargetId, out var cells)) return;
 
            Tilemap availableTilemap = entry.PlayerHive.availableTilemap;

            HashSet<Vector3Int> allPendingAdditions = new HashSet<Vector3Int>();
            foreach (var state in _builderStates.Values)
            {
                allPendingAdditions.UnionWith(state.PendingAdditions);
            }
            
            foreach (Vector3Int cell in cells)
            {
                if (!allPendingAdditions.Contains(cell))
                {
                    availableTilemap.SetTile(cell, hexRuleTile);
                }
            }
        }
        
        private void ApplyBuildModeSnapshot(string snapshotJson)
        {
            // Deserialize snapshot
            var snapshot = DeserializeSnapshot(snapshotJson);
            if (snapshot == null) return;

            // Update _builderStates and set tilemaps for additions and deletions
            foreach (var builder in snapshot.builders)
            {
                ulong builderId = ulong.Parse(builder.builderId);
                
                if (!HiveRegistry.TryGet(builderId, out var builderEntry)) continue;

                HashSet<Vector3Int> pendingCells = new HashSet<Vector3Int>();
                HashSet<Vector3Int> pendingDeletions = new HashSet<Vector3Int>();
                
                foreach (var cellEntry in builder.additionCells)
                {
                    Vector3Int newCell = new Vector3Int(cellEntry.x, cellEntry.y, cellEntry.z);
                    
                    pendingCells.Add(newCell);
                    builderEntry.PlayerHive.previewTilemap.SetTile(newCell, hexRuleTile);
                }

                foreach (var cellEntry in builder.deletionCells)
                {
                    Vector3Int newCell = new Vector3Int(cellEntry.x, cellEntry.y, cellEntry.z);
                    
                    pendingDeletions.Add(newCell);
                    builderEntry.PlayerHive.deletionTilemap.SetTile(newCell, hexRuleTile);
                }
                
                _builderStates[builderId] = new BuilderState
                {
                    TargetPlayerId = builderId,
                    PendingAdditions = pendingCells,
                    PendingDeletions = pendingDeletions
                };
            }
            
            ShowAvailableCells();
        }
        
        public void HandlePaintInput(Vector3Int hoveredCell)
        {
            ulong localId = NetworkManager.Singleton.LocalClientId;
            
            // LMB on a deletion mark -> unmark it
            // TODO: Implement proper check
            bool isCellInMyDeletions = false;
            if (isCellInMyDeletions)
            {
                // BuildingNetworkManager.Instance.TryUnmarkDeletion(_hoveredCell);
                // return;
            }

            // LMB on an available cell -> paint
            bool isAvailable = _builderStates[localId].PendingAdditions.Count == 0 ? 
                _playerIdToAvailableCells[currentTargetId].Contains(hoveredCell) :
                _paintFrontier.Contains(hoveredCell);
            if (isAvailable)
            {
                TryPaintCell(hoveredCell);
            }
        }

        public void HandleDeleteInput(Vector3Int hoveredCell)
        {
            ulong localId = NetworkManager.Singleton.LocalClientId;

            // We can only delete confirmed cells (if not locked) or own pending additions
            bool canTryDelete =
                !_lockedCells.Contains(hoveredCell) &&
                (_occupiedCells.Contains(hoveredCell) || _builderStates[localId].PendingAdditions.Contains(hoveredCell));

            if (canTryDelete)
            {
                TryDeleteCellServerRpc(hoveredCell);
            }
        }
        
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void TryDeleteCellServerRpc(Vector3Int cell, RpcParams rpcParams = default)
        {
            // Check if someone else has that cell already marked for deletion
            foreach (var builderState in _builderStates.Values)
            {
                if (builderState.PendingDeletions.Contains(cell))
                {
                    // Return silently, no changes applied
                    return;
                }
            }

            if (!IsHiveConnectedWithout(cell))
            {
                // Return silently, no changes applied
                return;
            }

            ulong builderId = rpcParams.Receive.SenderClientId;
            
            // The cell can be deleted -> notify
            if (_builderStates[builderId].PendingAdditions.Contains(cell))
            {
                RemovePendingAdditionClientRpc(cell, builderId);
            }
            else
            {
                MarkPendingDeletionClientRpc(cell, builderId);
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void RemovePendingAdditionClientRpc(Vector3Int cell, ulong builderPlayerId)
        {
            if (!BuildingInputManager.Instance.IsBuildMode) return;
            
            ulong localId = NetworkManager.Singleton.LocalClientId;
            
            _builderStates[builderPlayerId].PendingAdditions.Remove(cell);
            
            if (!HiveRegistry.TryGet(builderPlayerId, out var builderEntry))
            {
                Debug.LogWarning("[BuildingSystemManager] Builder ID was not found in Registry.");
                return;
            }
            
            builderEntry.PlayerHive.previewTilemap.SetTile(cell, null);

            if (builderPlayerId == localId)
            {
                // The builder is getting feedback for a cell he was trying to remove from additions
                if (_builderStates[builderPlayerId].PendingAdditions.Count == 0)
                {
                    ShowAvailableCells();
                }
                else
                {
                    
                }
                
                _paintFrontier.Add(cell);
                builderEntry.PlayerHive.availableTilemap.SetTile(cell, hexRuleTile);
            }
            else
            {
                // Someone removed a cell from additions
                // Recompute available tilemap / paint frontier
                bool foundAddition = false;
                bool foundOccupied = false;
                
                foreach (var neighbour in HexGrid.GetNeighbours(cell))
                {
                    if (!foundAddition && _builderStates[localId].PendingAdditions.Contains(neighbour))
                    {
                        foundAddition = true;
                    }

                    if (!foundOccupied && _occupiedCells.Contains(neighbour))
                    {
                        foundOccupied = true;
                    }
                }

                if (foundAddition)
                {
                    if (foundOccupied)
                    {
                        // mark as paint frontier and add to available map
                    }
                    else
                    {
                        // mark as paint frontier
                    }
                }
                else
                {
                    if (foundOccupied)
                    {
                        // if pendingAdditions.Count == 0 -> add to available map and visualize
                        // else add to available map but don't visualize
                    }
                    else
                    {
                        // Never going to happen
                    }
                }
            }
        }
        
        [Rpc(SendTo.ClientsAndHost)]
        private void MarkPendingDeletionClientRpc(Vector3Int cell, ulong builderPlayerId)
        {
            if (!BuildingInputManager.Instance.IsBuildMode) return;
            
            ulong localId = NetworkManager.Singleton.LocalClientId;
            
            _builderStates[builderPlayerId].PendingDeletions.Add(cell);
            
            if (!HiveRegistry.TryGet(builderPlayerId, out var builderEntry))
            {
                Debug.LogWarning("[BuildingSystemManager] Builder ID was not found in Registry.");
                return;
            }
            
            builderEntry.PlayerHive.deletionTilemap.SetTile(cell, hexRuleTile);

            if (builderPlayerId == localId)
            {
                // The builder is getting feedback for a cell he was trying to mark as deletion
                
            }
            else
            {
                // Someone marked a cell for deletion
                
            }
        }

        #region Connectivity Checks
        
        private bool IsHiveConnectedWithout(Vector3Int cellToRemove)
        {
            // Check merged hive connectivity
            if (!IsConnectedWithout(cellToRemove, BuildDomain(null)))
                return false;

            // Check individual hive connectivity for every player whose cells are neighbors of the candidate
            foreach (Vector3Int neighbor in HexGrid.GetNeighbours(cellToRemove))
            {
                if (!_cellToTilemap.TryGetValue(neighbor, out Tilemap tm)) continue;
                if (!HiveRegistry.TryGetOwner(tm, out ulong ownerId)) continue;

                if (!IsConnectedWithout(cellToRemove, BuildDomain(ownerId)))
                    return false;
            }

            return true;
        }
        
        /// <summary>
        /// Builds the domain of cells to consider for connectivity checks.
        /// </summary>
        /// <param name="ownerId">ID of the player owning the hive domain. If null, considers the whole merged hive</param>
        /// <returns>The hive domain</returns>
        private HashSet<Vector3Int> BuildDomain(ulong? ownerId)
        {
            var allPendingDeletions = new HashSet<Vector3Int>();
            foreach (var state in _builderStates.Values)
                allPendingDeletions.UnionWith(state.PendingDeletions);

            var domain = new HashSet<Vector3Int>();

            // Add confirmed cells in scope
            foreach (var (cell, tilemap) in _cellToTilemap)
            {
                if (ownerId.HasValue)
                {
                    if (!HiveRegistry.TryGetOwner(tilemap, out ulong owner)) continue;
                    if (owner != ownerId.Value) continue;
                }

                // Exclude pending deletions from domain
                if (!allPendingDeletions.Contains(cell))
                    domain.Add(cell);
            }
            
            // Add all builders' pending additions targeting the scope
            foreach (var state in _builderStates.Values)
            {
                if (ownerId.HasValue && state.TargetPlayerId != ownerId.Value) continue;
                foreach (Vector3Int cell in state.PendingAdditions)
                {
                    if (!allPendingDeletions.Contains(cell))
                        domain.Add(cell);
                }
            }

            return domain;
        }
        
        /// <summary>
        /// BFS in a domain. Early stop if all targets are reached.
        /// </summary>
        /// <param name="cellToRemove">Cell to be removed that might affect connectivity</param>
        /// <param name="domain">Domain to check connectivity</param>
        /// <returns>If the domain is still connected after removing cellToRemove</returns>
        private bool IsConnectedWithout(Vector3Int cellToRemove, HashSet<Vector3Int> domain)
        {
            var targets = HexGrid.GetNeighbours(cellToRemove)
                .Where(domain.Contains)
                .ToList();

            if (targets.Count <= 1) return true;

            var remaining = new HashSet<Vector3Int>(targets);
            var visited = new HashSet<Vector3Int> { targets[0] };
            var queue = new Queue<Vector3Int>();
            queue.Enqueue(targets[0]);
            remaining.Remove(targets[0]);

            while (queue.Count > 0)
            {
                Vector3Int cur = queue.Dequeue();
                foreach (Vector3Int n in HexGrid.GetNeighbours(cur))
                {
                    if (n == cellToRemove) continue;
                    if (!domain.Contains(n)) continue;
                    remaining.Remove(n);
                    if (remaining.Count == 0) return true;
                    if (visited.Add(n)) queue.Enqueue(n);
                }
            }

            return false;
        }
        
        #endregion
        
        #region Build state JSON serialization

        [Serializable]
        public class BuildModeSnapshot
        {
            public List<BuilderEntry> builders = new();
        }

        [Serializable]
        public class BuilderEntry
        {
            public string builderId;
            public string targetId;
            public List<CellEntry> additionCells = new();
            public List<CellEntry> deletionCells = new();
        }

        [Serializable]
        public class CellEntry
        {
            public int x, y, z;
        }

        private string SerializeBuildModeSnapshot()
        {
            var snapshot = new BuildModeSnapshot();
            foreach (var kvp in _builderStates)
            {
                var entry = new BuilderEntry
                {
                    builderId = kvp.Key.ToString(),
                    targetId = kvp.Value.TargetPlayerId.ToString()
                };
                foreach (var cell in kvp.Value.PendingAdditions)
                    entry.additionCells.Add(new CellEntry { x = cell.x, y = cell.y, z = cell.z });
                foreach (var cell in kvp.Value.PendingDeletions)
                    entry.deletionCells.Add(new CellEntry { x = cell.x, y = cell.y, z = cell.z });
                snapshot.builders.Add(entry);
            }
            return JsonUtility.ToJson(snapshot);
        }

        private BuildModeSnapshot DeserializeSnapshot(string json)
        {
            return JsonUtility.FromJson<BuildModeSnapshot>(json);
        }

        #endregion
    }
}