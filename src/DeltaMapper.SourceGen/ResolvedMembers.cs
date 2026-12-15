using System.Collections;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>One destination member a pair sets: how its source feeds it, and what a null source does.</summary>
    internal readonly struct ResolvedMember
    {
        public ResolvedMember(IPropertySymbol destination, MemberCopy copy, string? skipRead)
        {
            Destination = destination;
            Copy = copy;
            SkipRead = skipRead;
        }

        /// <summary>The destination property.</summary>
        public IPropertySymbol Destination { get; }

        /// <summary>How the source feeds the destination property.</summary>
        public MemberCopy Copy { get; }

        /// <summary>The source read that, when null, leaves the member as it is; null when null is copied.</summary>
        public string? SkipRead { get; }
    }

    /// <summary>The members one pair maps, each with how its source feeds it.</summary>
    /// <remarks>Built by <c>EmitHelper.MembersOf</c>; every emitter reads this one list.</remarks>
    internal sealed class ResolvedMembers : IReadOnlyList<ResolvedMember>
    {
        private readonly IReadOnlyList<ResolvedMember> _members;

        public ResolvedMembers(IReadOnlyList<ResolvedMember> members, bool skipsMatchedMember)
        {
            _members = members;
            SkipsMatchedMember = skipsMatchedMember;
        }

        /// <summary>True when a destination member found its source member but no copy can feed it.</summary>
        public bool SkipsMatchedMember { get; }

        public int Count => _members.Count;

        public ResolvedMember this[int index] => _members[index];

        public IEnumerator<ResolvedMember> GetEnumerator() => _members.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
