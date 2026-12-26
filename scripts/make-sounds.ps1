# Makes the demo's weapon and explosion sounds from noise and tones, as WAV files in
# data/sound. They are stand-ins, built by recipe: nothing here is a recording.
#
#   powershell -File scripts/make-sounds.ps1
#
# Then turn them into tags, one sound at a time:
#
#   dotnet run --project src/Tool -- import-sound data/sound/weapons/rifle/fire_1.wav
#
# Running it again writes exactly the same files, so git only shows a change when a
# recipe changes. To use a recording of your own, save it over one of these and take its
# recipe out of the list below.
param(
    [string]$Folder = (Join-Path $PSScriptRoot '..\data\sound')
)

$ErrorActionPreference = 'Stop'
$Rate = 22050

# A sound is a few layers added together. Each layer is noise or a tone that dies away:
#   Gain      how loud it starts
#   Decay     seconds for it to fall to about a third
#   Start     seconds before it begins (0 if left out)
#   Tone      a pitch in Hz, for a tone. Leave out for noise.
#   ToneEnd   the pitch it slides to
#   LowPass   for noise: keep what is below this many Hz, which makes it duller
#   HighPass  for noise: keep what is above this many Hz, which makes it thinner
# Versions makes that many files, each a little higher or lower than the last.
$recipes = @(
    @{ File = 'weapons/rifle/fire'; Seconds = 0.24; Versions = 3; Layers = @(
        @{ Gain = 1.0; Decay = 0.030; LowPass = 5000; HighPass = 300 },
        @{ Gain = 0.8; Decay = 0.045; Tone = 190; ToneEnd = 70 },
        @{ Gain = 0.25; Decay = 0.110; LowPass = 1500 }) },
    @{ File = 'weapons/pistol/fire'; Seconds = 0.24; Versions = 2; Layers = @(
        @{ Gain = 1.0; Decay = 0.022; LowPass = 7000; HighPass = 500 },
        @{ Gain = 0.7; Decay = 0.035; Tone = 270; ToneEnd = 110 },
        @{ Gain = 0.2; Decay = 0.090; LowPass = 2200 }) },
    @{ File = 'weapons/rifle/reload'; Seconds = 0.55; Versions = 1; Layers = @(
        @{ Gain = 0.7; Decay = 0.004; HighPass = 2000 },
        @{ Gain = 0.3; Decay = 0.060; Start = 0.18; LowPass = 3000; HighPass = 600 },
        @{ Gain = 1.0; Decay = 0.006; Start = 0.42; HighPass = 1500 },
        @{ Gain = 0.4; Decay = 0.012; Start = 0.42; Tone = 900 }) },
    @{ File = 'weapons/pistol/reload'; Seconds = 0.42; Versions = 1; Layers = @(
        @{ Gain = 0.7; Decay = 0.004; HighPass = 2500 },
        @{ Gain = 1.0; Decay = 0.005; Start = 0.30; HighPass = 2000 },
        @{ Gain = 0.4; Decay = 0.010; Start = 0.30; Tone = 1200 }) },
    @{ File = 'weapons/empty'; Seconds = 0.06; Versions = 1; Layers = @(
        @{ Gain = 1.0; Decay = 0.003; HighPass = 3000 },
        @{ Gain = 0.5; Decay = 0.004; Tone = 2500 }) },
    @{ File = 'weapons/ready'; Seconds = 0.20; Versions = 1; Layers = @(
        @{ Gain = 0.8; Decay = 0.005; HighPass = 1500 },
        @{ Gain = 1.0; Decay = 0.006; Start = 0.09; HighPass = 1200 },
        @{ Gain = 0.3; Decay = 0.015; Start = 0.09; Tone = 700 }) },
    @{ File = 'effects/bullet_impact'; Seconds = 0.12; Versions = 3; Layers = @(
        @{ Gain = 1.0; Decay = 0.010; LowPass = 6000; HighPass = 800 },
        @{ Gain = 0.4; Decay = 0.015; Tone = 1400; ToneEnd = 600 }) },
    @{ File = 'effects/grenade_bounce'; Seconds = 0.15; Versions = 2; Layers = @(
        @{ Gain = 0.8; Decay = 0.030; Tone = 1900 },
        @{ Gain = 0.5; Decay = 0.020; Tone = 2850 },
        @{ Gain = 0.6; Decay = 0.005; HighPass = 1000 }) },
    @{ File = 'effects/explosion'; Seconds = 1.30; Versions = 2; Layers = @(
        @{ Gain = 0.8; Decay = 0.020; LowPass = 6000 },
        @{ Gain = 1.0; Decay = 0.250; LowPass = 900 },
        @{ Gain = 1.0; Decay = 0.300; Tone = 75; ToneEnd = 30 },
        @{ Gain = 0.5; Decay = 0.550; LowPass = 300 }) },
    @{ File = 'effects/footstep'; Seconds = 0.14; Versions = 4; Layers = @(
        @{ Gain = 1.0; Decay = 0.018; LowPass = 700 },
        @{ Gain = 0.6; Decay = 0.025; Tone = 95; ToneEnd = 55 },
        @{ Gain = 0.25; Decay = 0.008; LowPass = 4000; HighPass = 1200 }) },
    @{ File = 'effects/door_open'; Seconds = 0.80; Versions = 1; Layers = @(
        @{ Gain = 0.5; Decay = 0.012; HighPass = 1500 },
        @{ Gain = 0.6; Decay = 0.450; Tone = 110; ToneEnd = 190 },
        @{ Gain = 0.3; Decay = 0.350; LowPass = 1800; HighPass = 500 }) },
    @{ File = 'effects/door_close'; Seconds = 0.80; Versions = 1; Layers = @(
        @{ Gain = 0.6; Decay = 0.450; Tone = 190; ToneEnd = 100 },
        @{ Gain = 0.3; Decay = 0.350; LowPass = 1800; HighPass = 500 },
        @{ Gain = 0.9; Decay = 0.030; Start = 0.62; LowPass = 900 },
        @{ Gain = 0.4; Decay = 0.010; Start = 0.62; HighPass = 1500 }) },

    # New recipes go at the end: the noise is one long run of numbers, so one added in the middle changes every sound after it.
    @{ File = 'effects/vehicle_hit'; Seconds = 0.35; Versions = 2; Layers = @(
        @{ Gain = 1.0; Decay = 0.040; Tone = 110; ToneEnd = 55 },
        @{ Gain = 0.8; Decay = 0.025; LowPass = 1200 },
        @{ Gain = 0.4; Decay = 0.060; LowPass = 4000; HighPass = 900 }) },

    # The yard's music: a swell to start, a low drone that goes round, and a fall to end.
    @{ File = 'music/yard_start'; Seconds = 1.6; Versions = 1; Layers = @(
        @{ Gain = 0.5; Decay = 1.2; Tone = 55; ToneEnd = 110 },
        @{ Gain = 0.3; Decay = 1.0; Tone = 82; ToneEnd = 165 },
        @{ Gain = 0.15; Decay = 0.5; LowPass = 500 }) },
    @{ File = 'music/yard_loop'; Seconds = 4.0; Versions = 1; Layers = @(
        @{ Gain = 0.45; Decay = 60; Tone = 110 },
        @{ Gain = 0.25; Decay = 60; Tone = 165 },
        @{ Gain = 0.12; Decay = 60; Tone = 220 }) },
    @{ File = 'music/yard_end'; Seconds = 1.8; Versions = 1; Layers = @(
        @{ Gain = 0.5; Decay = 0.7; Tone = 110; ToneEnd = 55 },
        @{ Gain = 0.25; Decay = 0.6; Tone = 165; ToneEnd = 82 }) },

    # Glass breaking: a crack, and bits ringing as they land.
    @{ File = 'effects/glass_break'; Seconds = 0.70; Versions = 2; Layers = @(
        @{ Gain = 1.0; Decay = 0.020; HighPass = 2500 },
        @{ Gain = 0.5; Decay = 0.050; Tone = 3300 },
        @{ Gain = 0.4; Decay = 0.060; Start = 0.08; Tone = 4400 },
        @{ Gain = 0.35; Decay = 0.070; Start = 0.19; Tone = 5200 },
        @{ Gain = 0.3; Decay = 0.090; Start = 0.33; Tone = 3900 },
        @{ Gain = 0.3; Decay = 0.150; Start = 0.05; HighPass = 5000 }) },

    # The player's warning sounds. All but the first go round, so each is as long as one round of it.
    @{ File = 'hud/shield_hit'; Seconds = 0.20; Versions = 1; Layers = @(
        @{ Gain = 0.8; Decay = 0.040; Tone = 950; ToneEnd = 380 },
        @{ Gain = 0.4; Decay = 0.020; LowPass = 5000; HighPass = 1200 }) },
    @{ File = 'hud/shield_charging'; Seconds = 1.0; Versions = 1; Layers = @(
        @{ Gain = 0.35; Decay = 60; Tone = 220 },
        @{ Gain = 0.2; Decay = 60; Tone = 330 },
        @{ Gain = 0.1; Decay = 60; Tone = 440 }) },
    @{ File = 'hud/shield_low'; Seconds = 0.60; Versions = 1; Layers = @(
        @{ Gain = 0.6; Decay = 0.060; Tone = 880 }) },
    @{ File = 'hud/shield_empty'; Seconds = 0.40; Versions = 1; Layers = @(
        @{ Gain = 0.6; Decay = 0.050; Tone = 1100 },
        @{ Gain = 0.6; Decay = 0.050; Start = 0.20; Tone = 830 }) },
    @{ File = 'hud/health_low'; Seconds = 0.90; Versions = 1; Layers = @(
        @{ Gain = 1.0; Decay = 0.050; Tone = 62; ToneEnd = 44 },
        @{ Gain = 0.8; Decay = 0.060; Start = 0.24; Tone = 56; ToneEnd = 40 },
        @{ Gain = 0.2; Decay = 0.030; LowPass = 200 }) },

    # A weapon that works by heat: its shot, and the hiss when it overheats.
    @{ File = 'weapons/coil/fire'; Seconds = 0.22; Versions = 3; Layers = @(
        @{ Gain = 0.9; Decay = 0.045; Tone = 760; ToneEnd = 240 },
        @{ Gain = 0.5; Decay = 0.030; Tone = 1520; ToneEnd = 480 },
        @{ Gain = 0.3; Decay = 0.025; LowPass = 4000; HighPass = 900 }) },
    @{ File = 'weapons/coil/overheat'; Seconds = 0.80; Versions = 1; Layers = @(
        @{ Gain = 0.9; Decay = 0.280; HighPass = 3200 },
        @{ Gain = 0.3; Decay = 0.200; Tone = 300; ToneEnd = 140 }) },

    # On metal: a step rings, and a shot pings off.
    @{ File = 'effects/footstep_metal'; Seconds = 0.20; Versions = 4; Layers = @(
        @{ Gain = 0.8; Decay = 0.012; LowPass = 2500; HighPass = 300 },
        @{ Gain = 0.5; Decay = 0.045; Tone = 620 },
        @{ Gain = 0.3; Decay = 0.035; Tone = 1130 },
        @{ Gain = 0.4; Decay = 0.020; Tone = 140; ToneEnd = 90 }) },
    @{ File = 'effects/bullet_impact_metal'; Seconds = 0.22; Versions = 3; Layers = @(
        @{ Gain = 0.9; Decay = 0.006; HighPass = 2000 },
        @{ Gain = 0.7; Decay = 0.050; Tone = 2300; ToneEnd = 2100 },
        @{ Gain = 0.4; Decay = 0.040; Tone = 3650 },
        @{ Gain = 0.3; Decay = 0.015; LowPass = 5000; HighPass = 900 }) },

    # New recipes go at the end, so that the ones before them keep the random numbers they had.
    # The buggy: an engine that goes round, a wheel slipping, and coming down on its springs. The engine's
    # tones each fit a whole number of times into its two seconds, so it goes round without a click.
    @{ File = 'vehicles/buggy/engine'; Seconds = 2.0; Versions = 1; Layers = @(
        @{ Gain = 0.5; Decay = 60; Tone = 55 },
        @{ Gain = 0.3; Decay = 60; Tone = 82.5 },
        @{ Gain = 0.3; Decay = 60; Tone = 110 },
        @{ Gain = 0.1; Decay = 60; Tone = 165 }) },
    @{ File = 'vehicles/tire_slip'; Seconds = 0.30; Versions = 2; Layers = @(
        @{ Gain = 0.8; Decay = 0.100; LowPass = 3500; HighPass = 900 },
        @{ Gain = 0.2; Decay = 0.060; Tone = 1300; ToneEnd = 900 }) },
    @{ File = 'vehicles/suspension'; Seconds = 0.35; Versions = 2; Layers = @(
        @{ Gain = 1.0; Decay = 0.050; Tone = 90; ToneEnd = 45 },
        @{ Gain = 0.4; Decay = 0.030; LowPass = 1200 },
        @{ Gain = 0.3; Decay = 0.015; Start = 0.07; Tone = 420 }) },

    # The dropship's engines: a higher, thinner note than the buggy's, which also goes round without a click.
    @{ File = 'vehicles/dropship/engine'; Seconds = 2.0; Versions = 1; Layers = @(
        @{ Gain = 0.4; Decay = 60; Tone = 98 },
        @{ Gain = 0.3; Decay = 60; Tone = 147 },
        @{ Gain = 0.25; Decay = 60; Tone = 294 },
        @{ Gain = 0.12; Decay = 60; Tone = 441 }) },

    # A weapon's zoom: a short rising note going in, and a falling one coming out.
    @{ File = 'weapons/zoom_in'; Seconds = 0.12; Versions = 1; Layers = @(
        @{ Gain = 1.0; Decay = 0.030; Tone = 700; ToneEnd = 1400 },
        @{ Gain = 0.3; Decay = 0.004; HighPass = 3000 }) },
    @{ File = 'weapons/zoom_out'; Seconds = 0.12; Versions = 1; Layers = @(
        @{ Gain = 1.0; Decay = 0.030; Tone = 1400; ToneEnd = 700 },
        @{ Gain = 0.3; Decay = 0.004; HighPass = 3000 }) }
)

