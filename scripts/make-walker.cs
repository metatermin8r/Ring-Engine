// Makes the walker: a machine big enough to fight on, which walks a path through a level
// on four legs. It is a stand-in, built by recipe like the lift, so that the repository has
// a giant without anyone's artwork in it.
//
//   dotnet run scripts/make-walker.cs
//   dotnet run --project src/Tool -- import-model data/objects/machines/walker/walker.glb
//   dotnet run --project src/Tool -- import-animations data/objects/machines/walker/walker.glb
//
// Its first clip is named "device position", as Halo names a machine's: the first frame is
// where it is placed and the last is the end of its walk. The clip moves and turns the
// model's first bone, the hull, and as in Halo that is what the machine itself goes by:
// the importer notes where the bone goes and how it turns, and the walker does the same.
// It walks 24 meters ahead, a quarter turn to its right on a circle of 12 meters, and 14
// meters on. Each leg lifts and comes down again as it goes, straight up and down, so that
// it stays over the box that the machine's tag makes solid for it. A second clip, "walk on",
// is ten meters straight ahead: a track that a script can send it along afterwards.
//
// A leg is three bones: a thigh from the hull to a knee, a shin from the knee to an ankle,
// and a foot. The knee sits a little towards the middle of the hull, so the leg is bent
// before anything bends it. Each foot carries a marker whose name starts with "foot". When
// the machine kneels, the engine keeps those markers on the ground and bends the two bones
// above each, which folds the legs in under the hull.
//
// The hull is 6 meters wide, 1 thick and 9 long, made around its middle, which is where a
// machine is placed. Its top is the deck. Running it again writes the same file.
// Everything is in meters.
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

const float Rate = 30;
const int Frames = 181;
const float Ahead = 24;
const float Circle = 12;
const float On = 14;
const float OnAgain = 10;
const float Stride = 6;
const float Lift = 0.5f;
string target = args.Length > 0 ? args[0] : Path.Combine("data", "objects", "machines", "walker", "walker.glb");

// ---- The skeleton: each bone, what it hangs from, and where it is measured from that ----
// A leg hangs 3.5 m from the underside of the hull. Its ankle is 0.2 m off the ground, and its knee is half way down
// and 0.4 m towards the middle of the hull.
const float HipHeight = -0.5f;
const float KneeDrop = 1.65f;
const float KneeIn = 0.4f;
const float FootHeight = 0.2f;
(string Name, float X, float Z)[] legs =
[
    ("leg_front_left", -2.4f, -3.4f), ("leg_front_right", 2.4f, -3.4f), ("leg_back_left", -2.4f, 3.4f), ("leg_back_right", 2.4f, 3.4f),
];
var bones = new List<(string Name, int Parent, Vector3 Offset)> { ("hull", -1, Vector3.Zero) };
foreach ((string leg, float x, float z) in legs)
{
    // The thigh keeps the name the whole leg had, so the clips that lift it still do.
    float inward = z < 0 ? KneeIn : -KneeIn;
    bones.Add((leg, 0, new Vector3(x, HipHeight, z)));
    bones.Add((leg + "_shin", bones.Count - 1, new Vector3(0, -KneeDrop, inward)));
    bones.Add((leg + "_foot", bones.Count - 1, new Vector3(0, -KneeDrop, -inward)));
}

// ---- The boxes, each carried by one bone. Middle, size, how it is turned, and which paint. ----
var boxes = new List<(string Bone, Vector3 Middle, Vector3 Size, Quaternion Turn, int Paint)>
{
    ("hull", new(0, 0, 0), new(6, 1, 9), Quaternion.Identity, 0),
    ("hull", new(0, 0.48f, 0), new(5.4f, 0.06f, 8.4f), Quaternion.Identity, 1),
    ("hull", new(-2.85f, 0.48f, 0), new(0.3f, 0.06f, 9), Quaternion.Identity, 2),
    ("hull", new(2.85f, 0.48f, 0), new(0.3f, 0.06f, 9), Quaternion.Identity, 2),
    ("hull", new(0, 0.48f, -4.35f), new(5.4f, 0.06f, 0.3f), Quaternion.Identity, 2),
    ("hull", new(0, 0.48f, 4.35f), new(5.4f, 0.06f, 0.3f), Quaternion.Identity, 2),
    ("hull", new(0, -0.9f, 0), new(3, 0.8f, 5), Quaternion.Identity, 0),
};
(string Name, Vector3 Color)[] paints = [("hull_metal", new(0.24f, 0.22f, 0.3f)), ("deck_metal", new(0.4f, 0.38f, 0.48f)), ("stripe", new(0.75f, 0.3f, 0.85f))];

