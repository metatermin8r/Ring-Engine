// Makes the pattern in the trooper's flashlight beam: a hot middle, a dimmer band round
// it, a bright ring where the reflector's edge throws its light, and dark past that. It is
// built by recipe, like the basic trooper, so that the repository has one without anyone's
// artwork in it.
//
//   dotnet run scripts/make-gel.cs
//   dotnet run --project src/Tool -- import-bitmap data/objects/characters/trooper/flashlight_gel.png
//
// A light tag's gel_map names the bitmap. White lets all of the light through and black none.

using System.IO.Compression;
using System.Text;

const int Size = 128;
string root = Directory.GetCurrentDirectory();
while (!File.Exists(Path.Combine(root, "PROJECT_CONSTITUTION.md")))
{
    root = Path.GetDirectoryName(root) ?? throw new InvalidOperationException("Run this from inside the repository.");
}

string file = Path.Combine(root, "data", "objects", "characters", "trooper", "flashlight_gel.png");
Directory.CreateDirectory(Path.GetDirectoryName(file)!);
File.WriteAllBytes(file, MakePng());
Console.WriteLine($"Wrote {Path.GetRelativePath(root, file)}");

// How much light gets through at a distance from the middle, where 1 is the edge of the beam.
static float Shine(float far)
{
    float middle = MathF.Exp(-far * far * 9);
    float band = 0.55f * (1 - Smooth(0.55f, 0.95f, far));
    float ring = 0.3f * MathF.Exp(-MathF.Pow((far - 0.72f) / 0.06f, 2));
    return Math.Clamp(MathF.Max(middle, band) + ring, 0, 1) * (1 - Smooth(0.9f, 1, far));
}

static float Smooth(float from, float to, float value)
{
    float share = Math.Clamp((value - from) / (to - from), 0, 1);
    return share * share * (3 - 2 * share);
}

byte[] MakePng()
{
    uint[] crcTable = new uint[256];
    for (uint i = 0; i < 256; i++)
    {
        uint value = i;
        for (int bit = 0; bit < 8; bit++)
        {
            value = (value & 1) != 0 ? 0xEDB88320 ^ (value >> 1) : value >> 1;
        }

        crcTable[i] = value;
    }

    using var raw = new MemoryStream();
    for (int y = 0; y < Size; y++)
    {
        raw.WriteByte(0);
        for (int x = 0; x < Size; x++)
        {
            float across = (x + 0.5f) / Size * 2 - 1;
            float up = (y + 0.5f) / Size * 2 - 1;
            byte light = (byte)MathF.Round(Shine(MathF.Sqrt(across * across + up * up)) * 255);
            raw.Write([light, light, light]);
        }
    }

    using var packed = new MemoryStream();
    using (var zlib = new ZLibStream(packed, CompressionLevel.Optimal, leaveOpen: true))
    {
        zlib.Write(raw.ToArray());
    }

    using var png = new MemoryStream();
    png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
    void Chunk(string type, byte[] body)
    {
        byte[] name = Encoding.ASCII.GetBytes(type);
        uint crc = 0xFFFFFFFF;
        foreach (byte b in name.Concat(body))
        {
            crc = crcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        }

        png.Write(BitConverter.GetBytes(System.Buffers.Binary.BinaryPrimitives.ReverseEndianness((uint)body.Length)));
        png.Write(name);
        png.Write(body);
        png.Write(BitConverter.GetBytes(System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(crc ^ 0xFFFFFFFF)));
    }

    // Width, height, 8 bits a channel, colour type 2 for red, green and blue.
    Chunk("IHDR", [0, 0, 0, Size, 0, 0, 0, Size, 8, 2, 0, 0, 0]);
    Chunk("IDAT", packed.ToArray());
    Chunk("IEND", []);
    return png.ToArray();
}