# Adds up the layers of a recipe. Pitch makes every tone and filter that much higher.
function New-Sound([hashtable]$Recipe, [int]$Seed, [double]$Pitch) {
    $count = [int]($Recipe.Seconds * $Rate)
    $samples = New-Object 'double[]' $count
    $random = New-Object System.Random $Seed
    foreach ($layer in $Recipe.Layers) {
        $start = [int]([double]$layer.Start * $Rate)
        $gain = [double]$layer.Gain
        $decay = [double]$layer.Decay
        $tone = [double]$layer.Tone * $Pitch
        $toneEnd = if ($layer.ToneEnd) { [double]$layer.ToneEnd * $Pitch } else { $tone }
        $lowMix = if ($layer.LowPass) { 1 - [Math]::Exp(-2 * [Math]::PI * $layer.LowPass * $Pitch / $Rate) } else { 1.0 }
        $highMix = if ($layer.HighPass) { 1 - [Math]::Exp(-2 * [Math]::PI * $layer.HighPass * $Pitch / $Rate) } else { 0.0 }
        $low = 0.0
        $high = 0.0
        $phase = 0.0
        for ($i = $start; $i -lt $count; $i++) {
            $time = ($i - $start) / $Rate
            $level = $gain * [Math]::Exp(-$time / $decay)
            if ($level -lt 0.0005) {
                break
            }

            if ($tone -gt 0) {
                $phase += 2 * [Math]::PI * ($toneEnd + ($tone - $toneEnd) * [Math]::Exp(-$time / $decay)) / $Rate
                $value = [Math]::Sin($phase)
            }
            else {
                $low += $lowMix * ($random.NextDouble() * 2 - 1 - $low)
                $high += $highMix * ($low - $high)
                $value = $low - $high
            }

            # A thousandth of a second to come in, so that it does not start with a click.
            $samples[$i] += $value * $level * [Math]::Min($time / 0.001, 1)
        }
    }

    return , $samples
}