int Bone(string name) => bones.FindIndex(bone => bone.Name == name);
Vector3 Rest(int bone) => bones[bone].Parent < 0 ? bones[bone].Offset : bones[bone].Offset + Rest(bones[bone].Parent);

// A beam from one place to another: a box as long as the way between them, turned to lie along it. The legs only
// lean forwards and back, so the turn is about the axis that runs across the hull.
void Beam(string bone, Vector3 from, Vector3 to, float thick, int paint)
{
    Vector3 along = to - from;
    boxes.Add((bone, (from + to) / 2, new Vector3(thick, along.Length(), thick), Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.Atan2(along.Z, along.Y)), paint));
}

foreach ((string leg, _, _) in legs)
{
    Vector3 hip = Rest(Bone(leg)), knee = Rest(Bone(leg + "_shin")), ankle = Rest(Bone(leg + "_foot"));
    Beam(leg, hip, knee, 0.6f, 0);
    Beam(leg + "_shin", knee, ankle, 0.5f, 0);
    boxes.Add((leg + "_shin", knee, new Vector3(0.7f, 0.7f, 0.7f), Quaternion.Identity, 2));
    // The foot is a pad from the ground to a little above the ankle.
    boxes.Add((leg + "_foot", ankle + new Vector3(0, (0.15f - FootHeight) / 2, 0), new Vector3(1, 0.15f + FootHeight, 1), Quaternion.Identity, 0));
}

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
    foreach ((string bone, Vector3 middle, Vector3 size, Quaternion turn, _) in boxes.Where(box => box.Paint == paint))
    {
        foreach (Vector3 side in (Vector3[])[Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ])
        {
            // Two directions along the side, chosen so that its corners go round counter-clockwise from outside.
            Vector3 across = MathF.Abs(side.Y) > 0.5f ? Vector3.UnitZ * side.Y : Vector3.UnitY;
            Vector3 along = Vector3.Cross(across, side);
            ushort first = (ushort)places.Count;
            foreach ((int a, int b) in ((int, int)[])[(-1, -1), (1, -1), (1, 1), (-1, 1)])
            {
                places.Add(middle + Vector3.Transform((side + along * a + across * b) * size / 2, turn));
                normals.Add(Vector3.Transform(side, turn));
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
int bind = Add<float>(binds, "MAT4", 5126, bones.Count);

// After the bones come the model itself, and then a marker under each foot: a node whose name starts with #, where
// the foot meets the ground.
int body = bones.Count;
int Marker(string leg) => body + 1 + Array.FindIndex(legs, other => other.Name == leg);
var nodes = bones.Select((bone, index) =>
{
    var children = Enumerable.Range(0, bones.Count).Where(other => bones[other].Parent == index).ToList();
    if (bone.Name.EndsWith("_foot"))
    {
        children.Add(Marker(bone.Name[..^"_foot".Length]));
    }

    return $"{{\"name\":\"{bone.Name}\",\"translation\":{V(bone.Offset)}{(children.Count > 0 ? $",\"children\":[{string.Join(',', children)}]" : "")}}}";
}).ToList();
nodes.Add("{\"name\":\"walker\",\"mesh\":0,\"skin\":0}");
foreach ((string leg, _, _) in legs)
{
    nodes.Add($"{{\"name\":\"#foot{leg["leg".Length..]}\",\"translation\":{V(new Vector3(0, -FootHeight, 0))}}}");
}

