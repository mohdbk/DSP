namespace Dsp.Content.Application.Abstractions;

/// <summary>A resolved, inclusive byte range of a file.</summary>
public readonly record struct ByteRange(long From, long To)
{
    public long Length => To - From + 1;

    /// <summary>
    /// Parses a single-range HTTP Range header ("bytes=0-499", "bytes=500-", "bytes=-500") against the file size.
    /// Returns null when absent or not a single bytes range (serve the whole file); <paramref name="unsatisfiable"/> → 416.
    /// </summary>
    public static ByteRange? Parse(string? header, long size, out bool unsatisfiable)
    {
        unsatisfiable = false;
        if (string.IsNullOrWhiteSpace(header) || !header.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var spec = header["bytes=".Length..].Trim();
        if (spec.Contains(',', StringComparison.Ordinal))
        {
            return null; // multiple ranges: send the whole file
        }

        var dash = spec.IndexOf('-', StringComparison.Ordinal);
        if (dash < 0)
        {
            return null;
        }

        var startText = spec[..dash].Trim();
        var endText = spec[(dash + 1)..].Trim();

        if (startText.Length == 0)
        {
            // Suffix range: last N bytes.
            if (!long.TryParse(endText, out var suffix) || suffix <= 0)
            {
                unsatisfiable = true;
                return null;
            }

            return new ByteRange(Math.Max(0, size - suffix), size - 1);
        }

        if (!long.TryParse(startText, out var from) || from < 0 || from >= size)
        {
            unsatisfiable = true;
            return null;
        }

        var to = size - 1;
        if (endText.Length > 0)
        {
            if (!long.TryParse(endText, out var end) || end < from)
            {
                unsatisfiable = true;
                return null;
            }

            to = Math.Min(end, size - 1);
        }

        return new ByteRange(from, to);
    }
}
