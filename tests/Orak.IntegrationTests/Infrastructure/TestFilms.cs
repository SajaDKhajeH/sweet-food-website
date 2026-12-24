using System.Buffers.Binary;
using System.Text;

namespace Orak.IntegrationTests.Infrastructure;

/// <summary>The smallest files that say what an MP4 film says about itself.</summary>
internal static class TestFilms
{
    public static byte[] Mp4(int seconds = 90, string format = "avc1", int padding = 2000) =>
    [
        .. Box("ftyp", [.. "isom"u8, .. Number(0), .. "isom"u8]),
        .. Box(
            "moov",
            [
                .. Box("mvhd", [.. Number(0), .. Number(0), .. Number(0), .. Number(1000), .. Number((uint)seconds * 1000), .. new byte[80]]),
                .. Track("vide", format),
                .. Track("soun", "mp4a"),
            ]),
        .. Box("mdat", new byte[padding]),
    ];

    public static byte[] Box(string name, byte[] body) => [.. Number((uint)(body.Length + 8)), .. Encoding.ASCII.GetBytes(name), .. body];

    private static byte[] Track(string handler, string format) =>
        Box(
            "trak",
            Box(
                "mdia",
                [
                    .. Box("hdlr", [.. Number(0), .. Number(0), .. Encoding.ASCII.GetBytes(handler), .. new byte[13]]),
                    .. Box("minf", Box("stbl", Box("stsd", [.. Number(0), .. Number(1), .. Box(format, new byte[70])]))),
                ]));

    private static byte[] Number(uint value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, value);
        return bytes;
    }
}
