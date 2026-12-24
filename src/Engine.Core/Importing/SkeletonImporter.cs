using System.Numerics;
using Engine.Core.Tags;
using SharpGLTF.Schema2;

namespace Engine.Core.Importing;

public sealed partial class Importer
{
    /// <summary>
    /// The bones of a glTF file, put in the order tags keep them in: each after its
    /// parent. Models and clips both read them this way, so their bones line up.
    /// </summary>
    /// <param name="Joints">The bones.</param>
    /// <param name="Parents">For each bone, which one it hangs from, or -1.</param>
    /// <param name="Between">
    /// For each bone, everything between it and its parent that is not a bone, as one
    /// transform. Where a bone is compared with its parent is its own place times this.
    /// </param>
    /// <param name="InverseBinds">For each bone, what the file gives to take a vertex to it.</param>
    /// <param name="FromFile">For each bone as the file numbers them, its number here.</param>
    private sealed record Skeleton(
        List<Node> Joints, List<int> Parents, List<Matrix4x4> Between, List<Matrix4x4> InverseBinds, int[] FromFile)
    {
        /// <summary>Where a bone is compared with its parent, given where the file puts it.</summary>
        public NodePose FindPose(int bone, Matrix4x4 local)
        {
            if (!Matrix4x4.Decompose(local * Between[bone], out Vector3 scale, out Quaternion rotation, out Vector3 translation))
            {
                throw new ImportException($"The bone '{Joints[bone].Name}' is skewed, which is not supported. Apply its scale in the program that made it.");
            }

            return new NodePose(translation, Quaternion.Normalize(rotation), scale);
        }

        public ModelNodeData[] MakeNodeData() =>
            [.. Joints.Select((joint, index) => new ModelNodeData(FindPose(index, joint.LocalMatrix), InverseBinds[index]))];

        /// <summary>For each bone, what takes a vertex from where the model was made to where it is at rest.</summary>
        public Matrix4x4[] FindRestBones()
        {
            var world = new Matrix4x4[Joints.Count];
            var bones = new Matrix4x4[Joints.Count];
            for (int i = 0; i < world.Length; i++)
            {
                Matrix4x4 local = FindPose(i, Joints[i].LocalMatrix).ToMatrix();
                world[i] = Parents[i] < 0 ? local : local * world[Parents[i]];
                bones[i] = InverseBinds[i] * world[i];
            }

            return bones;
        }

        /// <summary>The bone something hangs from, or the first bone if it hangs from none.</summary>
        public int FindBoneAbove(Node node)
        {
            for (Node? above = node; above is not null; above = above.VisualParent)
            {
                int index = Joints.IndexOf(above);
                if (index >= 0)
                {
                    return index;
                }
            }

            return 0;
        }
    }

