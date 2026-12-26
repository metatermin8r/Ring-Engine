// Makes the afternoon sky's model: a ball to stand inside, blue overhead and pale at the
// horizon, with a disc for the sun and a few clouds that drift round. It is a stand-in,
// built by recipe like the basic trooper, so that the repository has a sky without
// anyone's artwork in it.
//
//   dotnet run scripts/make-sky.cs
//   dotnet run --project src/Tool -- import-model data/sky/afternoon.glb
//   dotnet run --project src/Tool -- import-animations data/sky/afternoon.glb
//
// It has two bones. Everything hangs from "sky" but the clouds, which hang from "clouds".
// A marker called "sun" is where the disc is, for the sky tag to draw the sun's flare at.
// Its one clip, "drift", turns that bone once round. The sky tag says how long a turn takes.
// The engine draws a sky's model round the camera, behind everything, as bright as it
// was made. So its size does not matter, only that the camera is inside it. Below the
// horizon it is the horizon's color, which is also the color of the sky tag's fog: far
// ground then fades into the sky and not into a line. The sun is where the first light
// of tags/sky/afternoon.sky says it is. Change one and change the other.
// Running it again writes the same file. Everything is in meters, Y up, and -Z is north.
using System.Globalization;
using System.IO.Compression;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

const float Radius = 100;
const int Around = 32;
const int Rings = 16;
const float SunYaw = -125;
const float SunPitch = 50;
const float SunSize = 3.5f;
const float Rate = 30;
const int Frames = 37;
string target = args.Length > 0 ? args[0] : Path.Combine("data", "sky", "afternoon.glb");
var overhead = new Vector3(0.24f, 0.46f, 0.82f);
var horizon = new Vector3(0.75f, 0.83f, 0.92f);
var sunColor = new Vector3(1, 0.97f, 0.86f);
var cloudColor = new Vector3(0.95f, 0.96f, 0.98f);

// ---- The ball: rings from straight down to straight up ----
// Its image is a strip that runs from the horizon's color at the bottom to overhead at the top.
// Everything below the horizon uses the bottom of it. The ends are kept clear of the image's
// edges, where a picture that repeats would let the other end show.
static Vector3 Aim(float yaw, float pitch) => Vector3.Transform(
    -Vector3.UnitZ, Quaternion.CreateFromYawPitchRoll(yaw * (MathF.PI / 180), pitch * (MathF.PI / 180), 0));

var places = new List<Vector3>();
var normals = new List<Vector3>();
var coordinates = new List<Vector2>();
var corners = new List<ushort>();
for (int ring = 0; ring <= Rings; ring++)
{
    float pitch = -90 + 180f * ring / Rings;
    for (int step = 0; step <= Around; step++)
    {
        Vector3 away = Aim(360f * step / Around, pitch);
        places.Add(away * Radius);
        normals.Add(-away);
        coordinates.Add(new Vector2(0.5f, 0.98f - 0.96f * Math.Clamp(pitch / 90, 0, 1)));
    }
}

for (int ring = 0; ring < Rings; ring++)
{
    for (int step = 0; step < Around; step++)
    {
        int low = ring * (Around + 1) + step;
        int high = low + Around + 1;
        corners.AddRange([(ushort)low, (ushort)high, (ushort)(low + 1), (ushort)(low + 1), (ushort)high, (ushort)(high + 1)]);
    }
}

// ---- The sun: a flat disc just inside the ball, facing the middle ----
var sunPlaces = new List<Vector3>();
var sunNormals = new List<Vector3>();
var sunCoordinates = new List<Vector2>();
var sunCorners = new List<ushort>();
Vector3 toSun = Aim(SunYaw, SunPitch);
Vector3 across = Vector3.Normalize(Vector3.Cross(toSun, Vector3.UnitY));
Vector3 up = Vector3.Cross(across, toSun);
float reach = MathF.Tan(SunSize / 2 * (MathF.PI / 180)) * Radius * 0.98f;
sunPlaces.Add(toSun * Radius * 0.98f);
for (int step = 0; step < 24; step++)
{
    (float sin, float cos) = MathF.SinCos(MathF.Tau * step / 24);
    sunPlaces.Add(toSun * Radius * 0.98f + (across * cos + up * sin) * reach);
}

