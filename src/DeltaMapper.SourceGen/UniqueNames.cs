namespace DeltaMapper.SourceGen
{
    /// <summary>The one rule that keeps formed names apart: only a name that several share changes.</summary>
    internal static class UniqueNames
    {
        private const char SuffixSeparator = '_';

        /// <summary>The names, aligned with the entries, with each name that several entries share numbered.</summary>
        /// <remarks>Entries sort by key, so numbers ignore arrival order, except between equal keys.</remarks>
        public static string[] Resolve(IReadOnlyList<(string Key, string Name)> entries, StringComparer comparer)
        {
            var resolved = entries.Select(entry => entry.Name).ToArray();
            var taken = new HashSet<string>(resolved, comparer);

            var sharedNames = Enumerable.Range(0, entries.Count)
                .GroupBy(index => entries[index].Name, comparer)
                .Where(group => group.Count() > 1)
                .Select(group => group.OrderBy(index => entries[index].Key, StringComparer.Ordinal).ToList())
                .OrderBy(group => entries[group[0]].Key, StringComparer.Ordinal);

            foreach (var sharing in sharedNames)
            {
                foreach (var index in sharing)
                {
                    resolved[index] = FirstFree(entries[index].Name, taken);
                    taken.Add(resolved[index]);
                }
            }

            return resolved;
        }

        private static string FirstFree(string name, HashSet<string> taken)
        {
            var number = 1;
            string candidate;
            do
            {
                candidate = $"{name}{SuffixSeparator}{number++}";
            }
            while (taken.Contains(candidate));
            return candidate;
        }
    }
}