    /// <summary>
    /// Reads the markers of a file: every node whose name starts with #. A marker belongs
    /// to whoever moved it last. One the tag has from the file follows the file. One that
    /// was lined up by hand is kept, because lining it up is the point of it, unless
    /// Blender was shown where it is and nobody has moved it here since.
    /// </summary>
    private static ITagBlock MakeMarkers(TagField field, ModelTag existing, Scene scene, Skeleton? skeleton, bool turns)
    {
        var markers = existing.Markers.Cast<TagStruct>().ToList();
        foreach (Node node in Node.Flatten(scene).Where(node => node.Name?.StartsWith('#') == true))
        {
            string name = node.Name[1..].Trim().ToLowerInvariant();
            int at = existing.FindMarker(name);
            if (name.Length == 0 || (at < 0 && markers.Count >= field.MaxCount))
            {
                continue;
            }

            ModelMarker? before = at < 0 ? null : existing.Markers[at];
            if (before is { FromSource: false } && !(ReadShown(node) is var (shownAt, shownTurned) && IsNear(before, shownAt, shownTurned)))
            {
                continue;
            }

            // Measured from the bone it hangs from, or from the model if it hangs from none.
            int bone = -1;
            Matrix4x4 place = turns ? node.WorldMatrix * Turn : node.WorldMatrix;
            for (Node? above = node.VisualParent; above is not null && skeleton is not null && bone < 0; above = above.VisualParent)
            {
                bone = skeleton.Joints.IndexOf(above);
                if (bone >= 0 && Matrix4x4.Invert(above.WorldMatrix, out Matrix4x4 inverse))
                {
                    place = node.WorldMatrix * inverse;
                }
            }

            Matrix4x4.Decompose(place, out _, out Quaternion rotation, out Vector3 position);
            Vector3 angles = Simulation.Angles.FromQuaternion(rotation);
            if (before is not null && before.Node == bone && IsNear(before, position, angles))
            {
                // It has not moved. What is left is what a trip through another program does to numbers.
                markers[at] = Set(field.Element!, before, ("from_source", true));
                continue;
            }

            // To a tenth of a millimeter and a hundredth of a degree, as when one is moved by hand.
            // A marker that was only moved keeps the numbers for how it is turned, and the other way round.
            bool sameBone = before is not null && before.Node == bone;
            Vector3 roundedPosition = sameBone && IsNear(before!, position, before!.Rotation) ? before.Position
                : new Vector3(MathF.Round(position.X, 4) + 0f, MathF.Round(position.Y, 4) + 0f, MathF.Round(position.Z, 4) + 0f);
            Vector3 roundedAngles = sameBone && IsNear(before!, before!.Position, angles) ? before.Rotation
                : new Vector3(MathF.Round(angles.X, 2) + 0f, MathF.Round(angles.Y, 2) + 0f, MathF.Round(angles.Z, 2) + 0f);
            TagStruct marker = Set(field.Element!, before ?? field.Element!.Create(),
                ("name", name), ("node", bone), ("from_source", true), ("position", roundedPosition), ("rotation", roundedAngles));
            if (before is null)
            {
                markers.Add(marker);
            }
            else
            {
                markers[at] = marker;
            }
        }

        return field.EmptyBlock!.With(markers);
    }

    /// <summary>True if a marker is where these numbers put it, to within a fifth of a millimeter and a fiftieth of a degree.</summary>
    private static bool IsNear(ModelMarker marker, Vector3 position, Vector3 angles)
    {
        // The turn that takes one to the other. Its sine is measured, which stays exact for the smallest turns.
        Quaternion between = Quaternion.Conjugate(Simulation.Angles.ToQuaternion(marker.Rotation)) * Simulation.Angles.ToQuaternion(angles);
        float turn = 2 * MathF.Asin(Math.Min(new Vector3(between.X, between.Y, between.Z).Length(), 1));
        return Vector3.Distance(marker.Position, position) <= 0.0002f && turn <= 0.02f * MathF.PI / 180;
    }

    /// <summary>
    /// Where the tag had a marker when Blender was last shown it, which "Open in Blender"
    /// writes on the marker as six numbers: its position and its rotation. Null for a
    /// marker that was never shown.
    /// </summary>
    private static (Vector3 Position, Vector3 Angles)? ReadShown(Node node)
    {
        if (node.Extras is not System.Text.Json.Nodes.JsonObject extras
            || !extras.TryGetPropertyValue(Editor.BlenderJob.ShownName, out System.Text.Json.Nodes.JsonNode? shown)
            || shown is not System.Text.Json.Nodes.JsonArray { Count: 6 } numbers)
        {
            return null;
        }

        Span<float> values = stackalloc float[6];
        for (int i = 0; i < 6; i++)
        {
            if (numbers[i] is not System.Text.Json.Nodes.JsonValue value || !value.TryGetValue(out double number))
            {
                return null;
            }

            values[i] = (float)number;
        }

        return (new Vector3(values[0], values[1], values[2]), new Vector3(values[3], values[4], values[5]));
    }

