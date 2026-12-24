// Makes the repository's stand-in dropship: a box of a hull with a bay you could stand
// in, two wings with an engine on each, four legs and a ramp at the back. It is built by
// recipe, like the trooper and the buggy, so that the repository has a dropship without
// anyone's artwork in it.
//
//   dotnet run scripts/make-dropship.cs
//   dotnet run --project src/Tool -- import-model data/objects/vehicles/dropship/dropship.glb
//   dotnet run --project src/Tool -- import-animations data/objects/vehicles/dropship/dropship.glb
//
// It has no skeleton. It is rigid parts on pivots, each hanging from the hull, which is
// how a machine or a vehicle usually comes out of a modelling program. Tool takes the
// parts of such a file as its bones. Its one clip, "landing", goes from flying to
// landed: the legs come down, the engines turn to point at the ground, and the ramp
// opens. The engine looks the legs and the ramp up in it separately: frames 0 to 24 are
// the legs and engines, and 24 to 48 the ramp, as objects/vehicles/dropship/dropship.vehicle
// says. The bay floor is at height 0 and sits 1.1 m above the ground when it is landed,
// so the open ramp ends a step above the ground. The nose points along -Z, and
// everything is in meters. Running it again writes the same file.
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

const float Rate = 24;
const int Frames = 49;
string target = args.Length > 0 ? args[0] : Path.Combine("data", "objects", "vehicles", "dropship", "dropship.glb");

// ---- The parts: each, what it hangs from, and where its pivot is measured from that ----
(string Name, int Parent, Vector3 Pivot)[] parts =
[
    ("hull", -1, Vector3.Zero),
    ("ramp", 0, new(0, 0, 4.5f)),
    ("engine left", 0, new(-4.6f, 2.2f, 0.2f)),
    ("engine right", 0, new(4.6f, 2.2f, 0.2f)),
    ("gear front left", 0, new(-1.5f, 0.2f, -2.6f)),
    ("gear front right", 0, new(1.5f, 0.2f, -2.6f)),
    ("gear rear left", 0, new(-1.5f, 0.2f, 3.4f)),
    ("gear rear right", 0, new(1.5f, 0.2f, 3.4f)),
];

// ---- The boxes, each part of one of those and measured from its pivot. Middle, size, and which paint. ----
(string Part, Vector3 Middle, Vector3 Size, int Paint)[] boxes =
[
    // The bay: a floor, two walls and a roof, open at the back where the ramp is.
    ("hull", new(0, -0.15f, 1), new(3.6f, 0.3f, 7), 1),
    ("hull", new(-1.95f, 1.1f, 1), new(0.3f, 2.8f, 7), 0),
    ("hull", new(1.95f, 1.1f, 1), new(0.3f, 2.8f, 7), 0),
    ("hull", new(0, 2.35f, 1), new(4.2f, 0.3f, 7), 0),
    // The cockpit, which closes the front of the bay, and the nose.
    ("hull", new(0, 0.95f, -4), new(3.4f, 2.5f, 3), 0),
    ("hull", new(0, 0.6f, -6.4f), new(1.8f, 1.2f, 1.8f), 0),
    ("hull", new(0, 1.7f, -5.2f), new(2.2f, 0.7f, 0.6f), 2),
    // Wings and a tail.
    ("hull", new(-3.3f, 2.2f, 0.2f), new(2.4f, 0.3f, 3), 0),
    ("hull", new(3.3f, 2.2f, 0.2f), new(2.4f, 0.3f, 3), 0),
    ("hull", new(0, 3.3f, 3.6f), new(0.3f, 1.6f, 1.8f), 2),
    // The ramp stands shut across the back of the bay, and hinges at its foot.
    ("ramp", new(0, 1.2f, 0.1f), new(3.6f, 2.4f, 0.2f), 1),
    ("ramp", new(0, 1.2f, 0.22f), new(3.6f, 0.3f, 0.05f), 2),
    // The engines, with a darker end where the thrust comes out.
    ("engine left", new(0, 0, 0), new(1.6f, 1.4f, 3.2f), 0),
    ("engine left", new(0, 0, 1.7f), new(1.2f, 1, 0.3f), 3),
    ("engine right", new(0, 0, 0), new(1.6f, 1.4f, 3.2f), 0),
    ("engine right", new(0, 0, 1.7f), new(1.2f, 1, 0.3f), 3),
    // The legs, tucked up beside the hull until the clip lowers them.
    ("gear front left", new(0, -0.1f, 0), new(0.4f, 0.9f, 0.4f), 3),
    ("gear front right", new(0, -0.1f, 0), new(0.4f, 0.9f, 0.4f), 3),
    ("gear rear left", new(0, -0.1f, 0), new(0.4f, 0.9f, 0.4f), 3),
    ("gear rear right", new(0, -0.1f, 0), new(0.4f, 0.9f, 0.4f), 3),
    // Three lamps along the roof of the bay, and a light on the end of each wing. These glow.
    ("hull", new(0, 2.17f, -1), new(0.5f, 0.06f, 0.5f), 4),
    ("hull", new(0, 2.17f, 1), new(0.5f, 0.06f, 0.5f), 4),
    ("hull", new(0, 2.17f, 3), new(0.5f, 0.06f, 0.5f), 4),
    ("hull", new(-4.5f, 2.38f, -1.3f), new(0.2f, 0.08f, 0.2f), 5),
    ("hull", new(4.5f, 2.38f, -1.3f), new(0.2f, 0.08f, 0.2f), 6),
];
// The last three glow: glTF's emissive color, which the importer turns into the material's emission color.
(string Name, Vector3 Color, bool Glows)[] paints =
[
    ("hull", new(0.32f, 0.36f, 0.3f), false), ("deck", new(0.45f, 0.47f, 0.5f), false), ("stripe", new(0.95f, 0.6f, 0.15f), false),
    ("dark", new(0.12f, 0.13f, 0.15f), false),
    ("lamp", new(1, 0.87f, 0.72f), true), ("port light", new(1, 0.15f, 0.1f), true), ("starboard light", new(0.15f, 1, 0.25f), true),
];

