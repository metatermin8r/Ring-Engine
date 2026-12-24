// Makes the test room: a small level of plain brushes, written the way a level editor's
// glTF export is asked to write one. It stands in for a level made in Ptah or Blender,
// so that the repository has level geometry without anyone's work in it.
//
//   dotnet run scripts/make-room.cs
//   dotnet run --project src/Tool -- import-level data/levels/room/room.glb
//
// What the file has, as docs/proposals/ptah-levels.md asks: one .glb with its images
// inside, a mesh for each brush under its group's node, material names left as they
// are, textures set to repeat, and a group that moves marked "static": false.
// Running it again writes the same file. Everything is in meters, Y up, and -Z is north.
using System.Globalization;
using System.IO.Compression;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

string target = args.Length > 0 ? args[0] : Path.Combine("data", "levels", "room", "room.glb");

// ---- Materials: a name, a colour for its image, and the colour of the lines on it ----
(string Name, Vector3 Color, Vector3 Lines)[] materials =
[
    ("floor_concrete", new(0.46f, 0.46f, 0.44f), new(0.38f, 0.38f, 0.37f)),
    ("wall_plaster", new(0.72f, 0.68f, 0.6f), new(0.6f, 0.56f, 0.5f)),
    ("metal_plate", new(0.34f, 0.4f, 0.46f), new(0.24f, 0.28f, 0.33f)),
    ("glass", new(0.62f, 0.8f, 0.86f), new(0.62f, 0.8f, 0.86f)),
];
int Material(string name) => Array.FindIndex(materials, material => material.Name == name);

// ---- Brushes: each a closed shape of flat faces, every face with its own material ----
// A face lists its corners going round counter-clockwise as seen from outside.
var groups = new List<(string Name, bool IsStatic, List<(string Name, List<(Vector3[] Corners, int Material)> Faces)> Brushes)>
{
    ("World", true, []),
    ("Door", false, []),
};

List<(Vector3[] Corners, int Material)> Box(Vector3 low, Vector3 high, string sides, string? top = null)
{
    (float x0, float y0, float z0, float x1, float y1, float z1) = (low.X, low.Y, low.Z, high.X, high.Y, high.Z);
    int side = Material(sides);
    return
    [
        ([new(x1, y0, z1), new(x1, y0, z0), new(x1, y1, z0), new(x1, y1, z1)], side),
        ([new(x0, y0, z0), new(x0, y0, z1), new(x0, y1, z1), new(x0, y1, z0)], side),
        ([new(x0, y1, z0), new(x0, y1, z1), new(x1, y1, z1), new(x1, y1, z0)], Material(top ?? sides)),
        ([new(x0, y0, z0), new(x1, y0, z0), new(x1, y0, z1), new(x0, y0, z1)], side),
        ([new(x0, y0, z1), new(x1, y0, z1), new(x1, y1, z1), new(x0, y1, z1)], side),
        ([new(x1, y0, z0), new(x0, y0, z0), new(x0, y1, z0), new(x1, y1, z0)], side),
    ];
}

// A ramp that rises towards +X, from nothing at its low end to the full height.
List<(Vector3[] Corners, int Material)> Ramp(Vector3 low, Vector3 high, string sides, string top)
{
    Vector3 a0 = new(low.X, low.Y, low.Z), a1 = new(low.X, low.Y, high.Z), b0 = new(high.X, low.Y, low.Z), b1 = new(high.X, low.Y, high.Z);
    Vector3 c0 = new(high.X, high.Y, low.Z), c1 = new(high.X, high.Y, high.Z);
    int side = Material(sides);
    return
    [
        ([a0, b0, b1, a1], side),
        ([b1, b0, c0, c1], side),
        ([a0, a1, c1, c0], Material(top)),
        ([a1, b1, c1], side),
        ([b0, a0, c0], side),
    ];
}

void Add(string group, string name, List<(Vector3[] Corners, int Material)> faces) =>
    groups.Find(entry => entry.Name == group).Brushes.Add((name, faces));

// A room 16 m square and 4 m high, with a doorway in its north wall and a porch beyond.
Add("World", "floor", Box(new(-8, -0.5f, -8), new(8, 0, 8), "floor_concrete"));

// The porch runs in under the doorway to meet the floor, so that there is ground all the way through.
Add("World", "porch", Box(new(-3, -0.5f, -13), new(3, 0, -8), "floor_concrete"));
Add("World", "wall south", Box(new(-8.5f, -0.5f, 8), new(8.5f, 4, 8.5f), "wall_plaster"));
Add("World", "wall east", Box(new(8, -0.5f, -8), new(8.5f, 4, 8), "wall_plaster"));
Add("World", "wall west", Box(new(-8.5f, -0.5f, -8), new(-8, 4, 8), "wall_plaster"));

