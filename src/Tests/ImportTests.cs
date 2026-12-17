using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using Engine.Core.Importing;
using Engine.Core.Rendering;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Tests;

/// <summary>Each test gets its own folder of source files and tags.</summary>
public sealed class ImportTests : IDisposable
{
    private static readonly string CrateFile = Path.Combine(Repository.Root, "data", "objects", "crate", "crate.glb");

    private readonly string _folder = Directory.CreateTempSubdirectory("ring-import-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private TagLibrary NewLibrary() => new(Path.Combine(_folder, "tags"), TagTypes.Engine);

    private string Write(string name, byte[] content)
    {
        string file = Path.Combine(_folder, name);
        File.WriteAllBytes(file, content);
        return file;
    }

    /// <summary>An uncompressed TGA image. Pixels are red, green, blue, from the top left.</summary>
    private static byte[] MakeTga(int width, int height, params byte[] rgb)
    {
        var file = new List<byte>
        {
            0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            (byte)width, (byte)(width >> 8), (byte)height, (byte)(height >> 8), 24, 0x20,
        };
        for (int i = 0; i < rgb.Length; i += 3)
        {
            file.AddRange([rgb[i + 2], rgb[i + 1], rgb[i]]);
        }

        return [.. file];
    }

    /// <summary>A PNG image, which is the kind glTF allows.</summary>
    private static byte[] MakePng(int width, int height, params byte[] rgb)
    {
        using var packed = new MemoryStream();
        using (var zlib = new ZLibStream(packed, CompressionLevel.Optimal, leaveOpen: true))
        {
            for (int y = 0; y < height; y++)
            {
                zlib.WriteByte(0);
                zlib.Write(rgb, y * width * 3, width * 3);
            }
        }

        return
        [
            0x89, .. "PNG\r\n\x1a\n"u8,
            .. Chunk("IHDR", [0, 0, 0, (byte)width, 0, 0, 0, (byte)height, 8, 2, 0, 0, 0]),
            .. Chunk("IDAT", packed.ToArray()),
            .. Chunk("IEND", []),
        ];

        static byte[] Chunk(string name, byte[] data)
        {
            byte[] body = [.. Encoding.ASCII.GetBytes(name), .. data];
            uint crc = uint.MaxValue;
            foreach (byte b in body)
            {
                crc ^= b;
                for (int i = 0; i < 8; i++)
                {
                    crc = (crc >> 1) ^ (0xEDB88320 & (0 - (crc & 1)));
                }
            }

            var result = new byte[body.Length + 8];
            BinaryPrimitives.WriteInt32BigEndian(result, data.Length);
            body.CopyTo(result, 4);
            BinaryPrimitives.WriteUInt32BigEndian(result.AsSpan(body.Length + 4), ~crc);
            return result;
        }
    }

    /// <summary>A glTF with one triangle facing +Z, at (0,0,0), (1,0,0), (0,1,0).</summary>
    private string WriteTriangle(string node = "", string material = "", bool normals = true, string image = "")
    {
        float[] numbers = [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 1, 0, 0, 1];
        string data = Convert.ToBase64String(MemoryMarshal.AsBytes<float>(numbers));
        string images = image.Length == 0 ? "" : $$""" "textures": [{ "source": 0 }], "images": [{ "uri": "{{image}}" }], """;
        return Write("triangle.gltf", Encoding.UTF8.GetBytes($$"""
            {
              "asset": { "version": "2.0" }, "scene": 0, "scenes": [{ "nodes": [0] }],
              "nodes": [{ "mesh": 0 {{node}} }],
              "meshes": [{ "primitives": [{ "attributes": { "POSITION": 0 {{(normals ? ", \"NORMAL\": 1" : "")}} }, "material": 0 }] }],
              "materials": [{ "name": "Paint" {{material}} }], {{images}}
              "buffers": [{ "byteLength": 72, "uri": "data:application/octet-stream;base64,{{data}}" }],
              "bufferViews": [{ "buffer": 0, "byteLength": 36 }, { "buffer": 0, "byteOffset": 36, "byteLength": 36 }],
              "accessors": [
                { "bufferView": 0, "componentType": 5126, "count": 3, "type": "VEC3", "min": [0, 0, 0], "max": [1, 1, 0] },
                { "bufferView": 1, "componentType": 5126, "count": 3, "type": "VEC3" }
              ]
            }
            """));
    }

    private ModelTag Import(string file)
    {
        Importer.ImportModel(NewLibrary(), file, "objects/thing", "thing.gltf");
        TagLibrary library = NewLibrary();
        Assert.Empty(library.ValidateAll());
        return (ModelTag)library.Load("objects/thing.model")!.Tag;
    }

    /// <summary>Which way a triangle faces, from the order of its corners.</summary>
    private static Vector3 Facing(ReadOnlySpan<ModelVertex> vertices, ReadOnlySpan<int> indices, int triangle)
    {
        Vector3 a = vertices[indices[triangle * 3]].Position;
        Vector3 b = vertices[indices[triangle * 3 + 1]].Position;
        Vector3 c = vertices[indices[triangle * 3 + 2]].Position;
        return Vector3.Cross(b - a, c - a);
    }

    // ---- Models ----

    [Fact]
    public void Crate_ImportsWithItsMaterialsAndImages()
    {
        ImportResult result = Importer.ImportModel(NewLibrary(), CrateFile, "objects/crate/crate", "crate.glb");
        Assert.Equal(
            ["objects/crate/crate_planks.bitmap", "objects/crate/crate_frame.bitmap", "objects/crate/crate.model"], result.Tags);
        Assert.Empty(result.Warnings);

        TagLibrary library = NewLibrary();
        Assert.Empty(library.ValidateAll());
        var model = (ModelTag)library.Load("objects/crate/crate.model")!.Tag;
        Assert.Equal(Vector3.One, model.Size);
        Assert.Equal(156, model.TriangleCount);
        Assert.Equal(["planks", "frame"], model.Materials.Select(material => material.Name));
        Assert.Equal(256, model.Materials[0].Bitmap.Tag!.Width);
        Assert.Equal(156, model.Parts.Sum(part => part.TriangleCount));
        for (int i = 0; i < model.TriangleCount; i++)
        {
            Vector3 normal = model.Vertices[model.Indices[i * 3]].Normal;
            Assert.True(Vector3.Dot(Facing(model.Vertices, model.Indices, i), normal) > 0, $"Triangle {i} is inside out.");
        }
    }

    [Fact]
    public void RepositoryCrate_MatchesItsSourceFile()
    {
        Importer.ImportModel(NewLibrary(), CrateFile, "objects/crate/crate", "objects/crate/crate.glb");
        var fresh = (ModelTag)NewLibrary().Load("objects/crate/crate.model")!.Tag;
        var repository = new TagLibrary(Path.Combine(Repository.Root, "tags"), TagTypes.Engine);
        Assert.Equal(fresh.Geometry.Hash, ((ModelTag)repository.Load("objects/crate/crate.model")!.Tag).Geometry.Hash);
    }

    [Fact]
    public void NodeTransform_IsBakedIn()
    {
        ModelTag model = Import(WriteTriangle(node: """, "scale": [2, 4, 1], "translation": [10, 0, 5]"""));
        Assert.Equal(new Vector3(2, 4, 0), model.Size);
        Assert.Equal(new Vector3(12, 0, 5), model.Vertices[1].Position);
        Assert.Equal(Vector3.UnitZ, model.Vertices[0].Normal);
    }

    [Fact]
    public void MirroredNode_StillFacesOutward()
    {
        ModelTag model = Import(WriteTriangle(node: """, "scale": [-1, 1, 1]"""));
        Assert.True(Facing(model.Vertices, model.Indices, 0).Z > 0);
    }

    [Fact]
    public void MissingNormals_AreWorkedOut()
    {
        ModelTag model = Import(WriteTriangle(normals: false));
        Assert.All(model.Vertices.ToArray(), vertex => Assert.Equal(Vector3.UnitZ, vertex.Normal));
    }

    [Fact]
    public void MaterialColor_IsConvertedToScreenColor()
    {
        ModelTag model = Import(WriteTriangle(
            material: """, "pbrMetallicRoughness": { "baseColorFactor": [1, 0.2140411, 0, 1] }"""));
        Assert.Equal(new TagColor(1, 0.5f, 0), model.Materials[0].Color);
        Assert.True(model.Materials[0].Bitmap.IsNone);
    }

    [Fact]
    public void ImportingAgain_KeepsChangesMadeByHand_UnlessFresh()
    {
        string file = WriteTriangle(
            material: """, "pbrMetallicRoughness": { "baseColorTexture": { "index": 0 } }""", image: "paint.png");
        Write("paint.png", MakePng(1, 1, 10, 20, 30));
        Import(file);

        // Change the material's color and the bitmap's filter, as Lifeworker would.
        var workspace = new TagWorkspace(NewLibrary());
        TagDocument model = workspace.Open("objects/thing.model", out _)!;
        TagStructDefinition definition = model.Slot.Definition.Struct;
        TagField materials = definition.Fields.First(field => field.Name == "materials");
        var block = (ITagBlock)materials.Get(model.Slot.Tag);
        TagStruct red = TagEdits.Set(materials.Element!, block[0], "color", new TagColor(1, 0, 0));
        model.Edit((Tag)definition.With(model.Slot.Tag, materials, TagEdits.Replace(block, 0, red)));
        model.Save();
        TagDocument bitmap = workspace.Open("objects/paint.bitmap", out _)!;
        bitmap.Edit((Tag)TagEdits.Set(bitmap.Slot.Definition.Struct, bitmap.Slot.Tag, "filter", BitmapFilter.Pixelated));
        bitmap.Save();

        Write("paint.png", MakePng(1, 2, 1, 2, 3, 4, 5, 6));
        ModelMaterial kept = Import(file).Materials[0];
        Assert.Equal(new TagColor(1, 0, 0), kept.Color);
        Assert.Equal(BitmapFilter.Pixelated, kept.Bitmap.Tag!.Filter);
        Assert.Equal(2, kept.Bitmap.Tag.Height);

        Importer.ImportModel(NewLibrary(), file, "objects/thing", "thing.gltf", fresh: true);
        ModelMaterial reset = ((ModelTag)NewLibrary().Load("objects/thing.model")!.Tag).Materials[0];
        Assert.Equal(new TagColor(1, 1, 1), reset.Color);
        Assert.Equal(BitmapFilter.Smooth, reset.Bitmap.Tag!.Filter);
    }

    [Fact]
    public void DamagedModels_GiveAnImportError_AndNeverCrash()
    {
        byte[] good = File.ReadAllBytes(CrateFile);
        var random = new Random(1);
        int rejected = 0;
        for (int i = 0; i < 300; i++)
        {
            // Half the damage goes in the first part of the file, which describes everything else.
            byte[] bad = [.. good];
            for (int j = random.Next(1, 8); j > 0; j--)
            {
                bad[random.Next(i % 2 == 0 ? 3000 : bad.Length)] = (byte)random.Next(256);
            }

            string file = Write("bad.glb", i % 5 == 0 ? bad[..random.Next(bad.Length)] : bad);
            try
            {
                Importer.ImportModel(NewLibrary(), file, $"objects/bad_{i}", "bad.glb");
            }
            catch (ImportException)
            {
                rejected++;
            }
        }

        Assert.InRange(rejected, 100, 300);
    }

    // ---- Bitmaps ----

    [Fact]
    public void Bitmap_KeepsItsPixelsInOrder()
    {
        string file = Write("flag.tga", MakeTga(2, 2, 255, 0, 0, 0, 255, 0, 0, 0, 255, 9, 8, 7));
        Importer.ImportBitmap(NewLibrary(), file, "flag", "flag.tga");
        var bitmap = (BitmapTag)NewLibrary().Load("flag.bitmap")!.Tag;
        Assert.Equal((2, 2, "flag.tga"), (bitmap.Width, bitmap.Height, bitmap.Source));
        Assert.Equal<byte>([255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255, 9, 8, 7, 255], bitmap.Pixels.Bytes.ToArray());
    }

    [Fact]
    public void BadBitmaps_AreRefused_AndLeaveNothingBehind()
    {
        Refuse("not an image", Write("a.png", [1, 2, 3]));
        Refuse("not an image", Write("b.png", []));
        Refuse("The most allowed is 4096", Write("c.tga", MakeTga(5000, 1)));
        Refuse("could not be read", Path.Combine(_folder, "missing.png"));
        Assert.Throws<ImportException>(() => Importer.ImportBitmap(
            NewLibrary(), Write("d.tga", MakeTga(1, 1, 1, 1, 1)), "../outside", "d.tga"));
        Assert.Empty(NewLibrary().ListFiles());

        void Refuse(string message, string file) => Assert.Contains(message,
            Assert.Throws<ImportException>(() => Importer.ImportBitmap(NewLibrary(), file, "x", "x")).Message);
    }

    [Theory]
    [InlineData("Crate Planks.001", "crate_planks_001")]
    [InlineData("  --Wood!!  ", "wood")]
    [InlineData("木", "")]
    public void Names_AreCleaned(string name, string expected) => Assert.Equal(expected, Importer.CleanName(name));

    // ---- Data files ----

    [Fact]
    public void DataFile_MustMatchItsTag()
    {
        Importer.ImportBitmap(NewLibrary(), Write("a.tga", MakeTga(1, 1, 1, 2, 3)), "a", "a");
        Importer.ImportBitmap(NewLibrary(), Write("b.tga", MakeTga(1, 1, 4, 5, 6)), "b", "b");
        string data = Path.Combine(_folder, "tags", "a.bitmap.data");
        byte[] good = File.ReadAllBytes(data);

        File.Copy(Path.Combine(_folder, "tags", "b.bitmap.data"), data, overwrite: true);
        ExpectError("damaged or belongs to another version");
        File.WriteAllBytes(data, good[..(good.Length / 2)]);
        ExpectError("damaged or belongs to another version");
        File.WriteAllBytes(data, []);
        ExpectError("damaged or belongs to another version");
        File.Delete(data);
        ExpectError("is missing");
        File.WriteAllBytes(data, good);
        Assert.Empty(NewLibrary().ValidateAll());

        File.Delete(Path.Combine(_folder, "tags", "b.bitmap"));
        TagIssue orphan = Assert.Single(NewLibrary().ValidateAll());
        Assert.Equal(("b.bitmap.data", false), (orphan.Path, orphan.IsError));

        void ExpectError(string message)
        {
            TagSlot slot = NewLibrary().Load("a.bitmap")!;
            Assert.Equal(TagState.Invalid, slot.State);
            Assert.Contains(message, Assert.Single(slot.LoadIssues).Message);
        }
    }

    [Theory]
    [InlineData("\"vertex_count\": 3", "\"vertex_count\": 2", "does not match the number")]
    [InlineData("\"vertex_count\": 3", "\"vertex_count\": -3", "does not match the number")]
    [InlineData("\"vertex_count\": 3", "\"vertex_count\": 2147483647", "does not match the number")]
    [InlineData("\"triangle_count\": 1\n    }", "\"triangle_count\": 2\n    }", "triangles that do not exist")]
    [InlineData("\"first_triangle\": 0", "\"first_triangle\": 2147483647", "triangles that do not exist")]
    public void ModelThatContradictsItsData_IsReported(string find, string replace, string message)
    {
        Import(WriteTriangle());
        string file = Path.Combine(_folder, "tags", "objects", "thing.model");
        string text = File.ReadAllText(file);
        Assert.Contains(find, text);
        File.WriteAllText(file, text.Replace(find, replace));
        Assert.Contains(NewLibrary().ValidateAll(), issue => issue.Field == "geometry" && issue.Message.Contains(message));
    }

    // ---- Simple shapes ----

    [Theory]
    [InlineData(SceneryShape.Box, "1 2 3")]
    [InlineData(SceneryShape.Sphere, "2 2 2")]
    [InlineData(SceneryShape.Sphere, "1 2 3")]
    [InlineData(SceneryShape.Capsule, "1 4 1")]
    [InlineData(SceneryShape.Capsule, "2 1 2")]
    public void Shape_FillsItsSize_AndFacesOutward(SceneryShape shape, string sizeText)
    {
        float[] parts = [.. sizeText.Split(' ').Select(part => float.Parse(part, CultureInfo.InvariantCulture))];
        var size = new Vector3(parts[0], parts[1], parts[2]);
        (ModelVertex[] vertices, int[] indices) = ShapeGeometry.Create(shape, size);
        Vector3 high = vertices.Aggregate(Vector3.Zero, (most, vertex) => Vector3.Max(most, vertex.Position));
        Vector3 low = vertices.Aggregate(Vector3.Zero, (least, vertex) => Vector3.Min(least, vertex.Position));
        Assert.True(Vector3.Distance(high - low, size) < 0.001f, $"{high - low}");
        Assert.All(vertices, vertex => Assert.Equal(1, vertex.Normal.Length(), 0.001f));
        for (int i = 0; i < indices.Length / 3; i++)
        {
            Vector3 facing = Facing(vertices, indices, i);
            Vector3 center = (vertices[indices[i * 3]].Position + vertices[indices[i * 3 + 1]].Position
                + vertices[indices[i * 3 + 2]].Position) / 3;
            Assert.True(facing.Length() < 1e-5f || Vector3.Dot(facing, center) > 0, $"Triangle {i} is inside out.");
        }
    }
}
