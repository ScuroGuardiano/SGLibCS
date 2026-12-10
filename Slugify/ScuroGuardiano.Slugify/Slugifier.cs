using System;
using System.Buffers;
using System.Text;
using ScuroGuardiano.Slugify.ThirdParty.Apache.Lucene.Net;

namespace ScuroGuardiano.Slugify
{
    /// <summary>
    /// <para>
    /// Class to trasform tokens into slugs.
    /// </para>
    /// <para>
    /// Create it using <see cref="SlugifierBuilder"/>
    /// </para>
    /// </summary>
    public class Slugifier
    {
        /// <summary>
        /// Characters that are allowed in output. Every other character, that is unfoldable to those allowed characters,
        /// will be replaced by <see cref="Replacement"/> string.
        /// </summary>
        public string AllowedCharacters { get; internal set; } = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-_";

        /// <summary>
        /// Replacement string for non allowed characters
        /// </summary>
        public char Replacement { get; internal set; } = '-';

        /// <summary>
        /// Whether to collapse consecutive replacements, eg: `---` -> `-`.
        /// </summary>
        public bool CollapseReplacement { get; internal set; }

        /// <summary>
        /// Whether trimming is enabled
        /// </summary>
        public bool Trim { get; internal set; } = true;

        /// <summary>
        /// Whether to remove replacement at the end of the output
        /// </summary>
        public bool RemoveTrailingReplacement { get; internal set; } = true;

        /// <summary>
        /// Whether to remove replacement at the beginning of the input
        /// </summary>
        public bool RemoveLeadingReplacement { get; internal set; } = true;

        /// <summary>
        /// Whether text is converted to lowercase
        /// </summary>
        public bool ConvertToLowercase { get; internal set; } = true;

#if NET10_0_OR_GREATER
        /// <summary>
        /// Create slug from input
        /// </summary>
        /// <param name="input"></param>
        /// <returns></returns>
        public string Slugify(ReadOnlySpan<char> input)
        {
            var asciiString = FoldToASCII(input);
            return SlugifyCore(asciiString);
        }
#else
        /// <summary>
        /// Create slug from input
        /// </summary>
        /// <param name="input"></param>
        /// <returns></returns>
        public string Slugify(ReadOnlySpan<char> input)
        {
            var asciiString = FoldToASCII(input.ToString()); // Sadly, netstrandard2.1 doesn't support normalization to span
            return SlugifyCore(asciiString);
        }
#endif

        /// <summary>
        /// Create slug from input.
        /// </summary>
        /// <param name="input">Input string</param>
        /// <returns>slug made of string or empty string if null or empty string passed</returns>
        public string Slugify(string? input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return "";
            }

            var asciiString = FoldToASCII(input);
            return SlugifyCore(asciiString);
        }

        private string SlugifyCore(string foldedString)
        {
            if (Trim)
            {
                foldedString = foldedString.Trim();
            }

            if (ConvertToLowercase)
            {
                foldedString = foldedString.ToLowerInvariant();
            }

            foldedString = CollapseReplacement ? ReplaceWithCollapse(foldedString) : ReplaceWithoutCollapse(foldedString);

            switch (RemoveLeadingReplacement)
            {
                case true when RemoveTrailingReplacement:
                    foldedString = foldedString.Trim(Replacement);
                    break;
                case true:
                    foldedString = foldedString.TrimStart(Replacement);
                    break;
                default:
                {
                    if (RemoveTrailingReplacement)
                    {
                        foldedString = foldedString.TrimEnd(Replacement);
                    }

                    break;
                }
            }

            return foldedString;
        }

        internal Slugifier() {}


        private string ReplaceWithoutCollapse(ReadOnlySpan<char> input)
        {
            StringBuilder sb = new StringBuilder();

            foreach (var c in input)
            {
                if (AllowedCharacters.Contains(c))
                {
                    sb.Append(c);
                    continue;
                }
                sb.Append(Replacement);
            }

            return sb.ToString();
        }

        private string ReplaceWithCollapse(ReadOnlySpan<char> input)
        {
            StringBuilder sb = new StringBuilder();
            var replacementAdded = false;

            foreach (var c in input)
            {
                if (c == Replacement)
                {
                    goto replacementPath;
                }

                if (AllowedCharacters.Contains(c))
                {
                    sb.Append(c);
                    replacementAdded = false;
                    continue;
                }

                replacementPath:
                if (replacementAdded)
                {
                    continue;
                }

                sb.Append(Replacement);
                replacementAdded = true;
            }

            return sb.ToString();
        }

        // ReSharper disable once InconsistentNaming
#if NET10_0_OR_GREATER
        private string FoldToASCII(ReadOnlySpan<char> input)
        {
            if (!input.IsNormalized())
            {
                return FoldToASCIINormalize(input);
            }

            if (input.Length <= 1024)
            {
                return FoldToASCIISmallInput(input);
            }

            char[] output = ArrayPool<char>.Shared.Rent(input.Length * 4);
            try
            {
                var chars = ASCIIFolder.FoldToASCII(input, 0, output, 0, input.Length);
                return new string(output[..chars]);
            }
            finally
            {
                ArrayPool<char>.Shared.Return(output);
            }
        }

        private string FoldToASCIINormalize(ReadOnlySpan<char> input)
        {
            if (input.Length <= 1024)
            {
                return FoldToASCIISmallInputNormalize(input);
            }

            char[] normalized = ArrayPool<char>.Shared.Rent(input.Length * 3);
            char[] output = ArrayPool<char>.Shared.Rent(input.Length * 4);
            try
            {
                if (!input.TryNormalize(normalized, out var charsWritten))
                {
                    throw new ArgumentException("Input cannot be normalized", nameof(input));
                }
                normalized = normalized[..charsWritten];
                var chars = ASCIIFolder.FoldToASCII(normalized, 0, output, 0, normalized.Length);
                return new string(output[..chars]);
            }
            finally
            {
                ArrayPool<char>.Shared.Return(normalized);
                ArrayPool<char>.Shared.Return(output);
            }

        }

        private string FoldToASCIISmallInput(ReadOnlySpan<char> input)
        {
            Span<char> output = stackalloc char[input.Length * 4];
            var chars = ASCIIFolder.FoldToASCII(input, 0, output, 0, input.Length);
            return new string(output[..chars]);
        }

        private string FoldToASCIISmallInputNormalize(ReadOnlySpan<char> input)
        {
            Span<char> normalized = stackalloc char[input.Length * 3];
            Span<char> output = stackalloc char[input.Length * 4];

            if (!input.TryNormalize(normalized, out var charsWritten))
            {
                throw new ArgumentException("Input cannot be normalized", nameof(input));
            }

            normalized = normalized[..charsWritten];
            var chars = ASCIIFolder.FoldToASCII(normalized, 0, output, 0, normalized.Length);
            return new string(output[..chars]);
        }
#else
        private string FoldToASCII(string input)
        {
            if (!input.IsNormalized())
            {
                input = input.Normalize(NormalizationForm.FormC);
            }

            if (input.Length <= 1024)
            {
                return FoldToASCIISmallInput(input);
            }

            var output = new char[input.Length * 4];
            var chars = ASCIIFolder.FoldToASCII(input, 0, output, 0, input.Length);
            return new string(output.AsSpan(0, chars));
        }

        private string FoldToASCIISmallInput(ReadOnlySpan<char> input)
        {
            Span<char> output = stackalloc char[input.Length * 4];
            var chars = ASCIIFolder.FoldToASCII(input, 0, output, 0, input.Length);
            return new string(output[..chars]);
        }
#endif
    }
}