// The one clip. The hull goes along its path at an even pace and faces the way it is going: ahead, round a
// quarter of a circle to its right, and on. How it eases is the engine's business. Each leg lifts straight
// up and comes down, once for every stride it covers, and the two on one diagonal lift together.
float[] times = [.. Enumerable.Range(0, Frames).Select(frame => frame / Rate)];
int time = Add<float>(times, "SCALAR", 5126, Frames, $",\"min\":[0],\"max\":[{N(times[^1])}]");
var samplers = new List<string>();
var channels = new List<string>();
float bend = Circle * MathF.PI / 2;
float whole = Ahead + bend + On;
(Vector3 Place, float Yaw) At(float gone)
{
    if (gone <= Ahead)
    {
        return (new Vector3(0, 0, -gone), 0);
    }

    if (gone <= Ahead + bend)
    {
        float round = (gone - Ahead) / Circle;
        return (new Vector3(Circle, 0, -Ahead) + Circle * new Vector3(-MathF.Cos(round), 0, -MathF.Sin(round)), -round);
    }

    return (new Vector3(Circle + (gone - Ahead - bend), 0, -Ahead - Circle), -MathF.PI / 2);
}

void Track<T>(T[] values, string type, int bone, string path) where T : struct
{
    int output = Add<T>(values, type, 5126, Frames);
    channels.Add($"{{\"sampler\":{samplers.Count},\"target\":{{\"node\":{bone},\"path\":\"{path}\"}}}}");
    samplers.Add($"{{\"input\":{time},\"output\":{output}}}");
}

// Writes one clip: the hull along a way of some length, and the legs lifting as it goes.
var clipsWritten = new List<string>();
void Clip(string name, float length, Func<float, (Vector3 Place, float Yaw)> way)
{
    samplers.Clear();
    channels.Clear();
    Track<Vector3>([.. Enumerable.Range(0, Frames).Select(frame => way(length * frame / (Frames - 1f)).Place)], "VEC3", Bone("hull"), "translation");
    Track<Quaternion>(
        [.. Enumerable.Range(0, Frames).Select(frame => Quaternion.CreateFromYawPitchRoll(way(length * frame / (Frames - 1f)).Yaw, 0, 0))],
        "VEC4", Bone("hull"), "rotation");
    foreach ((string leg, float lead) in ((string, float)[])[("leg_front_left", 0), ("leg_back_right", 0), ("leg_front_right", MathF.PI), ("leg_back_left", MathF.PI)])
    {
        Track<Vector3>(
            [.. Enumerable.Range(0, Frames).Select(frame =>
                bones[Bone(leg)].Offset + new Vector3(0, Lift * MathF.Max(MathF.Sin(length * frame / (Frames - 1f) / Stride * MathF.Tau + lead), 0), 0))],
            "VEC3", Bone(leg), "translation");
    }

    clipsWritten.Add($"{{\"name\":\"{name}\",\"samplers\":[{string.Join(',', samplers)}],\"channels\":[{string.Join(',', channels)}]}}");
}

// The walk it is placed to make, and a second, shorter one: straight on from wherever it stands. A script can have it
// go by the second once the first is done, as Halo's position tracks allow.
Clip("device position", whole, At);
Clip("walk on", OnAgain, gone => (new Vector3(0, 0, -gone), 0));

while (data.Count % 4 != 0)
{
    data.Add(0);
}

string materials = string.Join(',', paints.Select(paint =>
    $"{{\"name\":\"{paint.Name}\",\"pbrMetallicRoughness\":{{\"baseColorFactor\":[{N(MathF.Pow(paint.Color.X, 2.2f))},{N(MathF.Pow(paint.Color.Y, 2.2f))},{N(MathF.Pow(paint.Color.Z, 2.2f))},1],\"metallicFactor\":0}}}}"));
string json = $"{{\"asset\":{{\"version\":\"2.0\",\"generator\":\"Ring Engine make-walker\"}},\"scene\":0,\"scenes\":[{{\"nodes\":[0,{body}]}}],"
    + $"\"nodes\":[{string.Join(',', nodes)}],\"meshes\":[{{\"name\":\"walker\",\"primitives\":[{string.Join(',', parts)}]}}],"
    + $"\"skins\":[{{\"joints\":[{string.Join(',', Enumerable.Range(0, bones.Count))}],\"inverseBindMatrices\":{bind}}}],"
    + $"\"materials\":[{materials}],\"animations\":[{string.Join(',', clipsWritten)}],"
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

Console.WriteLine($"wrote {target}: {bones.Count} bones, {boxes.Count} boxes, {clipsWritten.Count} clips");
