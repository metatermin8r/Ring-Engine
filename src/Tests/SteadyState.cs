namespace Tests;

internal static class SteadyState
{
    private const int Windows = 10;

    /// <summary>
    /// How many times the work is done before anything is measured, so that whatever is
    /// paid once, the first time some code runs, has mostly been paid.
    /// </summary>
    private const int WarmUps = 3;

    /// <summary>
    /// Checks that repeating some work allocates nothing (Law 2).
    /// </summary>
    /// <remarks>
    /// The count of bytes a thread has allocated is not as exact as it looks. A thread
    /// allocates from a chunk of about 8 KB that the collector hands it. When a
    /// background collection is under way, the collector takes every thread's chunk
    /// back, and the count then jumps by whatever part of the chunk was unused, though
    /// the thread allocated nothing. Making a world allocates buffers big enough to set
    /// a background collection going, so in a test run there is nearly always one under
    /// way, started by this test or by another running beside it. Measured without the
    /// step below, 12 of 960 windows that allocated nothing showed a jump. With it,
    /// none of 960 did.
    ///
    /// So a quick collection is made before each window. That hands this thread's chunk
    /// back first, which leaves nothing for a jump to count. If the work then allocates
    /// anything at all, it shows.
    ///
    /// One window may still be off. The first time a piece of code runs in a process,
    /// .NET can allocate a little on its behalf, such as on the first call into a
    /// function of the physics library. That is paid once, by whichever test gets
    /// there first. Anything the work itself allocates shows up in more windows.
    /// </remarks>
    /// <param name="work">Enough work to cover everything that could allocate.</param>
    public static void AssertNoAllocation(Action work)
    {
        for (int i = 0; i < WarmUps; i++)
        {
            work();
        }

        var allocated = new long[Windows];
        for (int i = 0; i < Windows; i++)
        {
            GC.Collect(0, GCCollectionMode.Forced, blocking: true);
            long before = GC.GetAllocatedBytesForCurrentThread();
            work();
            allocated[i] = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        Assert.True(allocated.Count(bytes => bytes != 0) <= 1, $"Bytes allocated each time: {string.Join(", ", allocated)}");
    }
}
