namespace Engine.Core.Simulation;

/// <summary>
/// Refers to something in a pool: which slot, and which use of that slot. When
/// the thing is removed the slot moves on to its next use, so old handles stop
/// matching instead of quietly pointing at whatever replaced it (Law 6).
/// </summary>
public readonly record struct DatumHandle(ushort Index, ushort Salt)
{
    /// <summary>Refers to nothing. Salts in use are never 0.</summary>
    public static DatumHandle None => default;

    public bool IsNone => Salt == 0;

    public override string ToString() => IsNone ? "none" : $"{Index}:{Salt}";
}

/// <summary>
/// A fixed number of slots for one kind of thing, living in the state block.
/// Nothing is ever allocated after it is made.
/// </summary>
internal sealed class DatumPool<T> where T : unmanaged
{
    private readonly StateArray<Slot> _slots;
    private readonly StateArray<T> _items;

    /// <summary>What a bad handle gives in release builds. Never saved, and wiped before every use.</summary>
    private readonly T[] _blank = new T[1];

    public DatumPool(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(capacity, ushort.MaxValue);
        _slots = new StateArray<Slot>(capacity);
        _items = new StateArray<T>(capacity);
    }

    public int Capacity => _slots.Items.Length;

    public IEnumerable<IStateSection> Sections => [_slots, _items];

    public int Count
    {
        get
        {
            int count = 0;
            foreach (Slot slot in _slots.Items)
            {
                count += slot.IsUsed;
            }

            return count;
        }
    }

    /// <summary>Takes the first free slot, so the order is always the same. Returns none if the pool is full.</summary>
    public DatumHandle Allocate(in T item)
    {
        Span<Slot> slots = _slots.Items;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].IsUsed == 0)
            {
                ushort salt = (ushort)(slots[i].Salt + 1);
                slots[i] = new Slot { Salt = salt == 0 ? (ushort)1 : salt, IsUsed = 1 };
                _items.Items[i] = item;
                return new DatumHandle((ushort)i, slots[i].Salt);
            }
        }

        return DatumHandle.None;
    }

    /// <summary>Frees a slot. Returns false if the handle was already stale.</summary>
    public bool Free(DatumHandle handle)
    {
        if (!Contains(handle))
        {
            return false;
        }

        _slots.Items[handle.Index].IsUsed = 0;
        _items.Items[handle.Index] = default;
        return true;
    }

    public bool Contains(DatumHandle handle) =>
        !handle.IsNone && handle.Index < Capacity
        && _slots.Items[handle.Index] is { IsUsed: 1 } slot && slot.Salt == handle.Salt;

    /// <summary>
    /// Finds something that must exist. A stale handle is a bug: debug builds stop
    /// at once, and release builds carry on with a blank item that nothing sees.
    /// The result must not be kept past the current tick.
    /// </summary>
    public ref T Get(DatumHandle handle)
    {
        if (Contains(handle))
        {
            return ref _items.Items[handle.Index];
        }

#if DEBUG
        throw new InvalidOperationException($"The {typeof(T).Name} handle {handle} is stale. Check it with Contains first.");
#else
        _blank[0] = default;
        return ref _blank[0];
#endif
    }

    /// <summary>The handle of whatever is in a slot, or none if it is free.</summary>
    public DatumHandle HandleAt(int index) =>
        _slots.Items[index] is { IsUsed: 1 } slot ? new DatumHandle((ushort)index, slot.Salt) : DatumHandle.None;

    /// <summary>Goes through everything in slot order, which is always the same.</summary>
    public Enumerator GetEnumerator() => new(this);

    public struct Enumerator(DatumPool<T> pool)
    {
        private int _index;

        public DatumHandle Current { get; private set; }

        public bool MoveNext()
        {
            while (_index < pool.Capacity)
            {
                Current = pool.HandleAt(_index++);
                if (!Current.IsNone)
                {
                    return true;
                }
            }

            return false;
        }
    }

    private struct Slot
    {
        public ushort Salt;
        public ushort IsUsed;
    }
}
