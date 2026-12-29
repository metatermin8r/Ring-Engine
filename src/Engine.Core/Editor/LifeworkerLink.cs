using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Engine.Core.Editor;

/// <summary>
/// Lets Builder open tags in Lifeworker. The first starts it, and any after that go to the same window for as long
/// as it is open. They are sent as lines of text on its standard input, so there is nothing to set up or clean up.
/// </summary>
public sealed partial class LifeworkerLink : IDisposable
{
    private const int Restore = 9;
    private Process? _process;

    /// <summary>Opens a tag. Returns what went wrong, or null.</summary>
    /// <param name="folder">The folder of tags it is in.</param>
    public string? Open(string folder, string tag)
    {
        try
        {
            if (_process is { HasExited: false })
            {
                _process.StandardInput.WriteLine(tag);
                _process.StandardInput.Flush();
                BringForward(_process);
                return null;
            }

            _process?.Dispose();
            _process = null;
            if (FindProgram(AppContext.BaseDirectory) is not string program)
            {
                return "Lifeworker has not been built. Build it with: dotnet build src/RingEngine.slnx";
            }

            // With no console shared, closing Builder's leaves Lifeworker and anything unsaved in it alone.
            var start = new ProcessStartInfo(program) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true };
            start.ArgumentList.Add(folder);
            start.ArgumentList.Add(tag);
            _process = Process.Start(start);
            return _process is null ? "Lifeworker did not start." : null;
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return $"Lifeworker could not be reached. {exception.Message}";
        }
    }

    /// <summary>Finds Lifeworker: beside this program, or built the same way in its own project's folder. Null if it is in neither.</summary>
    /// <param name="folder">Where this program is, such as <c>src/Builder/bin/Debug/net10.0</c>.</param>
    public static string? FindProgram(string folder)
    {
        string name = OperatingSystem.IsWindows() ? "Lifeworker.exe" : "Lifeworker";
        string beside = Path.Combine(folder, name);
        if (File.Exists(beside))
        {
            return beside;
        }

        var framework = new DirectoryInfo(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)));
        if (framework is not { Parent: { Parent: { Name: "bin", Parent.Parent: DirectoryInfo source } output } configuration })
        {
            return null;
        }

        string built = Path.Combine(source.FullName, "Lifeworker", output.Name, configuration.Name, framework.Name, name);
        return File.Exists(built) ? built : null;
    }

    /// <summary>For Lifeworker: gathers the tags it is sent, for as long as whatever started it is open.</summary>
    public static ConcurrentQueue<string> Listen(TextReader input)
    {
        var sent = new ConcurrentQueue<string>();
        var thread = new Thread(() =>
        {
            while (input.ReadLine() is string tag)
            {
                sent.Enqueue(tag);
            }
        })
        {
            IsBackground = true,
            Name = "Tags to open",
        };
        thread.Start();
        return sent;
    }

    /// <summary>Lets go of Lifeworker, which stays open.</summary>
    public void Dispose() => _process?.Dispose();

    /// <summary>Puts its window in front. Windows only allows this of the program in use, which is the one that was just clicked in.</summary>
    private static void BringForward(Process process)
    {
        process.Refresh();
        if (!OperatingSystem.IsWindows() || process.MainWindowHandle is not (not 0 and nint window))
        {
            return;
        }

        if (IsIconic(window))
        {
            ShowWindow(window, Restore);
        }

        SetForegroundWindow(window);
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(nint window, int command);
}