int Part(string name) => Array.FindIndex(parts, part => part.Name == name);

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

// One mesh for each part, with a piece for each paint it uses. Every box has flat sides.
var meshes = new List<string>();
foreach ((string name, _, _) in parts)
{
    var pieces = new List<string>();
    for (int paint = 0; paint < paints.Length; paint++)
    {
        var places = new List<Vector3>();
        var normals = new List<Vector3>();
        var corners = new List<ushort>();
        foreach ((_, Vector3 middle, Vector3 size, _) in boxes.Where(box => box.Part == name && box.Paint == paint))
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

        if (places.Count == 0)
        {
            continue;
        }

        Vector3 low = places.Aggregate(Vector3.Min), high = places.Aggregate(Vector3.Max);
        int position = Add<Vector3>(CollectionsMarshal.AsSpan(places), "VEC3", 5126, places.Count, $",\"min\":{V(low)},\"max\":{V(high)}");
        int normal = Add<Vector3>(CollectionsMarshal.AsSpan(normals), "VEC3", 5126, normals.Count);
        int index = Add<ushort>(CollectionsMarshal.AsSpan(corners), "SCALAR", 5123, corners.Count);
        pieces.Add($"{{\"attributes\":{{\"POSITION\":{position},\"NORMAL\":{normal}}},\"indices\":{index},\"material\":{paint}}}");
    }

    meshes.Add($"{{\"name\":\"{name}\",\"primitives\":[{string.Join(',', pieces)}]}}");
}

var nodes = parts.Select((part, index) =>
{
    var children = Enumerable.Range(0, parts.Length).Where(other => parts[other].Parent == index).ToList();
    return $"{{\"name\":\"{part.Name}\",\"mesh\":{index},\"translation\":{V(part.Pivot)}{(children.Count > 0 ? $",\"children\":[{string.Join(',', children)}]" : "")}}}";
}).ToList();

// The one clip, from flying to landed. Over its first half the legs come down and the engines turn to point their
// thrust at the ground, and then the ramp swings down behind. How fast any of it happens is the engine's business.
float[] times = [.. Enumerable.Range(0, Frames).Select(frame => frame / Rate)];
int time = Add<float>(times, "SCALAR", 5126, Frames, $",\"min\":[0],\"max\":[{N(times[^1])}]");
var samplers = new List<string>();
var channels = new List<string>();
static float Share(int frame, int from, int to) => Math.Clamp((frame - from) / (float)(to - from), 0, 1);
void Turn(string part, float degrees, int from, int to)
{
    Quaternion[] turns = [.. Enumerable.Range(0, Frames).Select(frame =>
        Quaternion.CreateFromAxisAngle(Vector3.UnitX, degrees * MathF.PI / 180 * Share(frame, from, to)))];
    int turn = Add<Quaternion>(turns, "VEC4", 5126, Frames);
    channels.Add($"{{\"sampler\":{samplers.Count},\"target\":{{\"node\":{Part(part)},\"path\":\"rotation\"}}}}");
    samplers.Add($"{{\"input\":{time},\"output\":{turn}}}");
}

void Lower(string part, float by, int from, int to)
{
    Vector3[] places = [.. Enumerable.Range(0, Frames).Select(frame => parts[Part(part)].Pivot - new Vector3(0, by * Share(frame, from, to), 0))];
    int place = Add<Vector3>(places, "VEC3", 5126, Frames);
    channels.Add($"{{\"sampler\":{samplers.Count},\"target\":{{\"node\":{Part(part)},\"path\":\"translation\"}}}}");
    samplers.Add($"{{\"input\":{time},\"output\":{place}}}");
}

foreach (string gear in (string[])["gear front left", "gear front right", "gear rear left", "gear rear right"])
{
    Lower(gear, 0.6f, 0, 24);
}

Turn("engine left", 90, 0, 24);
Turn("engine right", 90, 0, 24);
Turn("ramp", 112, 24, 48);

while (data.Count % 4 != 0)
{
    data.Add(0);
}

string materials = string.Join(',', paints.Select(paint =>
    $"{{\"name\":\"{paint.Name}\",\"pbrMetallicRoughness\":{{\"baseColorFactor\":[{N(MathF.Pow(paint.Color.X, 2.2f))},{N(MathF.Pow(paint.Color.Y, 2.2f))},{N(MathF.Pow(paint.Color.Z, 2.2f))},1],\"metallicFactor\":0,\"roughnessFactor\":1}}"
    + (paint.Glows ? $",\"emissiveFactor\":[{N(MathF.Pow(paint.Color.X, 2.2f))},{N(MathF.Pow(paint.Color.Y, 2.2f))},{N(MathF.Pow(paint.Color.Z, 2.2f))}]" : "") + "}"));
string json = $"{{\"asset\":{{\"version\":\"2.0\",\"generator\":\"Ring Engine make-dropship\"}},\"scene\":0,\"scenes\":[{{\"nodes\":[0]}}],"
    + $"\"nodes\":[{string.Join(',', nodes)}],\"meshes\":[{string.Join(',', meshes)}],"
    + $"\"materials\":[{materials}],\"animations\":[{{\"name\":\"landing\",\"samplers\":[{string.Join(',', samplers)}],\"channels\":[{string.Join(',', channels)}]}}],"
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

Console.WriteLine($"wrote {target}: {parts.Length} parts, {boxes.Length} boxes, 1 clip");