for (int i = 0; i < sunPlaces.Count; i++)
{
    sunNormals.Add(-toSun);
    sunCoordinates.Add(Vector2.Zero);
}

// ---- The clouds: each a few flat shapes that overlap, a little inside the ball and facing the middle ----
// Where they go is worked out from a fixed start, so that the file is always the same.
var cloudPlaces = new List<Vector3>();
var cloudNormals = new List<Vector3>();
var cloudCoordinates = new List<Vector2>();
var cloudCorners = new List<ushort>();
uint chance = 12345;
float Next()
{
    chance = chance * 1664525 + 1013904223;
    return (chance >> 8) / (float)(1 << 24);
}

for (int cloud = 0; cloud < 9; cloud++)
{
    float yaw = cloud * 40 + Next() * 25;
    float pitch = 14 + Next() * 26;
    for (int puff = 0; puff < 4; puff++)
    {
        Vector3 toward = Aim(yaw + (puff - 1.5f) * 4.5f + Next() * 2, pitch + Next() * 2.5f);
        Vector3 side = Vector3.Normalize(Vector3.Cross(toward, Vector3.UnitY));
        Vector3 rise = Vector3.Cross(side, toward);
        Vector3 middle = toward * Radius * (0.9f - puff * 0.002f);
        float wide = 6 + Next() * 5;
        float tall = wide * (0.35f + Next() * 0.2f);
        ushort first = (ushort)cloudPlaces.Count;
        cloudPlaces.Add(middle);
        for (int step = 0; step < 12; step++)
        {
            (float sin, float cos) = MathF.SinCos(MathF.Tau * step / 12);
            cloudPlaces.Add(middle + side * cos * wide + rise * sin * tall);
        }

        for (int i = 0; i < 13; i++)
        {
            cloudNormals.Add(-toward);
            cloudCoordinates.Add(Vector2.Zero);
        }

        for (int step = 0; step < 12; step++)
        {
            cloudCorners.AddRange([first, (ushort)(first + 1 + step), (ushort)(first + 1 + (step + 1) % 12)]);
        }
    }
}

for (int step = 0; step < 24; step++)
{
    sunCorners.AddRange([0, (ushort)(1 + step), (ushort)(1 + (step + 1) % 24)]);
}

