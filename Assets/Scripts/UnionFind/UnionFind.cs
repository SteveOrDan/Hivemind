using System;
using System.Collections.Generic;
using UnityEngine;

namespace Building
{
    /// <summary>
    /// Tracks connected components of the confirmed hive.
    ///
    /// Union by rank prevents tall trees. Path compression in Find flattens
    /// them over time. Together: O(a(n)) per operation — effectively O(1).
    ///
    /// a(n) is the inverse Ackermann function. For any hive size that could
    /// exist in a game, a(n) <= 4.
    ///
    /// Rebuilt from scratch only after confirmed deletions (rare, O(n) is fine).
    /// </summary>
    public class UnionFind
    {
        private readonly Dictionary<Vector3Int, Vector3Int> _parent = new();
        private readonly Dictionary<Vector3Int, int> _rank = new();

        public void Add(Vector3Int cell)
        {
            if (_parent.ContainsKey(cell)) return;
            _parent[cell] = cell;
            _rank[cell] = 0;
        }

        public Vector3Int Find(Vector3Int cell)
        {
            if (!_parent.ContainsKey(cell)) return cell;
            if (_parent[cell] != cell)
                _parent[cell] = Find(_parent[cell]); // path compression
            return _parent[cell];
        }

        public void Union(Vector3Int a, Vector3Int b)
        {
            if (!_parent.ContainsKey(a) || !_parent.ContainsKey(b)) return;

            Vector3Int rootA = Find(a);
            Vector3Int rootB = Find(b);
            if (rootA == rootB) return;

            if (_rank[rootA] < _rank[rootB])
                (rootA, rootB) = (rootB, rootA);

            _parent[rootB] = rootA;
            if (_rank[rootA] == _rank[rootB])
                _rank[rootA]++;
        }

        /// <summary>
        /// Full rebuild from a cell set. O(n) — only called after deletions are confirmed.
        /// </summary>
        public void Rebuild(HashSet<Vector3Int> cells, Func<Vector3Int, IEnumerable<Vector3Int>> getNeighbours)
        {
            _parent.Clear();
            _rank.Clear();
            foreach (Vector3Int cell in cells)
                Add(cell);
            foreach (Vector3Int cell in cells)
            foreach (Vector3Int n in getNeighbours(cell))
                if (cells.Contains(n))
                    Union(cell, n);
        }
    }
}