using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;
using SharpGLTF.Animations;
using SharpGLTF.Schema2;

namespace Engine.Core.Importing;

public sealed partial class Importer
{
    /// <summary>The text file that may sit beside clips, as in Halo: each line "new name = name of a clip" has that clip used under the new name as well.</summary>
    public const string RenameFile = "rename.txt";

    // Names are compared without their dashes, so that Halo's fire-1 is the slot Fire1.
    private static readonly Dictionary<string, AnimationAction> Actions =
        Enum.GetValues<AnimationAction>().ToDictionary(action => action.ToString().ToLowerInvariant());

    private static readonly Dictionary<string, FirstPersonAction> FirstPersonActions =
        Enum.GetValues<FirstPersonAction>().ToDictionary(action => action.ToString().ToLowerInvariant());

    /// <summary>
    /// Imports clips from a glTF file, or from every glTF file in a folder, into one
    /// animation graph. A clip named for a slot, such as "stand rifle move-front",
    /// is put in that slot.
    /// </summary>
    /// <param name="path">A file or a folder.</param>
    /// <inheritdoc cref="ImportModel"/>
    public static ImportResult ImportAnimations(
        TagLibrary library, string path, string tagName, string sourceName, bool fresh = false, bool? turn = null)
    {
        var importer = new Importer(library, fresh);
        importer.WriteAnimations(path, tagName, sourceName, turn);
        return new ImportResult(importer._written, importer._warnings);
    }

