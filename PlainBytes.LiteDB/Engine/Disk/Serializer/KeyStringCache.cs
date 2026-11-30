using System;
using System.Threading;

namespace PlainBytes.LiteDB.Engine
{
    /// <summary>
    /// Process wide cache of decoded field names (CStrings). Documents of a collection repeat the same keys, so decoding
    /// them into new strings for every document is wasted allocation. Lossy, lock-free cache: a slot holds the last key
    /// whose bytes hashed to it; a hit requires byte-for-byte equality, a miss decodes exactly as before (throwing on
    /// invalid UTF-8 - invalid keys are never cached). Sharing string instances is safe because strings are immutable.
    /// </summary>
    internal static class KeyStringCache
    {
        private const int MAX_KEY_BYTES = 64;
        private const int SLOTS = 1024; // power of 2

        private sealed class Entry
        {
            public Entry(byte[] utf8, string value)
            {
                this.Utf8 = utf8;
                this.Value = value;
            }

            public readonly byte[] Utf8;
            public readonly string Value;
        }

        private static readonly Entry[] _entries = new Entry[SLOTS];

        public static string GetString(ReadOnlySpan<byte> utf8)
        {
            if (utf8.Length == 0) return string.Empty;

            if (utf8.Length > MAX_KEY_BYTES)
            {
                return StringEncoding.UTF8.GetString(utf8);
            }

            var slot = (int)(Hash(utf8) & (SLOTS - 1));
            var entry = Volatile.Read(ref _entries[slot]);

            if (entry != null && utf8.SequenceEqual(entry.Utf8))
            {
                return entry.Value;
            }

            var value = StringEncoding.UTF8.GetString(utf8);

            Volatile.Write(ref _entries[slot], new Entry(utf8.ToArray(), value));

            return value;
        }

        /// <summary>
        /// FNV-1a (keys are short)
        /// </summary>
        private static uint Hash(ReadOnlySpan<byte> data)
        {
            var hash = 2166136261u;

            foreach (var b in data)
            {
                hash = (hash ^ b) * 16777619u;
            }

            return hash;
        }
    }
}
