namespace DeltaMapper.Planning;

/// <summary>Finds the nodes of a directed graph that lie on a cycle, in one strongly-connected pass.</summary>
internal static class CycleFinder
{
    /// <summary>The nodes in a component of two or more nodes, or with an edge to themselves.</summary>
    /// <remarks>Every edge target must be a key of <paramref name="edges"/>.</remarks>
    internal static HashSet<TNode> NodesOnCycles<TNode>(IReadOnlyDictionary<TNode, List<TNode>> edges)
        where TNode : notnull
        => new Search<TNode>(edges).Run();

    /// <summary>An iterative form of Tarjan's algorithm, so a long chain of maps cannot overflow the stack.</summary>
    private sealed class Search<TNode>(IReadOnlyDictionary<TNode, List<TNode>> edges) where TNode : notnull
    {
        private readonly Dictionary<TNode, int> _order = [];
        private readonly Dictionary<TNode, int> _lowestReachable = [];
        private readonly Stack<TNode> _component = new();
        private readonly HashSet<TNode> _onComponentStack = [];
        private readonly Stack<(TNode Node, int NextEdge)> _path = new();
        private readonly HashSet<TNode> _onCycles = [];

        internal HashSet<TNode> Run()
        {
            foreach (var node in edges.Keys.Where(node => !_order.ContainsKey(node)))
                Walk(node);
            return _onCycles;
        }

        private void Walk(TNode start)
        {
            Enter(start);
            while (_path.Count > 0)
            {
                var (node, nextEdge) = _path.Pop();
                if (nextEdge < edges[node].Count)
                    Follow(node, nextEdge);
                else
                    Leave(node);
            }
        }

        private void Enter(TNode node)
        {
            var order = _order.Count;
            _order[node] = order;
            _lowestReachable[node] = order;
            _component.Push(node);
            _onComponentStack.Add(node);
            _path.Push((node, 0));
        }

        private void Follow(TNode node, int edgeIndex)
        {
            _path.Push((node, edgeIndex + 1));
            var target = edges[node][edgeIndex];
            if (!_order.ContainsKey(target))
                Enter(target);
            else if (_onComponentStack.Contains(target))
                _lowestReachable[node] = Math.Min(_lowestReachable[node], _order[target]);
        }

        private void Leave(TNode node)
        {
            if (_lowestReachable[node] == _order[node])
                CloseComponent(node);
            if (_path.Count > 0)
            {
                var parent = _path.Peek().Node;
                _lowestReachable[parent] = Math.Min(_lowestReachable[parent], _lowestReachable[node]);
            }
        }

        private void CloseComponent(TNode root)
        {
            List<TNode> members = [];
            TNode member;
            do
            {
                member = _component.Pop();
                _onComponentStack.Remove(member);
                members.Add(member);
            }
            while (!EqualityComparer<TNode>.Default.Equals(member, root));

            if (members.Count > 1 || edges[root].Contains(root))
                _onCycles.UnionWith(members);
        }
    }
}
