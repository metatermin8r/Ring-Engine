// Turns everything in a GLB about its up axis and writes a copy. For a model that was
// made facing along X: the engine's forward is -Z, and Tool's --turn only turns a model
// right round. Nothing else in the file is touched, so its parts, pivots, clips and
// textures come through exactly as they were.
//
//   dotnet run scripts/turn-gltf.cs -- nose-along-minus-x.glb facing-forward.glb -90
//
// The angle is in degrees, counter-clockwise seen from above. -90 takes a nose that
// points along -X to -Z. A model facing +Z needs no script: import it with --turn.
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;

if (args.Length != 3 || !float.TryParse(args[2], System.Globalization.CultureInfo.InvariantCulture, out float degrees))
{
    Console.Error.WriteLine("usage: dotnet run scripts/turn-gltf.cs -- <from.glb> <to.glb> <degrees>");
    return 1;
}

byte[] file = File.ReadAllBytes(args[0]);
if (file.Length < 20 || BitConverter.ToUInt32(file, 0) != 0x46546C67 || BitConverter.ToUInt32(file, 16) != 0x4E4F534A)
{
    Console.Error.WriteLine($"{args[0]} is not a GLB file.");
    return 1;
}

int jsonLength = BitConverter.ToInt32(file, 12);
JsonNode root = JsonNode.Parse(Encoding.UTF8.GetString(file, 20, jsonLength))!;
JsonArray nodes = root["nodes"]!.AsArray();
JsonArray scenes = root["scenes"]!.AsArray();
Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, degrees * MathF.PI / 180);
int turned = 0;
foreach (JsonNode? scene in scenes)
{
    foreach (JsonNode? index in scene!["nodes"]?.AsArray() ?? [])
    {
        JsonObject node = nodes[index!.GetValue<int>()]!.AsObject();
        if (node.ContainsKey("matrix"))
        {
            Console.Error.WriteLine($"'{node["name"]}' is placed by a matrix. Only parts placed by a position and a rotation can be turned.");
            return 1;
        }

        // Everything hangs from these, so turning them turns the lot. Each is swung round the middle and then turned itself.
        Vector3 place = Read3(node["translation"]);
        Quaternion facing = node["rotation"] is JsonArray q
            ? new Quaternion(q[0]!.GetValue<float>(), q[1]!.GetValue<float>(), q[2]!.GetValue<float>(), q[3]!.GetValue<float>())
            : Quaternion.Identity;
        place = Vector3.Transform(place, turn);
        facing = Quaternion.Normalize(turn * facing);
        node["translation"] = new JsonArray(place.X, place.Y, place.Z);
        node["rotation"] = new JsonArray(facing.X, facing.Y, facing.Z, facing.W);
        turned++;
    }
}

byte[] json = Encoding.UTF8.GetBytes(root.ToJsonString());
int padding = (4 - json.Length % 4) % 4;
int rest = 20 + jsonLength;
using (var writer = new BinaryWriter(File.Create(args[1])))
{
    writer.Write(0x46546C67);
    writer.Write(2);
    writer.Write(20 + json.Length + padding + (file.Length - rest));
    writer.Write(json.Length + padding);
    writer.Write(0x4E4F534A);
    writer.Write(json);
    writer.Write(Encoding.ASCII.GetBytes(new string(' ', padding)));
    writer.Write(file, rest, file.Length - rest);
}

Console.WriteLine($"wrote {args[1]}: {turned} top-level part{(turned == 1 ? "" : "s")} turned {degrees} degrees");
return 0;

static Vector3 Read3(JsonNode? value) => value is JsonArray a
    ? new Vector3(a[0]!.GetValue<float>(), a[1]!.GetValue<float>(), a[2]!.GetValue<float>())
    : Vector3.Zero;
