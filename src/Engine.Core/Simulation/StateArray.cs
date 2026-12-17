using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Engine.Core.Simulation;

/// <summary>One part of the state block. Every part can be cleared, copied and checksummed the same way.</summary>
internal interface IStateSection
{
    int SizeInBytes { get; }

    void Clear();

    void Write(Span<byte> destination);

    void Read(ReadOnlySpan<byte> source);

    ulong Checksum();
}

/// <summary>
/// A fixed-size array inside the state block. Its elements are copied as raw
/// bytes, so they may only contain plain numbers, with no gaps between them.
/// </summary>
internal sealed class StateArray<T> : IStateSection where T : unmanaged
{
    private readonly T[] _items;

    public StateArray(int length)
    {
        // A gap would hold leftover memory, which would make equal states look different.
        if (PackedSize(typeof(T)) != Unsafe.SizeOf<T>())
        {
            throw new ArgumentException($"{typeof(T).Name} has gaps between its fields. Reorder them or add a spare field.");
        }

        _items = new T[length];
    }

    public Span<T> Items => _items;

    public int SizeInBytes => _items.Length * Unsafe.SizeOf<T>();

    private Span<byte> Bytes => MemoryMarshal.AsBytes(_items.AsSpan());

    public void Clear() => Array.Clear(_items);

    public void Write(Span<byte> destination) => Bytes.CopyTo(destination);

    public void Read(ReadOnlySpan<byte> source) => source.CopyTo(Bytes);

    public ulong Checksum() => StateHash.Compute(Bytes);

    private static int PackedSize(Type type)
    {
        if (type.IsEnum)
        {
            return PackedSize(Enum.GetUnderlyingType(type));
        }

        if (type.GetCustomAttribute<InlineArrayAttribute>() is InlineArrayAttribute array)
        {
            // A fixed-length list declares only its first element.
            return array.Length * PackedSize(type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic).Single().FieldType);
        }

        return type.IsPrimitive
            ? Marshal.SizeOf(type)
            : type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Sum(field => PackedSize(field.FieldType));
    }
}