// The north wall is in three pieces, as a wall is after a doorway has been cut out of it.
Add("World", "wall north left", Box(new(-8.5f, -0.5f, -8.5f), new(-1, 4, -8), "wall_plaster"));
Add("World", "wall north right", Box(new(1, -0.5f, -8.5f), new(8.5f, 4, -8), "wall_plaster"));
Add("World", "wall north top", Box(new(-1, 2.6f, -8.5f), new(1, 4, -8), "wall_plaster"));

// Something to climb, something to stand behind, and something to walk round.
Add("World", "platform", Box(new(3, 0, 2.5f), new(7, 1.5f, 6.5f), "wall_plaster", top: "metal_plate"));
Add("World", "ramp", Ramp(new(-1, 0, 3.5f), new(3, 1.5f, 5.5f), "wall_plaster", top: "metal_plate"));
Add("World", "cover", Box(new(-3, 0, 1.5f), new(-1, 1, 2.1f), "metal_plate"));
Add("World", "pillar", Box(new(-4.5f, 0, -3.5f), new(-3.5f, 4, -2.5f), "wall_plaster"));

// A window standing on the low wall. After importing, its material is marked breakable and
// see-through in the level's model, which an import keeps from then on.
Add("World", "window", Box(new(-3, 1, 1.7f), new(-1, 2.4f, 1.9f), "glass"));

// A door in the doorway. It moves, so an import leaves it out.
Add("Door", "door leaf", Box(new(-1, 0, -8.4f), new(1, 2.6f, -8.1f), "metal_plate"));

// ---- An image for each material: lines a quarter of the way apart, and a pale band along the top ----
static uint[] MakeCrcTable() => [.. Enumerable.Range(0, 256).Select(n =>
{
    uint c = (uint)n;
    for (int k = 0; k < 8; k++)
    {
        c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
    }

    return c;
})];

uint[] crcTable = MakeCrcTable();
byte[] MakePng(Vector3 color, Vector3 lines)
{
    const int Size = 64;
    using var raw = new MemoryStream();
    for (int y = 0; y < Size; y++)
    {
        raw.WriteByte(0);
        for (int x = 0; x < Size; x++)
        {
            // The band shows which way up the image is: it belongs at the top of a wall.
            Vector3 pixel = x % 16 == 0 || y % 16 == 0 ? lines : y < 6 ? Vector3.Lerp(color, Vector3.One, 0.35f) : color;
            raw.Write([(byte)(pixel.X * 255), (byte)(pixel.Y * 255), (byte)(pixel.Z * 255)]);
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

// ---- Writing the file ----
var bytes = new List<byte>();
var views = new List<string>();
var accessors = new List<string>();
int AddView(ReadOnlySpan<byte> raw)
{
    while (bytes.Count % 4 != 0)
    {
        bytes.Add(0);
    }

    views.Add($"{{\"buffer\":0,\"byteOffset\":{bytes.Count},\"byteLength\":{raw.Length}}}");
    bytes.AddRange(raw);
    return views.Count - 1;
}

int AddAccessor<T>(ReadOnlySpan<T> values, string type, int componentType, int count, string extra = "") where T : struct
{
    int view = AddView(MemoryMarshal.AsBytes(values));
    accessors.Add($"{{\"bufferView\":{view},\"componentType\":{componentType},\"count\":{count},\"type\":\"{type}\"{extra}}}");
    return accessors.Count - 1;
}

static string N(float value) => value.ToString("R", CultureInfo.InvariantCulture);
static string V(Vector3 value) => $"[{N(value.X)},{N(value.Y)},{N(value.Z)}]";

// A texture is laid flat on each face and repeats every meter, as a brush editor does it.
// glTF counts the second number from the top of the image, so up in the level is down in it.
static Vector2 Map(Vector3 corner, Vector3 normal) =>
    MathF.Abs(normal.Y) > 0.7f ? new(corner.X, corner.Z)
    : MathF.Abs(normal.X) > 0.7f ? new(corner.Z, -corner.Y)
    : new(corner.X, -corner.Y);

var nodes = new List<string>();
var meshes = new List<string>();
var roots = new List<int>();
foreach ((string groupName, bool isStatic, var brushes) in groups)
{
    var children = new List<int>();
    foreach ((string brushName, var faces) in brushes)
    {
        var primitives = new List<string>();
        foreach (var byMaterial in faces.GroupBy(face => face.Material).OrderBy(group => group.Key))
        {
            var places = new List<Vector3>();
            var normals = new List<Vector3>();
            var coordinates = new List<Vector2>();
            var corners = new List<ushort>();
            foreach ((Vector3[] face, _) in byMaterial)
            {
                Vector3 normal = Vector3.Normalize(Vector3.Cross(face[1] - face[0], face[2] - face[0]));
                ushort first = (ushort)places.Count;
                foreach (Vector3 corner in face)
                {
                    places.Add(corner);
                    normals.Add(normal);
                    coordinates.Add(Map(corner, normal));
                }

                for (int i = 2; i < face.Length; i++)
                {
                    corners.AddRange([first, (ushort)(first + i - 1), (ushort)(first + i)]);
                }
            }

            Vector3 low = places.Aggregate(Vector3.Min), high = places.Aggregate(Vector3.Max);
            int position = AddAccessor<Vector3>(CollectionsMarshal.AsSpan(places), "VEC3", 5126, places.Count, $",\"min\":{V(low)},\"max\":{V(high)}");
            int normalAt = AddAccessor<Vector3>(CollectionsMarshal.AsSpan(normals), "VEC3", 5126, normals.Count);
            int coordinate = AddAccessor<Vector2>(CollectionsMarshal.AsSpan(coordinates), "VEC2", 5126, coordinates.Count);
            int index = AddAccessor<ushort>(CollectionsMarshal.AsSpan(corners), "SCALAR", 5123, corners.Count);
            primitives.Add($"{{\"attributes\":{{\"POSITION\":{position},\"NORMAL\":{normalAt},\"TEXCOORD_0\":{coordinate}}},\"indices\":{index},\"material\":{byMaterial.Key}}}");
        }

        meshes.Add($"{{\"name\":\"{brushName}\",\"primitives\":[{string.Join(',', primitives)}]}}");
        nodes.Add($"{{\"name\":\"{brushName}\",\"mesh\":{meshes.Count - 1}}}");
        children.Add(nodes.Count - 1);
    }

    // A group that moves says so. One that says nothing is part of the level that never moves.
    nodes.Add($"{{\"name\":\"{groupName}\",\"children\":[{string.Join(',', children)}]{(isStatic ? "" : ",\"extras\":{\"static\":false}")}}}");
    roots.Add(nodes.Count - 1);
}

