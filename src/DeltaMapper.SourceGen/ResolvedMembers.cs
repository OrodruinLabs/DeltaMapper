using System.Collections;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The members one pair maps, each with how its source feeds it.</summary>
    /// <remarks>Built by <c>EmitHelper.MembersOf</c>; every emitter reads this one list.</remarks>
    internal sealed class ResolvedMembers : IReadOnlyList<(IPropertySymbol Destination, PropertyAssignment.MemberCopy Copy)>
    {
        private readonly IReadOnlyList<(IPropertySymbol Destination, PropertyAssignment.MemberCopy Copy)> _members;

        public ResolvedMembers(
            IReadOnlyList<(IPropertySymbol Destination, PropertyAssignment.MemberCopy Copy)> members,
            bool skipsMatchedMember)
        {
            _members = members;
            SkipsMatchedMember = skipsMatchedMember;
        }

        /// <summary>True when a destination member found its source member but no copy can feed it.</summary>
        public bool SkipsMatchedMember { get; }

        public int Count => _members.Count;

        public (IPropertySymbol Destination, PropertyAssignment.MemberCopy Copy) this[int index] => _members[index];

        public IEnumerator<(IPropertySymbol Destination, PropertyAssignment.MemberCopy Copy)> GetEnumerator() => _members.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
