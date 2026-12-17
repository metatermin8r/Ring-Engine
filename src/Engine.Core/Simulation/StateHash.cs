using System.Buffers.Binary;

namespace Engine.Core.Simulation;

/// <summary>A fast 64-bit checksum for state buffers. Not cryptographic.</summary>
public static class StateHash
{
    private const ulong Prime = 0x9E3779B97F4A7C15;

    public static ulong Compute(ReadOnlySpan<byte> data)
    {
        ulong hash = Prime ^ (ulong)data.Length;
        while (data.Length >= 8)
        {
            hash = Mix(hash ^ BinaryPrimitives.ReadUInt64LittleEndian(data));
            data = data[8..];
        }

        foreach (byte b in data)
        {
            hash = Mix(hash ^ b);
        }

        return hash;
    }

    /// <summary>Adds another hash to a running total. The order matters.</summary>
    public static ulong Combine(ulong total, ulong hash) => Mix(Mix(total ^ Prime) ^ hash);

    private static ulong Mix(ulong value)
    {
        value *= Prime;
        return value ^ (value >> 32);
    }
}
