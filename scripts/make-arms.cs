// Makes the basic first-person arms: two arms of boxes, and for the rifle and the pistol
// the clips that move them. Like the trooper they are a stand-in built by recipe, so that
// the repository shows first person without anyone's artwork in it.
//
//   dotnet run scripts/make-arms.cs
//   dotnet run --project src/Tool -- import-model data/objects/characters/trooper/arms.glb
//   dotnet run --project src/Tool -- import-animations data/objects/weapons/rifle/first_person.glb
//   dotnet run --project src/Tool -- import-animations data/objects/weapons/pistol/first_person.glb
//
// As in Halo, the arms are one model and each weapon has its own clips for them. The
// eye is at the origin, looking along -Z, which is the engine's forward. Each weapon's
// file holds the arms again, so that it can be opened in Blender by itself. Running this
// again writes the same files. Everything is in meters.
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

const float Rate = 30;
const float UpperLength = 0.34f;
const float ForeLength = 0.34f;
string data = args.Length > 0 ? args[0] : "data";

// ---- The skeleton. At rest the arms hang straight down from the shoulders. ----
// The shoulders are farther forward than a person's, as first-person arms usually are: only
// the forearms and hands are ever seen, and this is what lets both hands reach a long weapon.
(string Name, int Parent, Vector3 Offset)[] bones =
[
    ("root", -1, Vector3.Zero),
    ("r upperarm", 0, new(0.2f, -0.22f, -0.15f)), ("r forearm", 1, new(0, -UpperLength, 0)), ("r hand", 2, new(0, -ForeLength, 0)),
    ("l upperarm", 0, new(-0.2f, -0.22f, -0.15f)), ("l forearm", 4, new(0, -UpperLength, 0)), ("l hand", 5, new(0, -ForeLength, 0)),
];
int Bone(string name) => Array.FindIndex(bones, bone => bone.Name == name);
Vector3 Rest(int bone) => bone < 0 ? Vector3.Zero : bones[bone].Offset + Rest(bones[bone].Parent);

// Where a hand's middle is, measured from its wrist. The marker a weapon is held at is here.
Vector3 palm = new(0, -0.05f, 0);

// ---- The boxes, each carried by one bone. Middle, measured from that bone, then size and paint. ----
(string Bone, Vector3 Middle, Vector3 Size, int Paint)[] boxes =
[
    ("r upperarm", new(0, -UpperLength / 2, 0), new(0.11f, UpperLength, 0.12f), 1), ("l upperarm", new(0, -UpperLength / 2, 0), new(0.11f, UpperLength, 0.12f), 1),
    ("r forearm", new(0, -ForeLength / 2, 0), new(0.1f, ForeLength, 0.11f), 0), ("l forearm", new(0, -ForeLength / 2, 0), new(0.1f, ForeLength, 0.11f), 0),
    ("r hand", palm, new(0.09f, 0.1f, 0.1f), 1), ("l hand", palm, new(0.09f, 0.1f, 0.1f), 1),
];
(string Name, Vector3 Color)[] paints = [("armor", new(0.3f, 0.37f, 0.27f)), ("suit", new(0.12f, 0.13f, 0.15f))];

// ---- Poses ----
// The turn that takes a limb hanging straight down to pointing some way.
static Quaternion Point(Vector3 way)
{
    way = Vector3.Normalize(way);
    Vector3 axis = Vector3.Cross(-Vector3.UnitY, way);
    return axis.Length() < 1e-5f ? Quaternion.Identity
        : Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.Acos(Math.Clamp(Vector3.Dot(-Vector3.UnitY, way), -1, 1)));
}

// Tipping something up by some degrees, about the line that runs from left to right.
static Quaternion Tip(float degrees) => Quaternion.CreateFromAxisAngle(Vector3.UnitX, degrees * MathF.PI / 180);

// An arm whose wrist is at some place, with the elbow hanging down and out to its side, and
// the hand turned some way whatever the arm is doing. Too far, and the arm points at it straight.
void Reach(Dictionary<string, Quaternion> pose, string side, Vector3 wrist, Quaternion hand)
{
    Vector3 shoulder = Rest(Bone(side + " upperarm"));
    Vector3 to = wrist - shoulder;
    float far = Math.Min(to.Length(), UpperLength + ForeLength - 0.001f);
    Vector3 along = Vector3.Normalize(to);
    float part = (UpperLength * UpperLength - ForeLength * ForeLength + far * far) / (2 * far);
    Vector3 down = new(side == "r" ? 0.55f : -0.55f, -1, 0.25f);
    Vector3 out_ = Vector3.Normalize(down - along * Vector3.Dot(down, along));
    Vector3 elbow = shoulder + along * part + out_ * MathF.Sqrt(Math.Max(UpperLength * UpperLength - part * part, 0));
    Quaternion upper = Point(elbow - shoulder);
    Quaternion fore = Point(shoulder + along * far - elbow);

    // Each turn is measured from the bone above, so what the bone above did is taken off first.
    pose[side + " upperarm"] = upper;
    pose[side + " forearm"] = Quaternion.Concatenate(fore, Quaternion.Inverse(upper));
    pose[side + " hand"] = Quaternion.Concatenate(hand, Quaternion.Inverse(fore));
}

