// Makes the yard's lift: a deck with a striped edge that rises and leans over as it goes.
// It is a stand-in, built by recipe like the door, so that the repository has a platform
// that follows a clip without anyone's artwork in it.
//
//   dotnet run scripts/make-lift.cs
//   dotnet run --project src/Tool -- import-model data/objects/machines/lift/lift.glb
//   dotnet run --project src/Tool -- import-animations data/objects/machines/lift/lift.glb
//
// Its one clip is named "device position", as Halo names a machine's: the first frame is
// shut and the last is open. It moves the model's first bone, and as in Halo that is what
// the platform itself travels by: the importer notes where the bone goes, and the lift
// goes there. The deck is 3 meters square and 0.3 thick, made around its middle, which is
// where a machine is placed. Running it again writes the same file. Everything is in meters.
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

const float Rate = 30;
const int Frames = 31;
const float Rise = 4;
const float Lean = -2;
string target = args.Length > 0 ? args[0] : Path.Combine("data", "objects", "machines", "lift", "lift.glb");

// ---- The skeleton: each bone, what it hangs from, and where it is measured from that ----
(string Name, int Parent, Vector3 Offset)[] bones =
[
    ("deck", -1, Vector3.Zero),
];

// ---- The boxes, each carried by one bone. Middle, size, and which paint. ----
(string Bone, Vector3 Middle, Vector3 Size, int Paint)[] boxes =
[
    ("deck", new(0, 0, 0), new(3, 0.3f, 3), 0),
    ("deck", new(0, 0.13f, 0), new(2.6f, 0.06f, 2.6f), 1),
    ("deck", new(-1.4f, 0.13f, 0), new(0.2f, 0.06f, 3), 2),
    ("deck", new(1.4f, 0.13f, 0), new(0.2f, 0.06f, 3), 2),
    ("deck", new(0, 0.13f, -1.4f), new(2.6f, 0.06f, 0.2f), 2),
    ("deck", new(0, 0.13f, 1.4f), new(2.6f, 0.06f, 0.2f), 2),
];
(string Name, Vector3 Color)[] paints = [("frame", new(0.2f, 0.21f, 0.24f)), ("deck", new(0.42f, 0.47f, 0.54f)), ("stripe", new(0.95f, 0.6f, 0.15f))];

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
nodes.Add("{\"name\":\"lift\",\"mesh\":0,\"skin\":0}");

// The one clip: the deck goes up evenly, and leans over more and more as it goes. How it eases is the engine's business.
float[] times = [.. Enumerable.Range(0, Frames).Select(frame => frame / Rate)];
int time = Add<float>(times, "SCALAR", 5126, Frames, $",\"min\":[0],\"max\":[{N(times[^1])}]");
var samplers = new List<string>();
var channels = new List<string>();
Vector3[] climbs = [.. Enumerable.Range(0, Frames).Select(frame =>
{
    float along = frame / (Frames - 1f);
    return new Vector3(Lean * along * along, Rise * along, 0);
})];
int climb = Add<Vector3>(climbs, "VEC3", 5126, Frames);
channels.Add($"{{\"sampler\":0,\"target\":{{\"node\":{Bone("deck")},\"path\":\"translation\"}}}}");
samplers.Add($"{{\"input\":{time},\"output\":{climb}}}");

while (data.Count % 4 != 0)
{
    data.Add(0);
}

string materials = string.Join(',', paints.Select(paint =>
    $"{{\"name\":\"{paint.Name}\",\"pbrMetallicRoughness\":{{\"baseColorFactor\":[{N(MathF.Pow(paint.Color.X, 2.2f))},{N(MathF.Pow(paint.Color.Y, 2.2f))},{N(MathF.Pow(paint.Color.Z, 2.2f))},1],\"metallicFactor\":0}}}}"));
string json = $"{{\"asset\":{{\"version\":\"2.0\",\"generator\":\"Ring Engine make-lift\"}},\"scene\":0,\"scenes\":[{{\"nodes\":[0,{body}]}}],"
    + $"\"nodes\":[{string.Join(',', nodes)}],\"meshes\":[{{\"name\":\"lift\",\"primitives\":[{string.Join(',', parts)}]}}],"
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
