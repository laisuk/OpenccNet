using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace OpenccNetLib
{
    internal sealed class SecondScalarGate
    {
        private readonly Dictionary<string, string> _dictionary;
        private readonly ulong[] _masks = new ulong[16384];

        private SecondScalarGate(Dictionary<string, string> dictionary) => _dictionary = dictionary;

        internal static SecondScalarGate Build(Dictionary<string, string> dictionary)
        {
            if (dictionary == null ||
                (!ReferenceEquals(dictionary.Comparer, StringComparer.Ordinal) &&
                 !ReferenceEquals(dictionary.Comparer, EqualityComparer<string>.Default)))
                return null;

            SecondScalarGate gate = null;
            foreach (var key in dictionary.Keys)
            {
                if (key.Length < 2)
                    continue;

                var first = ReadScalar(key.AsSpan(), 0, key[0], out var width);
                if (first < 0)
                    return null;
                if (width == key.Length)
                    continue;

                // A key ending in an unpaired high surrogate can match a slice
                // ending inside an otherwise valid pair in the input.
                var second = ReadScalar(key.AsSpan(), width, key[width], out _);
                if (second < 0)
                    return null;

                gate ??= new SecondScalarGate(dictionary);
                gate._masks[Bucket(first)] |= Bit(second);
            }

            return gate;
        }

        internal bool Describes(Dictionary<string, string> dictionary) => ReferenceEquals(_dictionary, dictionary);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool Allows(ReadOnlySpan<char> text, int offset, char c0, char c1, int step)
        {
            var first = step == 2 ? DecodePair(c0, c1) : c0;
            if (step == 1 && char.IsSurrogate(c0))
                return true;

            // The caller has an eligible candidate longer than the starter.
            var next = offset + step;
            var second = ReadScalar(text, next, step == 1 ? c1 : text[next], out _);
            return second < 0 || (_masks[Bucket(first)] & Bit(second)) != 0UL;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int ReadScalar(ReadOnlySpan<char> text, int offset, char unit, out int width)
        {
            width = 1;
            if (!char.IsSurrogate(unit))
                return unit;
            if (!char.IsHighSurrogate(unit) || offset + 1 >= text.Length ||
                !char.IsLowSurrogate(text[offset + 1]))
                return -1;

            width = 2;
            return DecodePair(unit, text[offset + 1]);
        }

        private static int DecodePair(char high, char low) =>
            0x10000 + ((high - 0xD800) << 10) + (low - 0xDC00);

        private static uint Mix(int scalar) => unchecked((uint)scalar * 0x9E3779B9u);
        private static int Bucket(int scalar) => (int)(Mix(scalar) >> 18);
        private static ulong Bit(int scalar) => 1UL << (int)(Mix(scalar) >> 26);
    }
}