// Both arms on a weapon. The weapon's middle is put where the engine has always drawn a
// held weapon, then moved and tipped. The right hand has its grip. The left hand is at a
// place measured from the weapon's middle, or part of the way to somewhere else.
Dictionary<string, Quaternion> Hold(Vector3 grip, Vector3 support, Vector3 move, float tip, Vector3? leftTo = null, float leftAway = 0)
{
    Vector3 middle = new Vector3(0.2f, -0.24f, -0.6f) + move;
    Quaternion turn = Tip(tip);
    var pose = new Dictionary<string, Quaternion>();

    // The marker is at the palm and the weapon's grip goes on it, so the wrist is a palm back from there.
    Reach(pose, "r", middle + Vector3.Transform(grip, turn) - Vector3.Transform(palm, turn), turn);
    Vector3 left = middle + Vector3.Transform(support, turn) - Vector3.Transform(palm, turn);
    Reach(pose, "l", Vector3.Lerp(left, leftTo ?? left, Math.Clamp(leftAway, 0, 1)), turn);
    return pose;
}

static float Wave(float part) => MathF.Sin(part * MathF.Tau);
static float Swell(float part) => MathF.Sin(part * MathF.PI);

// ---- The clips for one weapon. Each gives a pose for a part of the way through, from 0 to 1. ----
// grip: the weapon's grip marker. support: where the left hand goes. Both measured from the weapon's middle.
List<(string Name, int Frames, Func<float, Dictionary<string, Quaternion>> Pose)> MakeClips(Vector3 grip, Vector3 support, Vector3 magazine) =>
[
    // Breathing.
    ("first-person idle", 61, part => Hold(grip, support, new(0, 0.004f * Wave(part), 0), 0.4f * Wave(part))),

    // The sway of a run: side to side once, and down twice, for each pair of steps.
    ("first-person moving", 19, part => Hold(grip, support, new(0.014f * Wave(part), -0.012f * MathF.Abs(Wave(part)), 0), 0)),

    // The kick of one shot, as the engine used to do it in code.
    ("first-person fire-1", 5, part => Hold(grip, support, new(0, 0.006f * (1 - part), 0.05f * (1 - part)), 1.7f * (1 - part))),

    // The weapon dips and tips over, and the left hand goes to the magazine and back.
    ("first-person reload-full", 49, part =>
    {
        float dip = Math.Min(1, 4 * Math.Min(part, 1 - part));
        Vector3 at = new Vector3(0.2f, -0.24f, -0.6f) + new Vector3(0, -0.16f * dip, 0.05f * dip);
        return Hold(grip, support, new(0, -0.16f * dip, 0.05f * dip), -40 * dip, at + magazine + new Vector3(-0.1f, -0.2f, 0.1f), Swell(part) * 1.3f);
    }),

    // The left arm goes back out of sight, comes through, and returns to the weapon.
    ("first-person throw-grenade", 25, part =>
    {
        Vector3 back = new(-0.45f, 0.05f, 0.1f), through = new(-0.15f, -0.05f, -0.62f);
        Vector3 hand = part < 0.35f ? back : through;
        float away = part < 0.35f ? part / 0.35f : part < 0.6f ? 1 : 1 - (part - 0.6f) / 0.4f;
        if (part >= 0.35f && part < 0.6f)
        {
            hand = Vector3.Lerp(back, through, (part - 0.35f) / 0.25f);
        }

        return Hold(grip, support, new(0.02f * Swell(part), -0.05f * Swell(part), 0), -6 * Swell(part), hand, away);
    }),

    // Coming up from below into the hands.
    ("first-person ready", 13, part =>
    {
        float low = (1 - part) * (1 - part);
        return Hold(grip, support, new(0, -0.3f * low, 0.08f * low), -35 * low);
    }),
];

// ---- Writing a file: the arms, and any clips ----
static string N(float value) => value.ToString("R", CultureInfo.InvariantCulture);
static string V(Vector3 value) => $"[{N(value.X)},{N(value.Y)},{N(value.Z)}]";

