using System;

namespace Toypocalypse.Core
{
    /// <summary>
    /// Stable identifier of a content definition. Authored as text (for example "weapon.pea_shooter")
    /// and used at runtime and over the network as a 32-bit FNV-1a hash of that text.
    /// </summary>
    public readonly struct ContentId : IEquatable<ContentId>
    {
        private const uint FnvOffsetBasis = 2166136261u;
        private const uint FnvPrime = 16777619u;

        public readonly uint Value;

        public ContentId(uint value)
        {
            Value = value;
        }

        public static ContentId None => default;

        public bool IsValid => Value != 0u;

        /// <summary>
        /// Hashes the text id. The result is identical on every platform and build,
        /// because it only depends on the UTF-16 code units of the string.
        /// </summary>
        public static ContentId FromString(string textId)
        {
            if (string.IsNullOrEmpty(textId))
            {
                return None;
            }

            uint hash = FnvOffsetBasis;
            for (int i = 0; i < textId.Length; i++)
            {
                char c = textId[i];
                hash ^= (byte)(c & 0xFF);
                hash *= FnvPrime;
                hash ^= (byte)(c >> 8);
                hash *= FnvPrime;
            }

            // 0 is reserved for "no content".
            return new ContentId(hash == 0u ? 1u : hash);
        }

        public bool Equals(ContentId other) => Value == other.Value;

        public override bool Equals(object obj) => obj is ContentId other && Equals(other);

        public override int GetHashCode() => (int)Value;

        public static bool operator ==(ContentId a, ContentId b) => a.Value == b.Value;

        public static bool operator !=(ContentId a, ContentId b) => a.Value != b.Value;

        public override string ToString() => $"ContentId(0x{Value:X8})";
    }
}
