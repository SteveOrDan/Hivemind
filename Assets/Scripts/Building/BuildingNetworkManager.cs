using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Building
{
    public class BuildingNetworkManager : NetworkBehaviour
    {
        public static BuildingNetworkManager Instance { get; private set; }
        
        /// Map of player ID to building state with pending additions and deletions
        private readonly Dictionary<ulong, BuilderState> _builderStates = new();
        
        private class BuilderState
        {
            public ulong TargetPlayerId;
            public readonly HashSet<Vector3Int> PendingCells = new();
            public readonly HashSet<Vector3Int> PendingDeletions = new();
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

        public void EnterBuildMode()
        {
            if (IsSpawned) EnterBuildModeServerRpc();
        }

        public void ExitBuildMode()
        {
            // if (IsSpawned) ExitBuildModeServerRpc();
        }
        
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void EnterBuildModeServerRpc(RpcParams rpcParams = default)
        {
            if (!BuildingSystemNetworked.Instance.IsInitialized) return;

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
            BuildingSystemNetworked.Instance.OnNetworkBuildModeEntered(builderId, snapshotJson);
        }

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
            public List<CellEntry> pendingCells = new();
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
                foreach (var cell in kvp.Value.PendingCells)
                    entry.pendingCells.Add(new CellEntry { x = cell.x, y = cell.y, z = cell.z });
                foreach (var cell in kvp.Value.PendingDeletions)
                    entry.deletionCells.Add(new CellEntry { x = cell.x, y = cell.y, z = cell.z });
                snapshot.builders.Add(entry);
            }
            return JsonUtility.ToJson(snapshot);
        }

        public static BuildModeSnapshot DeserializeSnapshot(string json)
        {
            return JsonUtility.FromJson<BuildModeSnapshot>(json);
        }

        #endregion
    }
}