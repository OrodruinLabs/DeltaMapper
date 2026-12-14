using System.Globalization;
using System.Text;

namespace DeltaMapper.Diff;

/// <summary>The path of a value in a diff as one segment on a chain; <see cref="ToString"/> builds it.</summary>
internal readonly struct DiffPath
{
    private readonly Node? _parent;
    private readonly string _member;
    private readonly object? _entry;

    private DiffPath(Node? parent, string member, object? entry)
    {
        _parent = parent;
        _member = member;
        _entry = entry;
    }

    /// <summary>Gets the path of a member of the object at the parent; the parent is null for the root.</summary>
    internal static DiffPath Member(Node? parent, string name) => new(parent, name, null);

    /// <summary>Gets the path of an entry of the collection at the parent, by position or by key.</summary>
    internal static DiffPath Entry(Node parent, object entry) => new(parent, string.Empty, entry);

    /// <summary>Gets the path of an array element at the parent, with its own copy of the indices.</summary>
    internal static DiffPath Element(Node parent, int[] indices)
        => Entry(parent, new IndexTuple((int[])indices.Clone()));

    /// <summary>Gets the first member name of the path: the branch of the root it lies in.</summary>
    internal string RootMember
    {
        get
        {
            var segment = this;
            while (segment._parent is not null)
                segment = segment._parent.Path;
            return segment._member;
        }
    }

    /// <summary>Makes this path the parent of the paths below it; it allocates, so a value does it once.</summary>
    internal Node AsParent() => new(this);

    /// <summary>Renders the path as <c>Member.Member[entry]</c>, with entries in the invariant culture.</summary>
    public override string ToString()
    {
        if (_parent is null)
            return _member;

        var segments = new DiffPath[Depth];
        var position = segments.Length - 1;
        segments[position] = this;
        for (var parent = _parent; parent is not null; parent = parent.Path._parent)
            segments[--position] = parent.Path;

        var text = new StringBuilder();
        foreach (var each in segments)
            each.AppendTo(text);
        return text.ToString();
    }

    /// <summary>Gets the number of segments on the chain, this one included.</summary>
    private int Depth
    {
        get
        {
            var depth = 1;
            for (var parent = _parent; parent is not null; parent = parent.Path._parent)
                depth++;
            return depth;
        }
    }

    /// <summary>Appends this segment: <c>[entry]</c> for an entry, else the member name, dotted unless root.</summary>
    private void AppendTo(StringBuilder text)
    {
        if (_entry is not null)
        {
            text.Append(CultureInfo.InvariantCulture, $"[{_entry}]");
            return;
        }

        if (_parent is not null)
            text.Append('.');
        text.Append(_member);
    }

    /// <summary>A path held as the parent of the paths below it.</summary>
    /// <param name="path">The path of the value whose members or entries hang below.</param>
    internal sealed class Node(DiffPath path)
    {
        /// <summary>Gets the path of the value.</summary>
        internal DiffPath Path { get; } = path;
    }

    /// <summary>The indices of an array element, rendered as <c>i,j</c>.</summary>
    private sealed class IndexTuple(int[] indices)
    {
        public override string ToString()
            => string.Join(',', Array.ConvertAll(indices, index => index.ToString(CultureInfo.InvariantCulture)));
    }
}