// ---- The image: a PNG, written out by hand ----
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
byte[] MakePng()
{
    const int Width = 4, Height = 128;
    using var raw = new MemoryStream();
    for (int y = 0; y < Height; y++)
    {
        // The haze is thickest low down, so the blue comes in quickly above the horizon and then slowly.
        Vector3 pixel = Vector3.Lerp(horizon, overhead, MathF.Pow(1 - y / (Height - 1f), 0.7f));
        raw.WriteByte(0);
        for (int x = 0; x < Width; x++)
        {
            raw.Write([(byte)MathF.Round(pixel.X * 255), (byte)MathF.Round(pixel.Y * 255), (byte)MathF.Round(pixel.Z * 255)]);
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
    Chunk("IHDR", [0, 0, 0, Width, 0, 0, 0, Height, 8, 2, 0, 0, 0]);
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

// A plain color is written the way glTF keeps one, which the importer turns back.
static string Paint(Vector3 color) => $"[{N(MathF.Pow(color.X, 2.2f))},{N(MathF.Pow(color.Y, 2.2f))},{N(MathF.Pow(color.Z, 2.2f))},1]";

string Primitive(List<Vector3> at, List<Vector3> facing, List<Vector2> image, List<ushort> order, int material, byte bone)
{
    // Every corner is carried by one bone, whole.
    byte[] carried = [.. Enumerable.Range(0, at.Count).SelectMany(_ => (byte[])[bone, 0, 0, 0])];
    float[] shares = [.. Enumerable.Range(0, at.Count).SelectMany(_ => (float[])[1, 0, 0, 0])];
    Vector3 low = at.Aggregate(Vector3.Min), high = at.Aggregate(Vector3.Max);
    int position = AddAccessor<Vector3>(CollectionsMarshal.AsSpan(at), "VEC3", 5126, at.Count, $",\"min\":{V(low)},\"max\":{V(high)}");
    int normal = AddAccessor<Vector3>(CollectionsMarshal.AsSpan(facing), "VEC3", 5126, facing.Count);
    int coordinate = AddAccessor<Vector2>(CollectionsMarshal.AsSpan(image), "VEC2", 5126, image.Count);
    int joint = AddAccessor<byte>(carried, "VEC4", 5121, at.Count);
    int weight = AddAccessor<float>(shares, "VEC4", 5126, at.Count);
    int index = AddAccessor<ushort>(CollectionsMarshal.AsSpan(order), "SCALAR", 5123, order.Count);
    return $"{{\"attributes\":{{\"POSITION\":{position},\"NORMAL\":{normal},\"TEXCOORD_0\":{coordinate},\"JOINTS_0\":{joint},\"WEIGHTS_0\":{weight}}},\"indices\":{index},\"material\":{material}}}";
}

// The ball is first, so that the sun and the clouds are drawn over it.
string ball = Primitive(places, normals, coordinates, corners, 0, 0);
string sun = Primitive(sunPlaces, sunNormals, sunCoordinates, sunCorners, 1, 0);
string clouds = Primitive(cloudPlaces, cloudNormals, cloudCoordinates, cloudCorners, 2, 1);

// Neither bone is anywhere but the middle, so what takes a corner to its bone changes nothing.
float[] binds = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1];
int bind = AddAccessor<float>(binds, "MAT4", 5126, 2);

// The one clip: the clouds' bone turns once round, evenly. The last frame is where the first was.
float[] times = [.. Enumerable.Range(0, Frames).Select(frame => frame / Rate)];
int time = AddAccessor<float>(times, "SCALAR", 5126, Frames, $",\"min\":[0],\"max\":[{N(times[^1])}]");
Quaternion[] turns = [.. Enumerable.Range(0, Frames).Select(frame => Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Tau * frame / (Frames - 1)))];
int turn = AddAccessor<Quaternion>(turns, "VEC4", 5126, Frames);
int picture = AddView(MakePng());
while (bytes.Count % 4 != 0)
{
    bytes.Add(0);
}

string json = "{\"asset\":{\"version\":\"2.0\",\"generator\":\"Ring Engine make-sky\"},\"scene\":0,"
    + "\"scenes\":[{\"nodes\":[0,2]}],"
    + $"\"nodes\":[{{\"name\":\"sky\",\"children\":[1,3]}},{{\"name\":\"clouds\"}},{{\"name\":\"afternoon\",\"mesh\":0,\"skin\":0}},"
    + $"{{\"name\":\"#sun\",\"translation\":{V(toSun * Radius * 0.98f)}}}],"
    + $"\"meshes\":[{{\"name\":\"afternoon\",\"primitives\":[{ball},{sun},{clouds}]}}],"
    + $"\"skins\":[{{\"joints\":[0,1],\"inverseBindMatrices\":{bind}}}],"
    + $"\"animations\":[{{\"name\":\"drift\",\"samplers\":[{{\"input\":{time},\"output\":{turn}}}],\"channels\":[{{\"sampler\":0,\"target\":{{\"node\":1,\"path\":\"rotation\"}}}}]}}],"
    + "\"materials\":[{\"name\":\"sky\",\"pbrMetallicRoughness\":{\"baseColorTexture\":{\"index\":0},\"metallicFactor\":0}},"
    + $"{{\"name\":\"sun\",\"pbrMetallicRoughness\":{{\"baseColorFactor\":{Paint(sunColor)},\"metallicFactor\":0}}}},"
    + $"{{\"name\":\"cloud\",\"pbrMetallicRoughness\":{{\"baseColorFactor\":{Paint(cloudColor)},\"metallicFactor\":0}}}}],"
    + "\"textures\":[{\"sampler\":0,\"source\":0}],\"samplers\":[{\"wrapS\":10497,\"wrapT\":10497}],"
    + $"\"images\":[{{\"name\":\"afternoon_sky\",\"mimeType\":\"image/png\",\"bufferView\":{picture}}}],"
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

Console.WriteLine($"wrote {target}: a ball of {corners.Count / 3} triangles, a sun of {sunCorners.Count / 3}, clouds of {cloudCorners.Count / 3}, 2 bones and 1 clip");
