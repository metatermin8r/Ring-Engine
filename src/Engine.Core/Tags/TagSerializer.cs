using System.Buffers;
using System.Globalization;
using System.IO.Compression;
using System.Numerics;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Engine.Core.Tags;

/// <summary>Turns any tag into JSON and back, using nothing but its definition.</summary>
internal static class TagSerializer
{
    public static byte[] Write(TagDefinition definition, Tag tag)
    {
        var buffer = new ArrayBufferWriter<byte>();
        var options = new JsonWriterOptions
        {
            Indented = true,
            NewLine = "\n",
            // Keeps accented letters readable. Only unsafe inside web pages, which these never are.
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };
        using (var writer = new Utf8JsonWriter(buffer, options))
        {
            writer.WriteStartObject();
            writer.WriteString("tag", definition.Name);
            writer.WriteNumber("version", definition.Version);
            WriteFields(writer, definition.Struct, tag);
            writer.WriteEndObject();
        }

        buffer.Write("\n"u8);
        return buffer.WrittenSpan.ToArray();
    }

    private static void WriteFields(Utf8JsonWriter writer, TagStructDefinition definition, TagStruct instance)
    {
        foreach (TagField field in definition.Fields)
        {
            writer.WritePropertyName(field.Name);
            object value = field.Get(instance);
            switch (field.Kind)
            {
                case TagFieldKind.Boolean:
                    writer.WriteBooleanValue((bool)value);
                    break;
                case TagFieldKind.Integer or TagFieldKind.BlockIndex:
                    writer.WriteNumberValue((int)value);
                    break;
                case TagFieldKind.Real:
                    writer.WriteNumberValue((float)value);
                    break;
                case TagFieldKind.Bounds:
                    var bounds = (TagBounds)value;
                    WriteOneLine(writer, [Number(bounds.Min), Number(bounds.Max)]);
                    break;
                case TagFieldKind.Text:
                    writer.WriteStringValue((string)value);
                    break;
                case TagFieldKind.Choice:
                    writer.WriteStringValue(field.Choices.First(choice => choice.Value == (int)value).Name);
                    break;
                case TagFieldKind.Flags:
                    WriteOneLine(writer, field.Choices
                        .Where(choice => ((int)value & choice.Value) != 0)
                        .Select(choice => $"\"{choice.Name}\""));
                    break;
                case TagFieldKind.Vector:
                    var vector = (Vector3)value;
                    WriteOneLine(writer, [Number(vector.X), Number(vector.Y), Number(vector.Z)]);
                    break;
                case TagFieldKind.Color:
                    var color = (TagColor)value;
                    WriteOneLine(writer, [Number(color.Red), Number(color.Green), Number(color.Blue)]);
                    break;
                case TagFieldKind.Reference:
                    writer.WriteStringValue(((ITagReference)value).Slot?.Path);
                    break;
                case TagFieldKind.Data:
                    var data = (TagData)value;
                    writer.WriteRawValue($"{{ \"bytes\": {data.Bytes.Length}, \"hash\": \"{data.Hash:x16}\" }}");
                    break;
                case TagFieldKind.Block:
                    var block = (ITagBlock)value;
                    writer.WriteStartArray();
                    for (int i = 0; i < block.Count; i++)
                    {
                        writer.WriteStartObject();
                        WriteFields(writer, field.Element!, block[i]);
                        writer.WriteEndObject();
                    }

                    writer.WriteEndArray();
                    break;
            }
        }

        static string Number(float value) => value.ToString("R", CultureInfo.InvariantCulture);
    }

    /// <summary>Keeps short lists on one line, so a moved object is a one-line change in git.</summary>
    private static void WriteOneLine(Utf8JsonWriter writer, IEnumerable<string> items) =>
        writer.WriteRawValue($"[{string.Join(", ", items)}]");

