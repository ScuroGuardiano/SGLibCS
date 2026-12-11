using System;
using System.Buffers;
#if !NET10_0_OR_GREATER // just to silence the warning ;-;
using System.Text;
#endif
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
        public string AllowedCharacters { get; } = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-_";

#if  NET10_0_OR_GREATER
        private readonly SearchValues<char> _allowedCharactersSearchValues;
#endif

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
        /// <returns>slug made of string or empty string if null or empty string passed</returns>
        public string Slugify(ReadOnlySpan<char> input)
        {
            if (input.IsEmpty)
            {
                return string.Empty;
            }

            char[]? buffer = null;
            try
            {
                if (Trim)
                {
                    input = input.Trim();
                }
                var charCount = FoldToASCII(input, out buffer);
                return SlugifyCore(buffer.AsSpan(0, charCount));
            }
            finally
            {
                if (buffer != null)
                {
                    ArrayPool<char>.Shared.Return(buffer);
                }
            }

        }

        /// <summary>
        /// Create slug from input, on .NET 11 version it basically call <see cref="Slugify(ReadOnlySpan{char})"/>
        /// </summary>
        /// <param name="input"></param>
        /// <returns>slug made of string or empty string if null or empty string passed</returns>
        public string Slugify(string? input) =>
            string.IsNullOrEmpty(input) ? "" : Slugify(input.AsSpan());
#else
        /// <summary>
        /// Create slug from input
        /// </summary>
        /// <param name="input"></param>
        /// <returns>slug made of string or empty string if null or empty string passed</returns>
        public string Slugify(ReadOnlySpan<char> input)
        {
            if (input.IsEmpty)
            {
                return string.Empty;
            }

            char[]? buffer = null;
            try
            {
                // Sadly, netstrandard2.1 doesn't support normalization to span
                var charCount = FoldToASCII(input.ToString(), out buffer);
                return SlugifyCore(buffer.AsSpan(0, charCount));
            }
            finally
            {
                if (buffer != null)
                {
                    ArrayPool<char>.Shared.Return(buffer);
                }
            }
        }

        /// <summary>
        /// Create slug from input
        /// </summary>
        /// <param name="input"></param>
        /// <returns>slug made of string or empty string if null or empty string passed</returns>
        public string Slugify(string? input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return "";
            }

            char[]? buffer = null;
            try
            {
                var charCount = FoldToASCII(input, out buffer);
                return SlugifyCore(buffer.AsSpan(0, charCount));
            }
            finally
            {
                if (buffer != null)
                {
                    ArrayPool<char>.Shared.Return(buffer);
                }
            }
        }
#endif

        private string SlugifyCore(Span<char> buffer)
        {
            // Trick, because netstandard2.1 doesn't support Trim on Span<char>
            ReadOnlySpan<char> readonlyBuff = buffer;

            var charCount = CollapseReplacement ? ReplaceWithCollapse(readonlyBuff, buffer) : ReplaceWithoutCollapse(readonlyBuff, buffer);
            buffer = buffer[..charCount];
            readonlyBuff = buffer;

            switch (RemoveLeadingReplacement)
            {
                case true when RemoveTrailingReplacement:
                    readonlyBuff = readonlyBuff.Trim(Replacement);
                    break;
                case true:
                    readonlyBuff = readonlyBuff.TrimStart(Replacement);
                    break;
                default:
                {
                    if (RemoveTrailingReplacement)
                    {
                        readonlyBuff = readonlyBuff.TrimEnd(Replacement);
                    }

                    break;
                }
            }

            return readonlyBuff.ToString();
        }

        internal Slugifier(string allowedCharacters)
        {
            AllowedCharacters = allowedCharacters;
#if NET10_0_OR_GREATER
            _allowedCharactersSearchValues = SearchValues.Create(AllowedCharacters);
#endif
        }

        internal Slugifier()
        {
#if NET10_0_OR_GREATER
            _allowedCharactersSearchValues = SearchValues.Create(AllowedCharacters);
#endif
        }

        // Returns int to make my life easier
        private int ReplaceWithoutCollapse(ReadOnlySpan<char> source, Span<char> buffer)
        {
            for (int i = 0; i < buffer.Length; i++)
            {
                char c = ConvertToLowercase ? char.ToLowerInvariant(source[i]) : source[i];
#if NET10_0_OR_GREATER
                if (!_allowedCharactersSearchValues.Contains(c))
#else
                if (!AllowedCharacters.Contains(c))
#endif
                {
                    buffer[i] = Replacement;
                    continue;
                }

                buffer[i] = c;
            }

            return buffer.Length;
        }

        private int ReplaceWithCollapse(ReadOnlySpan<char> source, Span<char> buffer)
        {
            var replacementAdded = false;
            int written = 0;

            for (int read = 0; read < buffer.Length; read++)
            {
                char c = ConvertToLowercase ? char.ToLowerInvariant(source[read]) : source[read];
                if (c == Replacement)
                {
                    goto replacementPath;
                }

#if NET10_0_OR_GREATER
                if (_allowedCharactersSearchValues.Contains(c))
#else
                if (AllowedCharacters.Contains(c))
#endif
                {
                    buffer[written++] = c;
                    replacementAdded = false;
                    continue;
                }

                replacementPath:
                if (replacementAdded)
                {
                    continue;
                }

                buffer[written++] = Replacement;
                replacementAdded = true;
            }

            return written;
        }

#if NET10_0_OR_GREATER
        private int FoldToASCII(ReadOnlySpan<char> input, out char[] output)
        {
            if (!input.IsNormalized())
            {
                return FoldToASCIINormalize(input, out output);
            }

            output = ArrayPool<char>.Shared.Rent(input.Length * 4);
            var chars = ASCIIFolder.FoldToASCII(input, 0, output, 0, input.Length);
            return chars;

            // We kinda down own output array here, so we don't return it
            // Think of it like of a movement of ownership to the caller via UnitOfWork
        }

        private int FoldToASCIINormalize(ReadOnlySpan<char> input, out char[] output)
        {
            char[] normalized = ArrayPool<char>.Shared.Rent(input.Length * 3);
            try
            {
                if (!input.TryNormalize(normalized, out var charsWritten))
                {
                    throw new ArgumentException("Input cannot be normalized", nameof(input));
                }
                output = ArrayPool<char>.Shared.Rent(charsWritten * 4);
                var chars = ASCIIFolder.FoldToASCII(normalized.AsSpan()[..charsWritten], 0, output, 0, charsWritten);
                return chars;
            }
            finally
            {
                ArrayPool<char>.Shared.Return(normalized);
                // We kinda down own output array here, so we don't return it
                // Think of it like of a movement of ownership to the caller via UnitOfWork
            }
        }
#else
        private int FoldToASCII(string input, out char[] output)
        {
            if (!input.IsNormalized())
            {
                input = input.Normalize(NormalizationForm.FormC);
            }

            // I am doing trimming for netstandard2.1 here, coz again, normalization. Such pain in the ass.
            var inputSpan = input.AsSpan();
            if (Trim)
            {
                inputSpan = inputSpan.Trim();
            }

            output = ArrayPool<char>.Shared.Rent(inputSpan.Length * 4);

            var chars = ASCIIFolder.FoldToASCII(inputSpan, 0, output, 0, inputSpan.Length);
            return chars;

            // We kinda down own output array here, so we don't return it
            // Think of it like of a move, we move ownership to the caller via UnitOfWork
        }
#endif
    }
}
