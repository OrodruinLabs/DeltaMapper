using System.Collections;
using System.Collections.Immutable;

namespace DeltaMapper.SourceGen
{
    /// <summary>An immutable array that equals another holding equal elements in the same order.</summary>
    internal sealed class EquatableArray<T> : IEquatable<EquatableArray<T>>, IReadOnlyList<T>
        where T : IEquatable<T>
    {
        private readonly ImmutableArray<T> items;

        public EquatableArray(IEnumerable<T> items) => this.items = items.ToImmutableArray();

        public int Count => items.Length;

        public T this[int index] => items[index];

        public bool Equals(EquatableArray<T>? other)
            => other is not null && items.SequenceEqual(other.items);

        public override bool Equals(object? obj) => obj is EquatableArray<T> other && Equals(other);

        public override int GetHashCode()
        {
            var hash = items.Length;
            foreach (var item in items)
                hash = Hashing.Combine(hash, item.GetHashCode());
            return hash;
        }

        public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)items).GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