    /// <summary>Reads a tag file. Returns null, and at least one error in <paramref name="issues"/>, if it is damaged.</summary>
    /// <param name="findSlot">Looks up the tag a reference points to. Returns null if the path is not valid.</param>
    /// <param name="openData">Opens the file holding the tag's bulk data. Returns null if there isn't one.</param>
    public static Tag? Read(
        ReadOnlyMemory<byte> json,
        TagDefinition definition,
        string path,
        Func<string, TagSlot?> findSlot,
        Func<Stream?> openData,
        List<TagIssue> issues)
    {
        if (json.Span.StartsWith("\uFEFF"u8))
        {
            // Some text editors add this invisible mark to the start of a file.
            json = json[3..];
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowDuplicateProperties = false });
            return new Reader(path, findSlot, openData, issues).ReadTag(document.RootElement, definition);
        }
        catch (JsonException exception)
        {
            string line = exception.LineNumber is long number ? $" Look near line {number + 1}." : "";
            issues.Add(new TagIssue(path, "", $"The file is not valid JSON.{line}"));
            return null;
        }
        catch (InvalidOperationException)
        {
            // This is how .NET reports bytes or escapes that do not form real characters.
            issues.Add(new TagIssue(path, "", "The file contains text that is damaged."));
            return null;
        }
    }

    private sealed class Reader(
        string path, Func<string, TagSlot?> findSlot, Func<Stream?> openData, List<TagIssue> issues)
    {
        private bool _failed;
        private bool _isOldVersion;

        public Tag? ReadTag(JsonElement root, TagDefinition definition)
        {
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("tag", out JsonElement name) || name.ValueKind != JsonValueKind.String
                || !root.TryGetProperty("version", out JsonElement versionValue)
                || versionValue.ValueKind != JsonValueKind.Number || !versionValue.TryGetInt32(out int version) || version < 1)
            {
                Fail("", "This is not a tag file: it needs a \"tag\" name and a \"version\" number.");
                return null;
            }

            if (name.GetString() != definition.Name)
            {
                Fail("", $"The file says it is a '{name.GetString()}', but its name says '{definition.Name}'.");
                return null;
            }

            if (version > definition.Version)
            {
                Fail("", $"The file is version {version}, but this build only knows up to version {definition.Version}.");
                return null;
            }

            _isOldVersion = version < definition.Version;
            TagStruct tag = ReadStruct(root, definition.Struct, "");
            return _failed ? null : (Tag)tag;
        }

        private TagStruct ReadStruct(JsonElement json, TagStructDefinition definition, string prefix)
        {
            TagStruct result = definition.Create();
            foreach (JsonProperty property in json.EnumerateObject())
            {
                string name = property.Name;
                if (prefix.Length == 0 && name is "tag" or "version")
                {
                    continue;
                }

                TagField? field = definition.Fields.FirstOrDefault(
                    field => field.Name == name || (_isOldVersion && field.OldNames.Contains(name)));
                if (field is null)
                {
                    if (_isOldVersion && result is Tag tag && tag.TryReadOldField(name, property.Value))
                    {
                        issues.Add(new TagIssue(path, prefix + name, "This field has been replaced. Save the tag to keep what was made of it.", IsError: false));
                    }
                    else if (_isOldVersion)
                    {
                        issues.Add(new TagIssue(path, prefix + name, "This field no longer exists and was ignored.", IsError: false));
                    }
                    else
                    {
                        Fail(prefix + name, "There is no field with this name.");
                    }

                    continue;
                }

                if (ReadValue(property.Value, field, prefix + field.Name) is object value)
                {
                    field.Set(result, value);
                }
            }

            return result;
        }

        /// <summary>Returns null after recording an error if the value is the wrong kind.</summary>
        private object? ReadValue(JsonElement json, TagField field, string where)
        {
            JsonValueKind kind = json.ValueKind;
            switch (field.Kind)
            {
                case TagFieldKind.Boolean:
                    return kind is JsonValueKind.True or JsonValueKind.False
                        ? json.GetBoolean()
                        : Fail(where, "Expected true or false.");
                case TagFieldKind.Integer or TagFieldKind.BlockIndex:
                    return kind == JsonValueKind.Number && json.TryGetInt32(out int integer)
                        ? integer
                        : Fail(where, "Expected a whole number.");
                case TagFieldKind.Real:
                    return TryReadReal(json, out float real) ? real : Fail(where, "Expected a number.");
                case TagFieldKind.Bounds when _isOldVersion && TryReadReal(json, out float single):
                    // A field that used to be one number has become a range.
                    return new TagBounds(single, single);
                case TagFieldKind.Bounds:
                    return kind == JsonValueKind.Array && json.GetArrayLength() == 2
                        && TryReadReal(json[0], out float least) && TryReadReal(json[1], out float most)
                        ? new TagBounds(least, most)
                        : Fail(where, "Expected two numbers: the least and the most.");
                case TagFieldKind.Text:
                    return kind == JsonValueKind.String ? json.GetString() : Fail(where, "Expected text.");
                case TagFieldKind.Choice:
                    return kind == JsonValueKind.String && TryFindChoice(field, json.GetString(), out int choice)
                        ? field.MakeChoice(choice)
                        : Fail(where, $"Expected one of: {ChoiceNames(field)}.");
                case TagFieldKind.Flags:
                    return ReadFlags(json, field, where);
                case TagFieldKind.Vector:
                    return TryReadReals(json, out Vector3 vector) ? vector : Fail(where, "Expected three numbers.");
                case TagFieldKind.Color:
                    return TryReadReals(json, out Vector3 color)
                        ? new TagColor(color.X, color.Y, color.Z)
                        : Fail(where, "Expected three numbers.");
                case TagFieldKind.Reference:
                    return ReadReference(json, field, where);
                case TagFieldKind.Block:
                    return ReadBlock(json, field, where);
                case TagFieldKind.Data:
                    return ReadData(json, where);
                default:
                    throw new NotSupportedException($"Unhandled field kind {field.Kind}.");
            }
        }

        private object? ReadFlags(JsonElement json, TagField field, string where)
        {
            int flags = 0;
            if (json.ValueKind != JsonValueKind.Array)
            {
                return Fail(where, "Expected a list of flag names.");
            }

            foreach (JsonElement item in json.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.String || !TryFindChoice(field, item.GetString(), out int flag))
                {
                    return Fail(where, $"Expected only: {ChoiceNames(field)}.");
                }

                flags |= flag;
            }

            return field.MakeChoice(flags);
        }

        private object? ReadReference(JsonElement json, TagField field, string where)
        {
            if (json.ValueKind == JsonValueKind.Null)
            {
                return field.MakeReference(null);
            }

            if (json.ValueKind != JsonValueKind.String || findSlot(json.GetString()!) is not TagSlot slot)
            {
                return Fail(where, "Expected the path of a tag, or null.");
            }

            return slot.Definition.Name == field.ReferenceType
                ? field.MakeReference(slot)
                : Fail(where, $"Expected a {field.ReferenceType}, but this is a {slot.Definition.Name}.");
        }

        private object? ReadBlock(JsonElement json, TagField field, string where)
        {
            if (json.ValueKind != JsonValueKind.Array)
            {
                return Fail(where, "Expected a list.");
            }

            var elements = new List<TagStruct>();
            foreach (JsonElement item in json.EnumerateArray())
            {
                string itemName = $"{where}[{elements.Count}]";
                if (item.ValueKind != JsonValueKind.Object)
                {
                    return Fail(itemName, "Expected a group of fields in { }.");
                }

                elements.Add(ReadStruct(item, field.Element!, itemName + "."));
            }

            return field.EmptyBlock!.With(elements);
        }

        private object? ReadData(JsonElement json, string where)
        {
            if (json.ValueKind != JsonValueKind.Object
                || !json.TryGetProperty("bytes", out JsonElement bytes) || bytes.ValueKind != JsonValueKind.Number
                || !bytes.TryGetInt32(out int length) || length is < 0 or > TagData.MaxLength
                || !json.TryGetProperty("hash", out JsonElement hash) || hash.ValueKind != JsonValueKind.String)
            {
                return Fail(where, "Expected the size and hash of the data file.");
            }

            if (length == 0)
            {
                return TagData.Empty;
            }

            using Stream? file = openData();
            if (file is null)
            {
                return Fail(where, $"The data file {path}.data is missing. Import the source file again.");
            }

            TagData? data = null;
            try
            {
                using var unpacked = new BrotliStream(file, CompressionMode.Decompress);
                var content = new byte[length];
                unpacked.ReadExactly(content);
                data = unpacked.ReadByte() < 0 ? new TagData(content) : null;
            }
            catch (Exception exception) when (exception is InvalidDataException or EndOfStreamException or InvalidOperationException)
            {
                // Reported below, the same way as data that unpacks to the wrong thing.
            }

            return data is not null && hash.GetString() == data.Hash.ToString("x16")
                ? data
                : Fail(where, $"The data file {path}.data is damaged or belongs to another version. Import the source file again.");
        }

        private static bool TryFindChoice(TagField field, string? name, out int value)
        {
            foreach ((string choice, int number) in field.Choices)
            {
                if (choice == name)
                {
                    value = number;
                    return true;
                }
            }

            value = 0;
            return false;
        }

        private static string ChoiceNames(TagField field) => string.Join(", ", field.Choices.Select(choice => choice.Name));

        private static bool TryReadReal(JsonElement json, out float value)
        {
            value = 0;
            return json.ValueKind == JsonValueKind.Number && json.TryGetSingle(out value) && float.IsFinite(value);
        }

        private static bool TryReadReals(JsonElement json, out Vector3 value)
        {
            value = default;
            return json.ValueKind == JsonValueKind.Array && json.GetArrayLength() == 3
                && TryReadReal(json[0], out value.X) && TryReadReal(json[1], out value.Y) && TryReadReal(json[2], out value.Z);
        }

        private object? Fail(string field, string message)
        {
            _failed = true;
            issues.Add(new TagIssue(path, field, message));
            return null;
        }
    }
}
