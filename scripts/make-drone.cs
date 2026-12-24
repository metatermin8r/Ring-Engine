// Makes the basic drone: a small flying machine of boxes, with no skeleton and no clips.
// It is a stand-in, built by recipe like the basic trooper, so that the repository has a
// character that flies without anyone's artwork in it.
//
//   dotnet run scripts/make-drone.cs
//   dotnet run --project src/Tool -- import-model data/objects/characters/drone/drone.glb
//
// Like every character it is made standing on the ground at 0, a meter tall and 0.8
// across, and it faces -Z, the engine's forward. Running it again writes the same file.
// Everything is in meters.
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

string target = args.Length > 0 ? args[0] : Path.Combine("data", "objects", "characters", "drone", "drone.glb");

// ---- The boxes. Middle, size, and which paint. ----
(Vector3 Middle, Vector3 Size, int Paint)[] boxes =
[
    (new(0, 0.5f, 0), new(0.42f, 0.36f, 0.62f), 0),
    (new(0, 0.5f, -0.315f), new(0.26f, 0.1f, 0.02f), 2),
    (new(0.31f, 0.5f, 0.03f), new(0.16f, 0.22f, 0.5f), 1),
    (new(-0.31f, 0.5f, 0.03f), new(0.16f, 0.22f, 0.5f), 1),
    (new(0, 0.76f, 0.12f), new(0.05f, 0.2f, 0.3f), 1),
    (new(0, 0.26f, -0.12f), new(0.12f, 0.16f, 0.2f), 1),
];
(string Name, Vector3 Color)[] paints = [("shell", new(0.5f, 0.52f, 0.56f)), ("pods", new(0.16f, 0.17f, 0.2f)), ("eye", new(1, 0.35f, 0.2f))];

// ---- Writing the file ----
var data = new List<byte>();
var views = new List<string>();
var accessors = new List<string>();
int Add<T>(ReadOnlySpan<T> values, string type, int componentType, int count, string extra = "") where T : struct
{
    while (data.Count % 4 != 0)
    {
        data.Add(0);
    }

    ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(values);
    views.Add($"{{\"buffer\":0,\"byteOffset\":{data.Count},\"byteLength\":{bytes.Length}}}");
    data.AddRange(bytes);
    accessors.Add($"{{\"bufferView\":{views.Count - 1},\"componentType\":{componentType},\"count\":{count},\"type\":\"{type}\"{extra}}}");
    return accessors.Count - 1;
}

// Written so that reading it back gives exactly the same number, which the smallest and largest of each list must be.
static string N(float value) => value.ToString("R", CultureInfo.InvariantCulture);
static string V(Vector3 value) => $"[{N(value.X)},{N(value.Y)},{N(value.Z)}]";

// One part of the mesh for each paint, each box with flat sides.
var parts = new List<string>();
for (int paint = 0; paint < paints.Length; paint++)
{
    var places = new List<Vector3>();
    var normals = new List<Vector3>();
    var corners = new List<ushort>();
    foreach ((Vector3 middle, Vector3 size, _) in boxes.Where(box => box.Paint == paint))
    {
        foreach (Vector3 side in (Vector3[])[Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ])
        {
            // Two directions along the side, chosen so that its corners go round counter-clockwise from outside.
            Vector3 across = MathF.Abs(side.Y) > 0.5f ? Vector3.UnitZ * side.Y : Vector3.UnitY;
            Vector3 along = Vector3.Cross(across, side);
            ushort first = (ushort)places.Count;
            foreach ((int a, int b) in ((int, int)[])[(-1, -1), (1, -1), (1, 1), (-1, 1)])
            {
                places.Add(middle + (side + along * a + across * b) * size / 2);
                normals.Add(side);
            }

            corners.AddRange([first, (ushort)(first + 1), (ushort)(first + 2), first, (ushort)(first + 2), (ushort)(first + 3)]);
        }
    }

    Vector3 low = places.Aggregate(Vector3.Min), high = places.Aggregate(Vector3.Max);
    int position = Add<Vector3>(CollectionsMarshal.AsSpan(places), "VEC3", 5126, places.Count, $",\"min\":{V(low)},\"max\":{V(high)}");
    int normal = Add<Vector3>(CollectionsMarshal.AsSpan(normals), "VEC3", 5126, normals.Count);
    int index = Add<ushort>(CollectionsMarshal.AsSpan(corners), "SCALAR", 5123, corners.Count);
    parts.Add($"{{\"attributes\":{{\"POSITION\":{position},\"NORMAL\":{normal}}},\"indices\":{index},\"material\":{paint}}}");
}

while (data.Count % 4 != 0)
{
    data.Add(0);
}

string materials = string.Join(',', paints.Select(paint =>
    $"{{\"name\":\"{paint.Name}\",\"pbrMetallicRoughness\":{{\"baseColorFactor\":[{N(MathF.Pow(paint.Color.X, 2.2f))},{N(MathF.Pow(paint.Color.Y, 2.2f))},{N(MathF.Pow(paint.Color.Z, 2.2f))},1],\"metallicFactor\":0}}}}"));
string json = $"{{\"asset\":{{\"version\":\"2.0\",\"generator\":\"Ring Engine make-drone\"}},\"scene\":0,\"scenes\":[{{\"nodes\":[0]}}],"
    + $"\"nodes\":[{{\"name\":\"drone\",\"mesh\":0}}],\"meshes\":[{{\"name\":\"drone\",\"primitives\":[{string.Join(',', parts)}]}}],"
    + $"\"materials\":[{materials}],"
    + $"\"buffers\":[{{\"byteLength\":{data.Count}}}],\"bufferViews\":[{string.Join(',', views)}],\"accessors\":[{string.Join(',', accessors)}]}}";
byte[] text = Encoding.UTF8.GetBytes(json);
int padding = (4 - text.Length % 4) % 4;

Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(target))!);
using (var writer = new BinaryWriter(File.Create(target)))
{
    writer.Write(0x46546C67);
    writer.Write(2);
    writer.Write(12 + 8 + text.Length + padding + 8 + data.Count);
    writer.Write(text.Length + padding);
    writer.Write(0x4E4F534A);
    writer.Write(text);
    writer.Write(Encoding.ASCII.GetBytes(new string(' ', padding)));
    writer.Write(data.Count);
    writer.Write(0x004E4942);
    writer.Write(CollectionsMarshal.AsSpan(data));
}

Console.WriteLine($"wrote {target}: {boxes.Length} boxes");