void Write(string target, List<(string Name, int Frames, Func<float, Dictionary<string, Quaternion>> Pose)> clips)
{
    var bytes = new List<byte>();
    var views = new List<string>();
    var accessors = new List<string>();
    int Add<T>(ReadOnlySpan<T> values, string type, int componentType, int count, string extra = "") where T : struct
    {
        while (bytes.Count % 4 != 0)
        {
            bytes.Add(0);
        }

        ReadOnlySpan<byte> raw = MemoryMarshal.AsBytes(values);
        views.Add($"{{\"buffer\":0,\"byteOffset\":{bytes.Count},\"byteLength\":{raw.Length}}}");
        bytes.AddRange(raw);
        accessors.Add($"{{\"bufferView\":{views.Count - 1},\"componentType\":{componentType},\"count\":{count},\"type\":\"{type}\"{extra}}}");
        return accessors.Count - 1;
    }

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
            foreach (Vector3 out_ in (Vector3[])[Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ])
            {
                // Two directions along the side, chosen so that its corners go round counter-clockwise from outside.
                Vector3 across = MathF.Abs(out_.Y) > 0.5f ? Vector3.UnitZ * out_.Y : Vector3.UnitY;
                Vector3 along = Vector3.Cross(across, out_);
                ushort first = (ushort)places.Count;
                foreach ((int a, int b) in ((int, int)[])[(-1, -1), (1, -1), (1, 1), (-1, 1)])
                {
                    places.Add(Rest(Bone(bone)) + middle + (out_ + along * a + across * b) * size / 2);
                    normals.Add(out_);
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

    // The marker a weapon is held at: the right palm. Every clip turns the hand the way the
    // weapon is to point, so the marker needs no turn of its own.
    int marker = bones.Length;
    int body = bones.Length + 1;
    var nodes = bones.Select((bone, index) =>
    {
        var children = Enumerable.Range(0, bones.Length).Where(other => bones[other].Parent == index).ToList();
        if (bone.Name == "r hand")
        {
            children.Add(marker);
        }

        return $"{{\"name\":\"{bone.Name}\",\"translation\":{V(bone.Offset)}{(children.Count > 0 ? $",\"children\":[{string.Join(',', children)}]" : "")}}}";
    }).ToList();
    nodes.Add($"{{\"name\":\"#right hand\",\"translation\":{V(palm)}}}");
    nodes.Add("{\"name\":\"arms\",\"mesh\":0,\"skin\":0}");

    var animations = new List<string>();
    foreach ((string name, int frames, var pose) in clips)
    {
        float[] times = [.. Enumerable.Range(0, frames).Select(frame => frame / Rate)];
        int time = Add<float>(times, "SCALAR", 5126, frames, $",\"min\":[0],\"max\":[{N(times[^1])}]");
        var poses = Enumerable.Range(0, frames).Select(frame => pose(frames == 1 ? 0 : frame / (float)(frames - 1))).ToList();
        var samplers = new List<string>();
        var channels = new List<string>();
        foreach (string bone in poses[0].Keys)
        {
            Quaternion[] turns = [.. poses.Select(at => at[bone])];
            int turn = Add<Quaternion>(turns, "VEC4", 5126, frames);
            channels.Add($"{{\"sampler\":{samplers.Count},\"target\":{{\"node\":{Bone(bone)},\"path\":\"rotation\"}}}}");
            samplers.Add($"{{\"input\":{time},\"output\":{turn}}}");
        }

        animations.Add($"{{\"name\":\"{name}\",\"samplers\":[{string.Join(',', samplers)}],\"channels\":[{string.Join(',', channels)}]}}");
    }

    while (bytes.Count % 4 != 0)
    {
        bytes.Add(0);
    }

    string materials = string.Join(',', paints.Select(paint =>
        $"{{\"name\":\"{paint.Name}\",\"pbrMetallicRoughness\":{{\"baseColorFactor\":[{N(MathF.Pow(paint.Color.X, 2.2f))},{N(MathF.Pow(paint.Color.Y, 2.2f))},{N(MathF.Pow(paint.Color.Z, 2.2f))},1],\"metallicFactor\":0}}}}"));
    string json = $"{{\"asset\":{{\"version\":\"2.0\",\"generator\":\"Ring Engine make-arms\"}},\"scene\":0,\"scenes\":[{{\"nodes\":[0,{body}]}}],"
        + $"\"nodes\":[{string.Join(',', nodes)}],\"meshes\":[{{\"name\":\"arms\",\"primitives\":[{string.Join(',', parts)}]}}],"
        + $"\"skins\":[{{\"joints\":[{string.Join(',', Enumerable.Range(0, bones.Length))}],\"inverseBindMatrices\":{bind}}}],"
        + $"\"materials\":[{materials}],{(animations.Count > 0 ? $"\"animations\":[{string.Join(',', animations)}]," : "")}"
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

    Console.WriteLine($"wrote {target}: {bones.Length} bones, {boxes.Length} boxes, {clips.Count} clips");
}

// The arms by themselves, then each weapon's clips. A grip is where the weapon's model has
// its grip marker. The left hand goes under the rifle's barrel, and beside the pistol's grip.
Write(Path.Combine(data, "objects", "characters", "trooper", "arms.glb"), []);
Write(Path.Combine(data, "objects", "weapons", "rifle", "first_person.glb"),
    MakeClips(grip: new(0, -0.06f, 0.2f), support: new(0, -0.07f, -0.12f), magazine: new(0, -0.14f, 0.05f)));
Write(Path.Combine(data, "objects", "weapons", "pistol", "first_person.glb"),
    MakeClips(grip: new(0, -0.06f, 0.07f), support: new(-0.05f, -0.07f, 0.08f), magazine: new(0, -0.14f, 0.07f)));