    /// <summary>
    /// Returns null if the file has no bones. A file with a skeleton gives that. A file
    /// with clips and no skeleton is made of rigid parts on pivots, as a machine or a
    /// vehicle often is, and then its parts are its bones: see <see cref="ReadParts"/>.
    /// </summary>
    /// <param name="turns">True to turn the whole skeleton to face the other way.</param>
    private Skeleton? ReadSkeleton(ModelRoot root, bool turns)
    {
        if (root.LogicalSkins.Count == 0)
        {
            return root.LogicalAnimations.Count == 0 ? null : ReadParts(root, turns);
        }

        if (root.LogicalSkins.Count > 1)
        {
            Warn("The file has more than one skeleton. Only the first was used.");
        }

        Skin skin = root.LogicalSkins[0];
        if (skin.JointsCount > ModelTag.MaxNodes)
        {
            throw new ImportException($"The skeleton has {skin.JointsCount} bones. The most allowed is {ModelTag.MaxNodes}.");
        }

        var inFile = Enumerable.Range(0, skin.JointsCount).Select(index => skin.GetJoint(index)).ToList();
        var bones = inFile.Select(joint => joint.Joint).ToHashSet();

        // Parents first, and otherwise in the file's own order, so that importing again changes nothing.
        int[] order = [.. Enumerable.Range(0, inFile.Count).OrderBy(index => CountAbove(inFile[index].Joint)).ThenBy(index => index)];
        var skeleton = new Skeleton([], [], [], [], new int[inFile.Count]);
        foreach (int index in order)
        {
            (Node joint, Matrix4x4 inverseBind) = inFile[index];
            Matrix4x4 between = Matrix4x4.Identity;
            Node? above = joint.VisualParent;
            for (; above is not null && !bones.Contains(above); above = above.VisualParent)
            {
                between *= above.LocalMatrix;
            }

            skeleton.FromFile[index] = skeleton.Joints.Count;
            skeleton.Joints.Add(joint);
            skeleton.Parents.Add(above is null ? -1 : skeleton.Joints.IndexOf(above));
            skeleton.Between.Add(above is null && turns ? between * Turn : between);
            skeleton.InverseBinds.Add(inverseBind);
        }

        return skeleton;

        static int CountAbove(Node node)
        {
            int count = 0;
            for (Node? above = node.VisualParent; above is not null; above = above.VisualParent)
            {
                count++;
            }

            return count;
        }
    }

    /// <summary>
    /// Makes a skeleton of a file's objects, for a model built of rigid parts with no
    /// armature. Every object that has a mesh, or that a clip moves, is a bone, and so
    /// is anything such a one hangs from. Each part is moved wholly by its own bone,
    /// which sits at the part's pivot. Markers are not bones.
    /// </summary>
    private Skeleton? ReadParts(ModelRoot root, bool turns)
    {
        var moved = root.LogicalAnimations.SelectMany(clip => clip.Channels).Select(channel => channel.TargetNode).ToHashSet();
        var bones = new HashSet<Node>();
        foreach (Node node in Node.Flatten(root.DefaultScene))
        {
            if (node.Name?.StartsWith('#') == true || (node.Mesh is null && !moved.Contains(node)))
            {
                continue;
            }

            for (Node? above = node; above is not null && bones.Add(above); above = above.VisualParent)
            {
            }
        }

        if (bones.Count == 0)
        {
            return null;
        }

        if (bones.Count > ModelTag.MaxNodes)
        {
            throw new ImportException($"The file has {bones.Count} moving parts. The most allowed is {ModelTag.MaxNodes}.");
        }

        // Parents first, and otherwise in the file's own order, so that importing again changes nothing.
        var skeleton = new Skeleton([], [], [], [], []);
        foreach (Node part in bones.OrderBy(CountAbove).ThenBy(node => node.LogicalIndex))
        {
            if (!Matrix4x4.Invert(part.WorldMatrix, out Matrix4x4 inverse))
            {
                throw new ImportException($"The part '{part.Name}' has no size in some direction, so nothing can be hung on it.");
            }

            skeleton.Joints.Add(part);
            skeleton.Parents.Add(part.VisualParent is null ? -1 : skeleton.Joints.IndexOf(part.VisualParent));
            skeleton.Between.Add(part.VisualParent is null && turns ? Turn : Matrix4x4.Identity);
            skeleton.InverseBinds.Add(inverse);
        }

        return skeleton;

        static int CountAbove(Node node)
        {
            int count = 0;
            for (Node? above = node.VisualParent; above is not null; above = above.VisualParent)
            {
                count++;
            }

            return count;
        }
    }

