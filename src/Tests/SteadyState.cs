namespace Tests;

internal static class SteadyState
{
    private const int Windows = 10;

    /// <summary>
    /// How many times the work is done before anything is measured. The charge described
    /// below has been seen to fall across the second and third times, which one time
    /// through did not get past.
    /// </summary>
    private const int WarmUps = 3;

    /// <summary>
    /// Checks that repeating some work allocates nothing (Law 2). .NET now and then
    /// charges a thread a few kilobytes once, early on, whatever it is running, so
    /// one window may be off. Anything the work itself allocates shows up in more.
    /// </summary>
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
            long before = GC.GetAllocatedBytesForCurrentThread();
            work();
            allocated[i] = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        Assert.True(allocated.Count(bytes => bytes != 0) <= 1, $"Bytes allocated each time: {string.Join(", ", allocated)}");
    }
}
