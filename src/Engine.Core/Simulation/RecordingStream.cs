namespace Engine.Core.Simulation;

/// <summary>
/// How a recording is written down: what was at the controls on each tick, as in
/// Halo's recorded animations, which store a unit's controls and never where it was.
/// Like Halo's, the stream stores only what changed.
///
/// Each entry starts with one byte. With its top bit set, the controls stay as they
/// were for one tick more than its other seven bits say. Otherwise each bit names
/// something that changed on this tick, and the new values follow in the same order:
/// right, forward and up as one signed byte each, then yaw, pitch and the buttons
/// as two bytes each, low byte first. The controls start out all at zero.
/// </summary>
public static class RecordingStream
{
    /// <summary>Which layout of the controls a recording holds. Raise it when <see cref="PlayerInput"/> changes, so that old recordings can be told apart.</summary>
    public const int ControlVersion = 1;

    /// <summary>The longest a recording can be: nine minutes. Halo keeps the length in 16 bits as well.</summary>
    public const int MaxTicks = 32_767;

    private const byte Repeat = 0x80;
    private const byte Right = 1 << 0;
    private const byte Forward = 1 << 1;
    private const byte Up = 1 << 2;
    private const byte Yaw = 1 << 3;
    private const byte Pitch = 1 << 4;
    private const byte Buttons = 1 << 5;

    /// <summary>The stick's turning, the device and the player's sensitivity, five bytes. No recording made before controllers has this, so those read as they always did.</summary>
    private const byte Look = 1 << 6;

    /// <summary>Writes down a run of ticks.</summary>
    public static byte[] Write(ReadOnlySpan<PlayerInput> ticks)
    {
        var bytes = new List<byte>(ticks.Length);
        PlayerInput last = default;
        for (int i = 0; i < ticks.Length;)
        {
            if (ticks[i] == last)
            {
                int run = 1;
                while (run < 128 && i + run < ticks.Length && ticks[i + run] == last)
                {
                    run++;
                }

                bytes.Add((byte)(Repeat | (run - 1)));
                i += run;
                continue;
            }

            PlayerInput now = ticks[i++];
            byte changed = (byte)((now.MoveRight != last.MoveRight ? Right : 0) | (now.MoveForward != last.MoveForward ? Forward : 0)
                | (now.MoveUp != last.MoveUp ? Up : 0) | (now.Yaw != last.Yaw ? Yaw : 0) | (now.Pitch != last.Pitch ? Pitch : 0)
                | (now.Buttons != last.Buttons ? Buttons : 0)
                | (now.LookRight != last.LookRight || now.LookUp != last.LookUp || now.Device != last.Device
                    || now.YawSpeed != last.YawSpeed || now.PitchSpeed != last.PitchSpeed ? Look : 0));
            bytes.Add(changed);
            if ((changed & Right) != 0)
            {
                bytes.Add((byte)now.MoveRight);
            }

            if ((changed & Forward) != 0)
            {
                bytes.Add((byte)now.MoveForward);
            }

            if ((changed & Up) != 0)
            {
                bytes.Add((byte)now.MoveUp);
            }

            if ((changed & Yaw) != 0)
            {
                bytes.Add((byte)now.Yaw);
                bytes.Add((byte)(now.Yaw >> 8));
            }

            if ((changed & Pitch) != 0)
            {
                bytes.Add((byte)now.Pitch);
                bytes.Add((byte)(now.Pitch >> 8));
            }

            if ((changed & Buttons) != 0)
            {
                bytes.Add((byte)now.Buttons);
                bytes.Add((byte)((ushort)now.Buttons >> 8));
            }

            if ((changed & Look) != 0)
            {
                bytes.Add((byte)now.LookRight);
                bytes.Add((byte)now.LookUp);
                bytes.Add((byte)now.Device);
                bytes.Add(now.YawSpeed);
                bytes.Add(now.PitchSpeed);
            }

            last = now;
        }

        return [.. bytes];
    }

    /// <summary>
    /// Reads the next tick. Returns false at the end of the stream, or if what is left
    /// of it is cut short, and then nothing has changed.
    /// </summary>
    /// <param name="offset">How far through the stream the reading has got.</param>
    /// <param name="wait">How many more ticks the controls stay as they are before anything more is read.</param>
    /// <param name="input">The controls as of the last tick read, and then as of this one.</param>
    public static bool Read(ReadOnlySpan<byte> stream, ref int offset, ref int wait, ref PlayerInput input)
    {
        if (wait > 0)
        {
            wait--;
            return true;
        }

        if ((uint)offset >= (uint)stream.Length)
        {
            return false;
        }

        byte entry = stream[offset];
        if ((entry & Repeat) != 0)
        {
            (offset, wait) = (offset + 1, entry & ~Repeat);
            return true;
        }

        int size = 1 + ((entry & Right) != 0 ? 1 : 0) + ((entry & Forward) != 0 ? 1 : 0) + ((entry & Up) != 0 ? 1 : 0)
            + ((entry & Yaw) != 0 ? 2 : 0) + ((entry & Pitch) != 0 ? 2 : 0) + ((entry & Buttons) != 0 ? 2 : 0)
            + ((entry & Look) != 0 ? 5 : 0);
        if (offset + size > stream.Length)
        {
            return false;
        }

        int at = offset + 1;
        sbyte right = (entry & Right) != 0 ? (sbyte)stream[at++] : input.MoveRight;
        sbyte forward = (entry & Forward) != 0 ? (sbyte)stream[at++] : input.MoveForward;
        sbyte up = (entry & Up) != 0 ? (sbyte)stream[at++] : input.MoveUp;
        ushort yaw = input.Yaw;
        if ((entry & Yaw) != 0)
        {
            yaw = (ushort)(stream[at] | stream[at + 1] << 8);
            at += 2;
        }

        short pitch = input.Pitch;
        if ((entry & Pitch) != 0)
        {
            pitch = (short)(stream[at] | stream[at + 1] << 8);
            at += 2;
        }

        PlayerButtons buttons = input.Buttons;
        if ((entry & Buttons) != 0)
        {
            buttons = (PlayerButtons)(stream[at] | stream[at + 1] << 8);
            at += 2;
        }

        (sbyte lookRight, sbyte lookUp, PlayerDevice device) = (input.LookRight, input.LookUp, input.Device);
        (byte yawSpeed, byte pitchSpeed) = (input.YawSpeed, input.PitchSpeed);
        if ((entry & Look) != 0)
        {
            (lookRight, lookUp, device) = ((sbyte)stream[at], (sbyte)stream[at + 1], stream[at + 2] == 0 ? PlayerDevice.Mouse : PlayerDevice.Controller);
            (yawSpeed, pitchSpeed) = (stream[at + 3], stream[at + 4]);
            at += 5;
        }

        (offset, input) = (at, new PlayerInput(right, forward, up, yaw, pitch, buttons, lookRight, lookUp, device, yawSpeed, pitchSpeed));
        return true;
    }

    /// <summary>How many ticks a stream holds, or -1 if it is damaged.</summary>
    public static int Count(ReadOnlySpan<byte> stream)
    {
        (int offset, int wait, int count) = (0, 0, 0);
        PlayerInput input = default;
        while (Read(stream, ref offset, ref wait, ref input))
        {
            count++;
        }

        return offset == stream.Length ? count : -1;
    }
}
