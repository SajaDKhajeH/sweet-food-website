using System.Buffers.Binary;
using System.Text;

namespace Orak.Modules.Studio.Services;

/// <summary>What the boxes of an MP4 file say about it (ISO/IEC 14496-12). Only sizes and names are believed.</summary>
/// <param name="DurationSeconds">Null when the file does not say.</param>
/// <param name="VideoFormats">The four letters of each kind of picture in it.</param>
internal sealed record Mp4Info(int? DurationSeconds, IReadOnlyList<string> VideoFormats)
{
    /// <summary>No real file nests or lists more; a made-up one would keep the server busy.</summary>
    private const int MaxBoxes = 20_000;
    private const int MaxDepth = 8;

    private static readonly HashSet<string> Containers = new(StringComparer.Ordinal) { "moov", "trak", "mdia", "minf", "stbl" };

    /// <summary>H.264, which every browser plays.</summary>
    public bool IsPlayable => VideoFormats.Count > 0 && VideoFormats.All(f => f is "avc1" or "avc3");

    /// <returns>Null for something else than an MP4 file with a table of contents.</returns>
    public static Mp4Info? Read(Stream file)
    {
        var walk = new Walk(file);
        return file.Length >= 16 && walk.Boxes(0, file.Length, 0) && walk is { HasType: true, HasMovie: true }
            ? new Mp4Info(walk.Duration, walk.VideoFormats)
            : null;
    }

    private sealed class Walk(Stream file)
    {
        private int _count;
        private string? _handler;

        public bool HasType { get; private set; }

        public bool HasMovie { get; private set; }

        public int? Duration { get; private set; }

        public List<string> VideoFormats { get; } = [];

        /// <returns>False when something does not fit.</returns>
        public bool Boxes(long start, long end, int depth)
        {
            Span<byte> head = stackalloc byte[16];
            while (end - start >= 8)
            {
                if (++_count > MaxBoxes || depth > MaxDepth || !TryRead(start, head[..8]))
                {
                    return false;
                }

                long size = BinaryPrimitives.ReadUInt32BigEndian(head);
                var name = Encoding.Latin1.GetString(head[4..8]);
                var body = start + 8;
                if (size == 1)
                {
                    if (end - start < 16 || !TryRead(body, head[8..]))
                    {
                        return false;
                    }

                    size = BinaryPrimitives.ReadInt64BigEndian(head[8..]);
                    body += 8;
                }
                else if (size == 0)
                {
                    size = end - start;
                }

                if (size < body - start || size > end - start)
                {
                    return false;
                }

                if (depth == 0 && start == 0 && name != "ftyp")
                {
                    return false;
                }

                var isFine = name switch
                {
                    "ftyp" when depth == 0 => HasType = true,
                    "mvhd" => ReadDuration(body),
                    "hdlr" => ReadHandler(body),
                    "stsd" => ReadFormats(body, start + size),
                    _ => !Containers.Contains(name) || Boxes(body, start + size, depth + 1),
                };
                if (!isFine)
                {
                    return false;
                }

                HasMovie |= name == "moov";
                start += size;
            }

            return true;
        }

        private bool ReadDuration(long body)
        {
            Span<byte> data = stackalloc byte[32];
            if (!TryRead(body, data))
            {
                return false;
            }

            var isLong = data[0] == 1;
            var scale = BinaryPrimitives.ReadUInt32BigEndian(data[(isLong ? 20 : 12)..]);
            var units = isLong ? BinaryPrimitives.ReadUInt64BigEndian(data[24..]) : BinaryPrimitives.ReadUInt32BigEndian(data[16..]);
            if (scale > 0 && units / scale is > 0 and < 86_400 and var seconds)
            {
                Duration = (int)seconds;
            }

            return true;
        }

        private bool ReadHandler(long body)
        {
            Span<byte> data = stackalloc byte[12];
            if (!TryRead(body, data))
            {
                return false;
            }

            _handler = Encoding.Latin1.GetString(data[8..]);
            return true;
        }

        private bool ReadFormats(long body, long end)
        {
            Span<byte> head = stackalloc byte[8];
            if (_handler != "vide")
            {
                return true;
            }

            for (var at = body + 8; end - at >= 8;)
            {
                if (++_count > MaxBoxes || !TryRead(at, head))
                {
                    return false;
                }

                VideoFormats.Add(Encoding.Latin1.GetString(head[4..]));
                var size = BinaryPrimitives.ReadUInt32BigEndian(head);
                if (size < 8)
                {
                    return false;
                }

                at += size;
            }

            return true;
        }

        private bool TryRead(long at, Span<byte> target)
        {
            file.Position = at;
            return file.ReadAtLeast(target, target.Length, throwOnEndOfStream: false) == target.Length;
        }
    }
}