    /// <summary>Reads which bones move each vertex. The graphics card takes four at most, so any others are dropped.</summary>
    private ModelSkin[] ReadSkin(MeshPrimitive primitive, Skeleton skeleton, int count)
    {
        var joints = new List<IList<Vector4>>();
        var weights = new List<IList<Vector4>>();
        for (int set = 0; primitive.GetVertexAccessor($"JOINTS_{set}") is Accessor joint && primitive.GetVertexAccessor($"WEIGHTS_{set}") is Accessor weight; set++)
        {
            joints.Add(joint.AsVector4Array());
            weights.Add(weight.AsVector4Array());
        }

        var result = new ModelSkin[count];
        Span<(int Bone, float Weight)> all = stackalloc (int, float)[joints.Count * 4];
        Span<byte> bones = stackalloc byte[4];
        Span<byte> shares = stackalloc byte[4];
        bool dropped = false;
        for (int i = 0; i < count; i++)
        {
            for (int set = 0; set < joints.Count; set++)
            {
                (Vector4 bone, Vector4 weight) = (joints[set][i], weights[set][i]);
                all[set * 4] = ((int)bone.X, weight.X);
                all[set * 4 + 1] = ((int)bone.Y, weight.Y);
                all[set * 4 + 2] = ((int)bone.Z, weight.Z);
                all[set * 4 + 3] = ((int)bone.W, weight.W);
            }

            // The heaviest four, by a sort that keeps equal ones in order so that the result never varies.
            for (int a = 1; a < all.Length; a++)
            {
                for (int b = a; b > 0 && all[b].Weight > all[b - 1].Weight; b--)
                {
                    (all[b], all[b - 1]) = (all[b - 1], all[b]);
                }
            }

            int used = Math.Min(all.Length, 4);
            float total = 0;
            for (int part = 0; part < used; part++)
            {
                total += Math.Max(all[part].Weight, 0);
            }

            for (int part = used; part < all.Length; part++)
            {
                dropped |= all[part].Weight > 0.01f;
            }

            bones.Clear();
            shares.Clear();
            int left = 255;
            for (int part = 1; part < used && total > 0; part++)
            {
                if (all[part].Weight > 0 && (uint)all[part].Bone < (uint)skeleton.FromFile.Length)
                {
                    bones[part] = (byte)skeleton.FromFile[all[part].Bone];
                    shares[part] = (byte)MathF.Round(all[part].Weight / total * 255);
                    left -= shares[part];
                }
            }

            // The heaviest bone takes whatever rounding left over, so the four always add up.
            bones[0] = used > 0 && (uint)all[0].Bone < (uint)skeleton.FromFile.Length ? (byte)skeleton.FromFile[all[0].Bone] : (byte)0;
            shares[0] = (byte)Math.Max(left, 0);
            result[i] = new ModelSkin(bones[0], bones[1], bones[2], bones[3], shares[0], shares[1], shares[2], shares[3]);
        }

        if (joints.Count == 0)
        {
            Warn("A mesh hangs on the skeleton but says nothing about which bones move it, so the first bone moves all of it.");
            Array.Fill(result, new ModelSkin(0, 0, 0, 0, 255, 0, 0, 0));
        }

        if (dropped)
        {
            Warn("Some vertices are moved by more than four bones. Only the four that matter most were kept.");
        }

        return result;
    }
}