    private void WriteAnimations(string path, string tagName, string sourceName, bool? turn)
    {
        bool isFolder = Directory.Exists(path);
        string folder = isFolder ? path : Path.GetDirectoryName(Path.GetFullPath(path))!;
        List<string> files;
        try
        {
            files = isFolder
                ? [.. Directory.GetFiles(path).Where(file => Path.GetExtension(file).ToLowerInvariant() is ".glb" or ".gltf").Order(StringComparer.Ordinal)]
                : [path];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ImportException($"The folder could not be read. {exception.Message}");
        }

        if (files.Count == 0)
        {
            throw new ImportException("There are no glTF or GLB files in that folder.");
        }

        TagDocument document = OpenOrCreate(tagName + ".animation_graph");
        TagStructDefinition definition = document.Slot.Definition.Struct;
        var existing = (AnimationGraphTag)(_fresh ? document.Slot.Definition.CreateTag() : document.Slot.Tag);
        bool turns = turn ?? existing.TurnAround;
        Skeleton? shared = null;
        var clips = new List<(string Name, int FrameCount, float FramesPerSecond)>();
        var frames = new List<NodePose>();
        var masks = new List<byte>();
        foreach (string file in files)
        {
            string fileName = Path.GetFileName(file);
            ModelRoot root = LoadGltf(file, "clip file");
            Skeleton skeleton = ReadSkeleton(root, turns)
                ?? throw new ImportException($"{fileName} has no skeleton, so there is nothing for a clip to move.");
            shared ??= skeleton;
            if (!skeleton.Joints.Select(joint => joint.Name).SequenceEqual(shared.Joints.Select(joint => joint.Name))
                || !skeleton.Parents.SequenceEqual(shared.Parents))
            {
                throw new ImportException($"{fileName} has different bones from {Path.GetFileName(files[0])}. Every clip in one graph has to move the same skeleton.");
            }

            if (root.LogicalAnimations.Count == 0)
            {
                Warn($"{fileName} has no clips in it.");
            }

            foreach (Animation animation in root.LogicalAnimations)
            {
                // As in Halo, a file with one clip names it. Programs tend to call that clip something useless.
                // A clip already named for a first-person slot keeps its name, since a weapon's file of
                // arms' clips is named first_person, which names no slot.
                bool isFirstPerson = animation.Name?.Trim().StartsWith(AnimationGraphTag.FirstPersonName + " ", StringComparison.OrdinalIgnoreCase) == true;
                string name = (root.LogicalAnimations.Count == 1 && !isFirstPerson) || string.IsNullOrWhiteSpace(animation.Name)
                    ? Path.GetFileNameWithoutExtension(file) + (root.LogicalAnimations.Count == 1 ? "" : $" {animation.LogicalIndex + 1}")
                    : animation.Name;
                name = name.Trim().ToLowerInvariant();
                if (clips.Any(clip => clip.Name == name))
                {
                    Warn($"There are two clips called '{name}'. Only the first was kept.");
                    continue;
                }

                if (clips.Count == definition.Fields.First(field => field.Name == "animations").MaxCount)
                {
                    throw new ImportException($"There are more than {clips.Count} clips.");
                }

                (int count, float rate) = ReadClip(animation, skeleton, frames, masks);
                clips.Add((name, count, rate));
            }
        }

        TagField animations = definition.Fields.First(field => field.Name == "animations");
        List<(string Name, int Clip)> names = ReadNames([.. clips.Select(clip => clip.Name)], folder);
        int FindClip(string name) => names.FindIndex(known => known.Name == name) is >= 0 and int found ? names[found].Clip : -1;
        TagField travelled = definition.Fields.First(field => field.Name == "device_path");

        // A machine's other clips that move its first bone are more ways for it to go, which a script can choose.
        TagField tracks = definition.Fields.First(field => field.Name == "device_tracks");
        TagField points = tracks.Element!.Fields.First(field => field.Name == "points");
        var others = new List<TagStruct>();
        var trackNames = new HashSet<string>();
        string[] own = [AnimationGraphTag.DevicePositionName, AnimationGraphTag.DevicePowerName, AnimationGraphTag.VehicleLandingName];
        foreach ((string name, int clip) in names)
        {
            if (FindClip(AnimationGraphTag.DevicePositionName) < 0 || own.Contains(name) || others.Count == tracks.MaxCount
                || FindDevicePath(clip, clips, frames, shared!.Joints.Count) is not { Count: > 0 } walked)
            {
                continue;
            }

            trackNames.Add(name);
            others.Add(Set(tracks.Element!, tracks.Element!.Create(), ("name", name), ("animation", clip),
                ("points", points.EmptyBlock!.With(walked.Select(point => Set(points.Element!, points.Element!.Create(), ("offset", point.Offset), ("rotation", point.Rotation)))))));
        }

        Save(document, (Tag)Set(definition, existing,
            ("source", sourceName),
            ("turn_around", turns),
            ("nodes", MakeNodes(definition.Fields.First(field => field.Name == "nodes"), shared)),
            ("animations", animations.EmptyBlock!.With(clips.Select(clip => KeepFeet(animations.Element!, existing, Set(animations.Element!, animations.Element!.Create(),
                ("name", clip.Name), ("frame_count", clip.FrameCount), ("frames_per_second", clip.FramesPerSecond)), clip.Name)))),
            ("units", MakeSlots(definition.Fields.First(field => field.Name == "units"), [.. clips.Select(clip => clip.Name)], names, existing, trackNames)),
            ("first_person", MakeFirstPersonSlots(definition.Fields.First(field => field.Name == "first_person"), clips.Count, names)),
            ("device_position", FindClip(AnimationGraphTag.DevicePositionName)),
            ("device_power", FindClip(AnimationGraphTag.DevicePowerName)),
            ("vehicle_landing", FindClip(AnimationGraphTag.VehicleLandingName)),
            ("device_path", travelled.EmptyBlock!.With(FindDevicePath(FindClip(AnimationGraphTag.DevicePositionName), clips, frames, shared!.Joints.Count)
                .Select(point => Set(travelled.Element!, travelled.Element!.Create(), ("offset", point.Offset), ("rotation", point.Rotation))))),
            ("device_tracks", tracks.EmptyBlock!.With(others)),
            ("frames", new TagData([.. MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(frames)), .. masks]))));
    }

    /// <summary>
    /// Where a machine goes over its device position clip, and how it turns, as its
    /// first bone takes it: from where it starts. The simulation moves a platform
    /// along this, so that it never has to read the clip itself. Nothing if there is
    /// no such clip or the bone stays put.
    ///
    /// The machine is carried by the bone as one solid thing. So if the bone turns
    /// about a point that is not the machine's middle, the middle swings round it.
    /// </summary>
    private static List<(Vector3 Offset, Vector3 Rotation)> FindDevicePath(
        int clip, List<(string Name, int FrameCount, float FramesPerSecond)> clips, List<NodePose> frames, int boneCount)
    {
        const float Still = 0.001f;
        var offsets = new List<(Vector3 Offset, Vector3 Rotation)>();
        if (clip < 0 || clips[clip].FrameCount < 2)
        {
            return offsets;
        }

        int first = clips.Take(clip).Sum(before => before.FrameCount) * boneCount;
        int count = Math.Min(clips[clip].FrameCount, AnimationGraphTag.MaxDevicePathPoints);
        for (int i = 0; i < count; i++)
        {
            // A clip with more frames than the path holds is thinned evenly, keeping its first and last.
            int frame = (int)MathF.Round(i * (clips[clip].FrameCount - 1f) / (count - 1));
            NodePose now = frames[first + frame * boneCount];
            Quaternion turned = Quaternion.Normalize(now.Rotation * Quaternion.Conjugate(frames[first].Rotation));
            Vector3 angles = Engine.Core.Simulation.Angles.FromQuaternion(turned);
            angles = MathF.Abs(angles.X) + MathF.Abs(angles.Y) + MathF.Abs(angles.Z) < 0.01f ? Vector3.Zero : angles;
            offsets.Add((now.Translation - Vector3.Transform(frames[first].Translation, turned), angles));
        }

        return offsets.Exists(point => point.Offset.Length() > Still || point.Rotation != Vector3.Zero) ? offsets : [];
    }

    /// <summary>Gives a clip the frames its feet come down on, if the graph had a clip of that name before. They are set by hand.</summary>
    private static TagStruct KeepFeet(TagStructDefinition definition, AnimationGraphTag existing, TagStruct clip, string name) =>
        existing.Animations.FirstOrDefault(before => before.Name == name) is AnimationClip before
            ? Set(definition, clip, ("left_foot_frame_index", before.LeftFootFrameIndex), ("right_foot_frame_index", before.RightFootFrameIndex),
                ("key_frame_index", before.KeyFrameIndex))
            : clip;

    /// <summary>Works out every frame of a clip and adds them to the list. Returns how many, and how many a second.</summary>
    /// <param name="masks">Gains a bit for each bone, set for the ones this clip moves.</param>
    private static (int FrameCount, float FramesPerSecond) ReadClip(Animation animation, Skeleton skeleton, List<NodePose> frames, List<byte> masks)
    {
        var mask = new byte[AnimationGraphTag.MaskSize];
        var moves = new ICurveSampler<Vector3>?[skeleton.Joints.Count];
        var turns = new ICurveSampler<Quaternion>?[skeleton.Joints.Count];
        var scales = new ICurveSampler<Vector3>?[skeleton.Joints.Count];
        (float start, float end, float step) = (float.MaxValue, float.MinValue, float.MaxValue);
        foreach (AnimationChannel channel in animation.Channels)
        {
            int bone = skeleton.Joints.IndexOf(channel.TargetNode);
            if (bone < 0)
            {
                continue;
            }

            mask[bone / 8] |= (byte)(1 << bone % 8);
            if (channel.GetTranslationSampler() is { } move)
            {
                moves[bone] = move.CreateCurveSampler();
                Measure(move);
            }
            else if (channel.GetRotationSampler() is { } turn)
            {
                turns[bone] = turn.CreateCurveSampler();
                Measure(turn);
            }
            else if (channel.GetScaleSampler() is { } scale)
            {
                scales[bone] = scale.CreateCurveSampler();
                Measure(scale);
            }
        }

        // The file gives times, not a frame rate. The smallest gap between two keys is one frame.
        bool isStill = start >= end || step == float.MaxValue;
        float rate = isStill ? 30 : Math.Clamp(MathF.Round(1 / step), 1, 240);
        int count = isStill ? 1 : (int)MathF.Round((end - start) * rate) + 1;
        for (int frame = 0; frame < count; frame++)
        {
            float time = isStill ? 0 : start + frame / rate;
            for (int bone = 0; bone < skeleton.Joints.Count; bone++)
            {
                SharpGLTF.Transforms.AffineTransform rest = skeleton.Joints[bone].LocalTransform;
                var pose = new NodePose(
                    moves[bone]?.GetPoint(time) ?? rest.Translation,
                    Quaternion.Normalize(turns[bone]?.GetPoint(time) ?? rest.Rotation),
                    scales[bone]?.GetPoint(time) ?? rest.Scale);

                // Only a bone with something between it and its parent needs working out again.
                frames.Add(skeleton.Between[bone].IsIdentity ? pose : skeleton.FindPose(bone, pose.ToMatrix()));
            }
        }

        masks.AddRange(mask);
        return (count, rate);

        void Measure<T>(IAnimationSampler<T> sampler)
        {
            float last = float.NaN;
            IEnumerable<float> times = sampler.InterpolationMode == AnimationInterpolationMode.CUBICSPLINE
                ? sampler.GetCubicKeys().Select(key => key.Key)
                : sampler.GetLinearKeys().Select(key => key.Key);
            foreach (float time in times)
            {
                (start, end) = (Math.Min(start, time), Math.Max(end, time));
                if (time - last > 0.0005f)
                {
                    step = Math.Min(step, time - last);
                }

                last = time;
            }
        }
    }

    /// <summary>Every name a clip goes by: its own, and any other the rename file gives it.</summary>
    private List<(string Name, int Clip)> ReadNames(string[] clips, string folder)
    {
        var names = clips.Select((name, index) => (Name: name, Clip: index)).ToList();
        string renames = Path.Combine(folder, RenameFile);
        if (File.Exists(renames))
        {
            foreach (string line in Encoding.UTF8.GetString(ReadFile(renames)).Split('\n'))
            {
                int equals = line.IndexOf('=', StringComparison.Ordinal);
                if (equals < 0 || line.TrimStart().StartsWith('#'))
                {
                    continue;
                }

                string from = line[(equals + 1)..].Trim().ToLowerInvariant();
                int clip = Array.IndexOf(clips, from);
                if (clip < 0)
                {
                    Warn($"{RenameFile} names a clip called '{from}', and there is none.");
                    continue;
                }

                names.Add((line[..equals].Trim().ToLowerInvariant(), clip));
            }
        }

        return names;
    }

    /// <summary>Puts each clip named for the arms of a player, such as "first-person idle", into its slot.</summary>
    /// <param name="clipCount">How many clips there are. Names past that many come from the rename file.</param>
    /// <param name="names">From <see cref="ReadNames"/>.</param>
    private ITagBlock MakeFirstPersonSlots(TagField field, int clipCount, List<(string Name, int Clip)> names)
    {
        var slots = new List<(FirstPersonAction Action, int Clip)>();
        for (int i = 0; i < names.Count; i++)
        {
            (string name, int clip) = names[i];
            string[] words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0 || words[0] != AnimationGraphTag.FirstPersonName)
            {
                continue;
            }

            if (words.Length != 2 || !FirstPersonActions.TryGetValue(CleanName(words[1]).Replace("_", "", StringComparison.Ordinal), out FirstPersonAction action))
            {
                // A clip that also goes by a name that is a slot has a use, so only one with none is worth a word.
                if (i >= clipCount || names.Count(other => other.Clip == clip) == 1)
                {
                    Warn($"The clip '{name}' is not named for a first-person slot, such as 'first-person idle', so nothing will play it.");
                }

                continue;
            }

            if (slots.Exists(slot => slot.Action == action))
            {
                Warn($"More than one clip is named '{name}'. Only the first was used.");
                continue;
            }

            slots.Add((action, clip));
        }

        return field.EmptyBlock!.With(slots.Select(slot => Set(field.Element!, field.Element!.Create(), ("action", slot.Action), ("animation", slot.Clip))));
    }

    /// <summary>Puts each clip whose name is a slot into that slot, under any of the names it goes by.</summary>
    /// <param name="names">From <see cref="ReadNames"/>.</param>
    /// <param name="existing">The graph as it was. The marker names on it are kept.</param>
    private ITagBlock MakeSlots(
        TagField units, string[] clips, List<(string Name, int Clip)> names, AnimationGraphTag existing, IReadOnlySet<string>? tracks = null)
    {
        // Stance, then weapon, then action, each in the order it first turns up.
        var slots = new List<(string Unit, List<(string Weapon, List<(AnimationAction Action, int Clip)> Actions)> Weapons,
            List<(DamageKind Kind, DamageDirection Direction, DamageRegion Region, int Clip)> Damage)>();
        for (int i = 0; i < names.Count; i++)
        {
            (string name, int clip) = names[i];
            string[] words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (name is AnimationGraphTag.DevicePositionName or AnimationGraphTag.DevicePowerName or AnimationGraphTag.VehicleLandingName || (words.Length > 0 && words[0] == AnimationGraphTag.FirstPersonName))
            {
                // A machine's clips have slots of their own, and so do the arms of a player.
                continue;
            }

            // A clip that answers a hit is named for no weapon: stance, kind, side and part, such as "stand s-kill front gut".
            if (words.Length == 4 && FindDamageKind(words[1]) is DamageKind kind
                && Enum.TryParse(Plain(words[2]), ignoreCase: true, out DamageDirection direction) && Enum.IsDefined(direction)
                && Enum.TryParse(Plain(words[3]), ignoreCase: true, out DamageRegion region) && Enum.IsDefined(region))
            {
                var stance = slots.FirstOrDefault(unit => unit.Unit == words[0]);
                if (stance.Weapons is null)
                {
                    slots.Add(stance = (words[0], [], []));
                }

                if (stance.Damage.Any(slot => (slot.Kind, slot.Direction, slot.Region) == (kind, direction, region)))
                {
                    Warn($"More than one clip is named '{name}'. Only the first was used.");
                }
                else
                {
                    stance.Damage.Add((kind, direction, region, clip));
                }

                continue;
            }

            if (words.Length != 3 || !Actions.TryGetValue(CleanName(words[2]).Replace("_", "", StringComparison.Ordinal), out AnimationAction action))
            {
                if (i >= clips.Length)
                {
                    Warn($"{RenameFile} gives a clip the name '{name}', which is not a slot such as 'stand rifle idle'.");
                }
                else if (names.Count(other => other.Clip == clip) == 1 && tracks?.Contains(name) != true)
                {
                    Warn($"The clip '{name}' is not named for a slot, such as 'stand rifle idle', so only a script can play it, with custom_animation. A {RenameFile} can give it another name.");
                }

                continue;
            }

            var unit = slots.FirstOrDefault(unit => unit.Unit == words[0]);
            if (unit.Weapons is null)
            {
                slots.Add(unit = (words[0], [], []));
            }

            var weapon = unit.Weapons.FirstOrDefault(weapon => weapon.Weapon == words[1]);
            if (weapon.Actions is null)
            {
                unit.Weapons.Add(weapon = (words[1], []));
            }

            if (weapon.Actions.Any(slot => slot.Action == action))
            {
                Warn($"More than one clip is named '{name}'. Only the first was used.");
                continue;
            }

            weapon.Actions.Add((action, clip));
        }

        TagField weapons = units.Element!.Fields.First(field => field.Name == "weapons");
        TagField actions = weapons.Element!.Fields.First(field => field.Name == "animations");
        var stances = new List<TagStruct>();
        TagField damage = units.Element!.Fields.First(field => field.Name == "damage");
        foreach ((string label, var held, var deaths) in slots)
        {
            var sets = new List<TagStruct>();
            foreach ((string weapon, var list) in held)
            {
                ITagBlock filled = actions.EmptyBlock!.With(list.Select(slot => Set(actions.Element!, actions.Element!.Create(),
                    ("action", slot.Action), ("animation", slot.Clip))));
                AnimationWeapon? before = existing.Units.FirstOrDefault(unit => unit.Label == label)?.Weapons.FirstOrDefault(set => set.Label == weapon);
                TagStruct set = Set(weapons.Element, weapons.Element.Create(), ("label", weapon), ("animations", filled));
                sets.Add(before is null ? set
                    : Set(weapons.Element, set, ("grip_marker", before.GripMarker), ("hand_marker", before.HandMarker), ("ik_points", before.IkPoints)));
            }

            ITagBlock answers = damage.EmptyBlock!.With(deaths.Select(slot => Set(damage.Element!, damage.Element!.Create(),
                ("kind", slot.Kind), ("direction", slot.Direction), ("region", slot.Region), ("animation", slot.Clip))));
            stances.Add(Set(units.Element, units.Element.Create(),
                ("label", label), ("weapons", weapons.EmptyBlock!.With(sets)), ("damage", answers)));
        }

        return units.EmptyBlock!.With(stances);
    }

    /// <summary>A word of a clip's name without its dashes, so that left-arm is the part LeftArm.</summary>
    private static string Plain(string word) => word.Replace("-", "", StringComparison.Ordinal).Replace("_", "", StringComparison.Ordinal);

    /// <summary>The kind of answer to a hit that a word of a clip's name stands for, by Halo's names, or null.</summary>
    private static DamageKind? FindDamageKind(string word) => Plain(word).ToLowerInvariant() switch
    {
        "sping" => DamageKind.SoftPing,
        "hping" => DamageKind.HardPing,
        "skill" => DamageKind.SoftKill,
        "hkill" => DamageKind.HardKill,
        _ => null,
    };
}
