# Compiles the engine's own shaders. Each .fx file in src/Engine.Core/Shaders becomes a
# .mgfxo file beside it, which is what the engine loads. Both are kept in the repository,
# so nobody needs this script but whoever changes a shader.
#
#   powershell -File scripts/make-shaders.ps1
#
# It uses MonoGame's effect compiler, which is pinned in dotnet-tools.json at the root.
# "dotnet tool restore" fetches it the first time. Running this again writes the same files.
#
# The compiler writes the name of each source file into what it makes, just as it was
# given. So it is run from the shaders' own folder and given bare file names: then the
# compiled files are the same on every machine, and hold nobody's folder names.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    dotnet tool restore | Out-Null
    Push-Location (Join-Path $root 'src/Engine.Core/Shaders')
    try {
        foreach ($source in Get-ChildItem -Filter *.fx) {
            dotnet mgfxc $source.Name ([System.IO.Path]::ChangeExtension($source.Name, '.mgfxo')) /Profile:OpenGL
            if ($LASTEXITCODE -ne 0) { throw "$($source.Name) did not compile." }
        }
    }
    finally {
        Pop-Location
    }
}
finally {
    Pop-Location
}
