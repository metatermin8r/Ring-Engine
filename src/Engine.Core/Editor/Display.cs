using System.Runtime.InteropServices;

namespace Engine.Core.Editor;

/// <summary>
/// Deals with displays that Windows scales up, such as 150% on a laptop. A program
/// that says nothing is drawn small and then stretched, which blurs it. One that
/// says it handles scaling gets real pixels, and has to draw everything bigger itself.
/// </summary>
internal static partial class Display
{
    /// <summary>The scale of the main display. Windows stretches the picture on any other display that differs.</summary>
    private const nint HandlesMainDisplay = -2;

    /// <summary>Tells Windows that this program handles scaling. Only works before the first window exists.</summary>
    public static void HandleScaling()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            SetProcessDpiAwarenessContext(HandlesMainDisplay);
        }
        catch (EntryPointNotFoundException)
        {
            // Windows from before 2017 cannot be told, and carries on stretching.
        }
    }

    /// <summary>How much bigger than usual to draw everything: 1.5 on a display set to 150%.</summary>
    public static float FindScale()
    {
        if (!OperatingSystem.IsWindows())
        {
            return 1;
        }

        try
        {
            const float Usual = 96;
            return Math.Clamp(GetDpiForSystem() / Usual, 1, 4);
        }
        catch (EntryPointNotFoundException)
        {
            return 1;
        }
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetProcessDpiAwarenessContext(nint value);

    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForSystem();
}