# Writes samples as a 16-bit mono WAV file, as loud as it can be without clipping.
function Save-Sound([string]$Path, [double[]]$Samples) {
    $peak = 0.0001
    foreach ($sample in $Samples) {
        $peak = [Math]::Max($peak, [Math]::Abs($sample))
    }

    $fade = [int]($Rate * 0.005)
    $stream = [System.IO.File]::Create($Path)
    $writer = New-Object System.IO.BinaryWriter($stream)
    try {
        $writer.Write([System.Text.Encoding]::ASCII.GetBytes('RIFF'))
        $writer.Write([int](36 + $Samples.Length * 2))
        $writer.Write([System.Text.Encoding]::ASCII.GetBytes('WAVEfmt '))
        $writer.Write([int]16)
        $writer.Write([int16]1)
        $writer.Write([int16]1)
        $writer.Write([int]$Rate)
        $writer.Write([int]($Rate * 2))
        $writer.Write([int16]2)
        $writer.Write([int16]16)
        $writer.Write([System.Text.Encoding]::ASCII.GetBytes('data'))
        $writer.Write([int]($Samples.Length * 2))
        for ($i = 0; $i -lt $Samples.Length; $i++) {
            # The last few thousandths fade out, so that it does not end with a click either.
            $end = [Math]::Min(($Samples.Length - 1 - $i) / $fade, 1)
            $writer.Write([int16][Math]::Round($Samples[$i] / $peak * $end * 29000))
        }
    }
    finally {
        $writer.Dispose()
    }
}

$Folder = [System.IO.Path]::GetFullPath($Folder)
$seed = 1
foreach ($recipe in $recipes) {
    for ($version = 1; $version -le $recipe.Versions; $version++) {
        # Spread the versions a little either side of the recipe's own pitch.
        $pitch = 1 + 0.07 * ($version - ($recipe.Versions + 1) / 2)
        $name = if ($recipe.Versions -gt 1) { '{0}_{1}.wav' -f $recipe.File, $version } else { '{0}.wav' -f $recipe.File }
        $path = Join-Path $Folder $name
        [void][System.IO.Directory]::CreateDirectory([System.IO.Path]::GetDirectoryName($path))
        Save-Sound $path (New-Sound $recipe $seed $pitch)
        Write-Output "wrote $name"
        $seed++
    }
}
