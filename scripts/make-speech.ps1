# Reads the lines in a lines.txt file aloud with Windows' built-in speech, and saves
# each one as a WAV file beside it: flee_1.wav, flee_2.wav and so on.
#
#   powershell -File scripts/make-speech.ps1 data/sound/dialog/trooper
#
# Then turn them into tags:
#
#   dotnet run --project src/Tool -- import-dialogue data/sound/dialog/trooper
#
# A line in the file is "situation: words". "# voice: <name>" picks the voice, and
# "# rate: <-10 to 10>" how fast it talks. Running this again replaces every WAV file
# named in the lines file, so give a recording of your own a number the file does not use.
# Needs Windows PowerShell (the one that comes with Windows), which has the speech in it.
param(
    [Parameter(Mandatory = $true)][string]$Folder
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Speech

$Folder = (Resolve-Path -LiteralPath $Folder).Path
$file = Join-Path $Folder 'lines.txt'
if (-not (Test-Path -LiteralPath $file)) {
    throw "There is no lines.txt in $Folder."
}

# 16,000 samples a second is plenty for a voice, and keeps the files small.
$format = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(
    16000,
    [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen,
    [System.Speech.AudioFormat.AudioChannel]::Mono)
$speaker = New-Object System.Speech.Synthesis.SpeechSynthesizer

# The speech leaves a pause before and after the words. This cuts it off, so that a
# line is heard the moment it is said.
function Remove-Silence([string]$Path) {
    $bytes = [System.IO.File]::ReadAllBytes($Path)
    $at = 12
    while ($at + 8 -le $bytes.Length -and [System.Text.Encoding]::ASCII.GetString($bytes, $at, 4) -ne 'data') {
        $size = [System.BitConverter]::ToInt32($bytes, $at + 4)
        $at += 8 + $size + ($size % 2)
    }

    if ($at + 8 -gt $bytes.Length) {
        return
    }

    $start = $at + 8
    $end = [Math]::Min($start + [System.BitConverter]::ToInt32($bytes, $at + 4), $bytes.Length)
    $end -= ($end - $start) % 2
    $quiet = 300
    $margin = 2 * 16000 / 50
    $first = $start
    while ($first -lt $end -and [Math]::Abs([int][System.BitConverter]::ToInt16($bytes, $first)) -lt $quiet) {
        $first += 2
    }

    $last = $end
    while ($last -gt $first -and [Math]::Abs([int][System.BitConverter]::ToInt16($bytes, $last - 2)) -lt $quiet) {
        $last -= 2
    }

    $first = [Math]::Max($start, $first - $margin)
    $last = [Math]::Min($end, $last + $margin)
    $length = $last - $first
    $stream = [System.IO.File]::Create($Path)
    $writer = New-Object System.IO.BinaryWriter($stream)
    try {
        $writer.Write([System.Text.Encoding]::ASCII.GetBytes('RIFF'))
        $writer.Write([int](36 + $length))
        $writer.Write([System.Text.Encoding]::ASCII.GetBytes('WAVEfmt '))
        $writer.Write([int]16)
        $writer.Write([int16]1)
        $writer.Write([int16]1)
        $writer.Write([int]16000)
        $writer.Write([int]32000)
        $writer.Write([int16]2)
        $writer.Write([int16]16)
        $writer.Write([System.Text.Encoding]::ASCII.GetBytes('data'))
        $writer.Write([int]$length)
        $writer.Write($bytes, $first, $length)
    }
    finally {
        $writer.Dispose()
    }
}
$counts = @{}
try {
    foreach ($line in Get-Content -LiteralPath $file -Encoding UTF8) {
        $line = $line.Trim()
        if ($line -match '^#\s*voice:\s*(.+)$') {
            try {
                $speaker.SelectVoice($Matches[1].Trim())
            }
            catch {
                Write-Warning "The voice '$($Matches[1].Trim())' is not installed. Using '$($speaker.Voice.Name)'."
            }

            continue
        }

        if ($line -match '^#\s*rate:\s*(-?\d+)$') {
            $speaker.Rate = [int]$Matches[1]
            continue
        }

        $colon = $line.IndexOf(':')
        if ($line -eq '' -or $line.StartsWith('#') -or $colon -lt 1) {
            continue
        }

        $name = $line.Substring(0, $colon).Trim()
        $words = $line.Substring($colon + 1).Trim()
        $counts[$name] = 1 + [int]$counts[$name]
        $wave = Join-Path $Folder ('{0}_{1}.wav' -f $name, $counts[$name])
        $speaker.SetOutputToWaveFile($wave, $format)
        $speaker.Speak($words)
        $speaker.SetOutputToNull()
        Remove-Silence $wave
        Write-Output "wrote $(Split-Path -Leaf $wave): $words"
    }
}
finally {
    $speaker.Dispose()
}
