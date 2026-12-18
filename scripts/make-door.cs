// Makes the demo's door: a frame with two leaves that slide apart. It is a stand-in,
// built by recipe like the basic trooper, so that the repository has a machine that
// moves without anyone's artwork in it.
//
//   dotnet run scripts/make-door.cs
//   dotnet run --project src/Tool -- import-model data/objects/machines/door/door.glb
//   dotnet run --project src/Tool -- import-animations data/objects/machines/door/door.glb
//
// Its one clip is named "device position", as Halo names a machine's: the first frame is
// shut and the last is open. The engine looks it up by how open the door is, and never
// plays it. The model is made around its middle, which is where a machine is placed, and
// the doorway it fills is 2.4 meters wide and 2.6 high. Running it again writes the same
// file. Everything is in meters.
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

const float Rate = 30;
const int Frames = 11;
const float Slide = 1.15f;
string target = args.Length > 0 ? args[0] : Path.Combine("data", "objects", "machines", "door", "door.glb");

// ---- The skeleton: each bone, what it hangs from, and where it is measured from that ----
(string Name, int Parent, Vector3 Offset)[] bones =
[
    ("frame", -1, Vector3.Zero),
    ("left leaf", 0, new(-0.6f, 0, 0)),
    ("right leaf", 0, new(0.6f, 0, 0)),
];

// ---- The boxes, each carried by one bone. Middle, size, and which paint. ----
(string Bone, Vector3 Middle, Vector3 Size, int Paint)[] boxes =
[
    ("frame", new(-1.3f, 0.05f, 0), new(0.2f, 2.7f, 0.32f), 0),
    ("frame", new(1.3f, 0.05f, 0), new(0.2f, 2.7f, 0.32f), 0),
    ("frame", new(0, 1.4f, 0), new(2.8f, 0.2f, 0.32f), 0),
    ("left leaf", new(-0.6f, 0, 0), new(1.2f, 2.6f, 0.12f), 1),
    ("right leaf", new(0.6f, 0, 0), new(1.2f, 2.6f, 0.12f), 1),
    ("left leaf", new(-0.6f, 0.1f, 0), new(1.2f, 0.14f, 0.14f), 2),
    ("right leaf", new(0.6f, 0.1f, 0), new(1.2f, 0.14f, 0.14f), 2),
];
(string Name, Vector3 Color)[] paints = [("frame", new(0.2f, 0.21f, 0.24f)), ("leaf", new(0.42f, 0.47f, 0.54f)), ("stripe", new(0.95f, 0.6f, 0.15f))];

int Bone(string name) => Array.FindIndex(bones, bone => bone.Name == name);
Vector3 Rest(int bone) => bones[bone].Parent < 0 ? bones[bone].Offset : bones[bone].Offset + Rest(bones[bone].Parent);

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
    var carried = new List<byte>();
    var shares = new List<float>();
    var corners = new List<ushort>();
    foreach ((string bone, Vector3 middle, Vector3 size, _) in boxes.Where(box => box.Paint == paint))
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
                carried.AddRange([(byte)Bone(bone), 0, 0, 0]);
                shares.AddRange([1, 0, 0, 0]);
            }

            corners.AddRange([first, (ushort)(first + 1), (ushort)(first + 2), first, (ushort)(first + 2), (ushort)(first + 3)]);
        }
    }

    Vector3 low = places.Aggregate(Vector3.Min), high = places.Aggregate(Vector3.Max);
    int position = Add<Vector3>(CollectionsMarshal.AsSpan(places), "VEC3", 5126, places.Count, $",\"min\":{V(low)},\"max\":{V(high)}");
    int normal = Add<Vector3>(CollectionsMarshal.AsSpan(normals), "VEC3", 5126, normals.Count);
    int joint = Add<byte>(CollectionsMarshal.AsSpan(carried), "VEC4", 5121, places.Count);
    int weight = Add<float>(CollectionsMarshal.AsSpan(shares), "VEC4", 5126, places.Count);
    int index = Add<ushort>(CollectionsMarshal.AsSpan(corners), "SCALAR", 5123, corners.Count);
    parts.Add($"{{\"attributes\":{{\"POSITION\":{position},\"NORMAL\":{normal},\"JOINTS_0\":{joint},\"WEIGHTS_0\":{weight}}},\"indices\":{index},\"material\":{paint}}}");
}

// What takes a corner to each bone: back by wherever the bone is, since no bone is turned at rest.
float[] binds = [.. bones.SelectMany((_, bone) => (float[])[1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, -Rest(bone).X, -Rest(bone).Y, -Rest(bone).Z, 1])];
int bind = Add<float>(binds, "MAT4", 5126, bones.Length);
int body = bones.Length;
var nodes = bones.Select((bone, index) =>
{
    var children = Enumerable.Range(0, bones.Length).Where(other => bones[other].Parent == index).ToList();
    return $"{{\"name\":\"{bone.Name}\",\"translation\":{V(bone.Offset)}{(children.Count > 0 ? $",\"children\":[{string.Join(',', children)}]" : "")}}}";
}).ToList();
nodes.Add("{\"name\":\"door\",\"mesh\":0,\"skin\":0}");

// The one clip: each leaf slides away from the middle, evenly. How it eases is the engine's business.
float[] times = [.. Enumerable.Range(0, Frames).Select(frame => frame / Rate)];
int time = Add<float>(times, "SCALAR", 5126, Frames, $",\"min\":[0],\"max\":[{N(times[^1])}]");
var samplers = new List<string>();
var channels = new List<string>();
foreach ((string leaf, float way) in ((string, float)[])[("left leaf", -1), ("right leaf", 1)])
{
    Vector3[] slides = [.. Enumerable.Range(0, Frames).Select(frame => bones[Bone(leaf)].Offset + new Vector3(way * Slide * frame / (Frames - 1), 0, 0))];
    int slide = Add<Vector3>(slides, "VEC3", 5126, Frames);
    channels.Add($"{{\"sampler\":{samplers.Count},\"target\":{{\"node\":{Bone(leaf)},\"path\":\"translation\"}}}}");
    samplers.Add($"{{\"input\":{time},\"output\":{slide}}}");
}

while (data.Count % 4 != 0)
{
    data.Add(0);
}

string materials = string.Join(',', paints.Select(paint =>
    $"{{\"name\":\"{paint.Name}\",\"pbrMetallicRoughness\":{{\"baseColorFactor\":[{N(MathF.Pow(paint.Color.X, 2.2f))},{N(MathF.Pow(paint.Color.Y, 2.2f))},{N(MathF.Pow(paint.Color.Z, 2.2f))},1],\"metallicFactor\":0}}}}"));
string json = $"{{\"asset\":{{\"version\":\"2.0\",\"generator\":\"Ring Engine make-door\"}},\"scene\":0,\"scenes\":[{{\"nodes\":[0,{body}]}}],"
    + $"\"nodes\":[{string.Join(',', nodes)}],\"meshes\":[{{\"name\":\"door\",\"primitives\":[{string.Join(',', parts)}]}}],"
    + $"\"skins\":[{{\"joints\":[{string.Join(',', Enumerable.Range(0, bones.Length))}],\"inverseBindMatrices\":{bind}}}],"
    + $"\"materials\":[{materials}],\"animations\":[{{\"name\":\"device position\",\"samplers\":[{string.Join(',', samplers)}],\"channels\":[{string.Join(',', channels)}]}}],"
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

Console.WriteLine($"wrote {target}: {bones.Length} bones, {boxes.Length} boxes, 1 clip");