var images = new List<string>();
foreach ((string name, Vector3 color, Vector3 lines) in materials)
{
    images.Add($"{{\"name\":\"{name}\",\"mimeType\":\"image/png\",\"bufferView\":{AddView(MakePng(color, lines))}}}");
}

while (bytes.Count % 4 != 0)
{
    bytes.Add(0);
}

string json = "{\"asset\":{\"version\":\"2.0\",\"generator\":\"Ring Engine make-room\"},\"scene\":0,"
    + $"\"scenes\":[{{\"nodes\":[{string.Join(',', roots)}]}}],\"nodes\":[{string.Join(',', nodes)}],\"meshes\":[{string.Join(',', meshes)}],"
    + $"\"materials\":[{string.Join(',', materials.Select((material, index) => $"{{\"name\":\"{material.Name}\",\"pbrMetallicRoughness\":{{\"baseColorTexture\":{{\"index\":{index}}},\"metallicFactor\":0}}}}"))}],"
    + $"\"textures\":[{string.Join(',', materials.Select((_, index) => $"{{\"sampler\":0,\"source\":{index}}}"))}],"
    + "\"samplers\":[{\"wrapS\":10497,\"wrapT\":10497}],"
    + $"\"images\":[{string.Join(',', images)}],"
    + $"\"buffers\":[{{\"byteLength\":{bytes.Count}}}],\"bufferViews\":[{string.Join(',', views)}],\"accessors\":[{string.Join(',', accessors)}]}}";
byte[] text = Encoding.UTF8.GetBytes(json);
int padding = (4 - text.Length % 4) % 4;

Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(target))!);
using (var writer = new BinaryWriter(File.Create(target)))
{
    writer.Write(0x46546C67);
    writer.Write(2);
    writer.Write(12 + 8 + text.Length + padding + 8 + bytes.Count);
    writer.Write(text.Length + padding);
    writer.Write(0x4E4F534A);
    writer.Write(text);
    writer.Write(Encoding.ASCII.GetBytes(new string(' ', padding)));
    writer.Write(bytes.Count);
    writer.Write(0x004E4942);
    writer.Write(CollectionsMarshal.AsSpan(bytes));
}

Console.WriteLine($"wrote {target}: {groups.Sum(group => group.Brushes.Count)} brushes in {groups.Count} groups, {materials.Length} materials");
