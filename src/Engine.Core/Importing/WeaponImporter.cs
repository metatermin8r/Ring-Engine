using System.Numerics;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Engine.Core.Importing;

public sealed partial class Importer
{
    /// <summary>The weapon a new one copies its settings from, unless told otherwise.</summary>
    public const string WeaponTemplate = "objects/weapons/rifle/rifle.weapon";

    /// <summary>The name of the file beside a weapon's model that holds the arms' clips for it.</summary>
    public const string FirstPersonFile = "first_person";

    /// <summary>
    /// Imports a weapon's model and sets up everything else it needs to be carried and fired:
    /// a grip, a <c>weapon</c> tag, and the arms' clips for first person. Halo has no such
    /// step; this does in one go what is otherwise done by hand in Lifeworker.
    /// </summary>
    /// <param name="like">The weapon a new one copies its settings from, such as what it fires.</param>
    /// <inheritdoc cref="ImportModel"/>
    public static ImportResult ImportWeapon(
        TagLibrary library, string file, string tagName, string sourceName,
        string like = WeaponTemplate, bool fresh = false, bool? turn = null)
    {
        var importer = new Importer(library, fresh);
        importer.WriteWeapon(file, tagName, sourceName, like, turn);
        return new ImportResult([.. importer._written.Distinct()], importer._warnings);
    }

    private void WriteWeapon(string file, string tagName, string sourceName, string like, bool? turn)
    {
        string modelPath = tagName + ".model";
        string weaponPath = tagName + ".weapon";
        bool isNew = !_workspace.Library.Exists(weaponPath);

        // Checked before anything is written, so that a mistake leaves no half-made weapon behind.
        WeaponTag? template = null;
        if (isNew)
        {
            template = _workspace.Open(like, out string? error)?.Slot.Tag as WeaponTag
                ?? throw new ImportException($"The weapon to copy, {like}, could not be opened. {error}");
        }

        Vector3? sizeBefore = _workspace.Library.Exists(modelPath) && _workspace.Open(modelPath, out _) is TagDocument old
            ? ((ModelTag)old.Slot.Tag).Size : null;

        WriteModel(file, tagName, sourceName, turn);
        TagDocument model = OpenOrCreate(modelPath);
        AddGrip(model);
        TagDocument? clips = WriteFirstPerson(file, tagName, sourceName, turn);

        TagDocument weapon = OpenOrCreate(weaponPath);
        TagStructDefinition definition = weapon.Slot.Definition.Struct;
        var modelTag = (ModelTag)model.Slot.Tag;
        Vector3 size = Vector3.Clamp(modelTag.Size, new Vector3(0.01f), new Vector3(10));
        TagStruct result = weapon.Slot.Tag;
        if (template is not null)
        {
            // Everything from the weapon it is like, except what belongs to that weapon's own model.
            result = Set(definition, template,
                ("model", Reference(definition, "model", model.Slot)),
                ("size", size),
                ("first_person_model", Reference(definition, "first_person_model", null)));
        }
        else
        {
            var existing = (WeaponTag)weapon.Slot.Tag;
            if (existing.Model.IsNone)
            {
                result = Set(definition, result, ("model", Reference(definition, "model", model.Slot)));
            }

            // The size follows the model, unless it was changed by hand.
            if (sizeBefore is Vector3 before && Vector3.Distance(existing.Size, Vector3.Clamp(before, new Vector3(0.01f), new Vector3(10))) < 0.001f)
            {
                result = Set(definition, result, ("size", size));
            }
        }

        if (clips is not null && (template is not null || ((WeaponTag)weapon.Slot.Tag).FirstPersonAnimations.IsNone))
        {
            result = Set(definition, result, ("first_person_animations", Reference(definition, "first_person_animations", clips.Slot)));
        }

        Save(weapon, (Tag)result);
        if (template is not null)
        {
            string arms = template.FirstPersonAnimations.Slot?.Path ?? "none";
            Warn(clips is not null
                ? $"Copied the settings of {like}. Change what it fires and how in Lifeworker."
                : $"Copied the settings of {like}, including its first-person clips ({arms}). " +
                  $"For clips of its own, put {FirstPersonFile}.glb beside the model and import again.");
        }
    }

    /// <summary>
    /// A weapon is held at its grip. Without a <c>#grip</c> in the file, it is held at its
    /// origin, as every weapon in Halo: Combat Evolved is.
    /// </summary>
    private void AddGrip(TagDocument model)
    {
        var tag = (ModelTag)model.Slot.Tag;
        if (tag.FindMarker(ModelTag.GripMarker) >= 0)
        {
            return;
        }

        TagStructDefinition definition = model.Slot.Definition.Struct;
        TagField field = definition.Fields.First(field => field.Name == "markers");
        TagStruct grip = Set(field.Element!, field.Element!.Create(), ("name", ModelTag.GripMarker), ("node", -1), ("from_source", true));
        ITagBlock markers = TagEdits.Insert(field, (ITagBlock)field.Get(tag), tag.Markers.Count, grip);
        Save(model, (Tag)Set(definition, tag, ("markers", markers)));
        Warn("The file has no #grip, so it is held at its origin. Move the grip in Lifeworker if that is wrong.");
    }

    /// <summary>Imports the arms' clips for this weapon, if a file of them sits beside the model.</summary>
    /// <returns>The animation graph, or null if there is no such file.</returns>
    private TagDocument? WriteFirstPerson(string file, string tagName, string sourceName, bool? turn)
    {
        string folder = Path.GetDirectoryName(Path.GetFullPath(file))!;
        string? clips = new[] { ".glb", ".gltf" }.Select(extension => Path.Combine(folder, FirstPersonFile + extension)).FirstOrDefault(File.Exists);
        if (clips is null || Path.GetFullPath(clips) == Path.GetFullPath(file))
        {
            return null;
        }

        string tagFolder = tagName.Contains('/') ? tagName[..tagName.LastIndexOf('/')] + "/" : "";
        string sourceFolder = Path.GetDirectoryName(sourceName)?.Replace('\\', '/') is { Length: > 0 } inData ? inData + "/" : "";
        string graphName = tagFolder + FirstPersonFile;
        WriteAnimations(clips, graphName, sourceFolder + Path.GetFileName(clips), turn);
        return OpenOrCreate(graphName + ".animation_graph");
    }

    private static object Reference(TagStructDefinition definition, string name, TagSlot? slot) =>
        definition.Fields.First(field => field.Name == name).MakeReference(slot);
}
