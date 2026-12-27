param(
    [string]$Out = "$PSScriptRoot\..\artifacts\extension",   # where the .vsix files go
    [string[]]$Targets = @('win-x64', 'win-arm64', 'linux-x64', 'osx-arm64'),  # the programs to publish, one VSIX each
    [switch]$SkipPublish                                     # reuse editors\vscode\bin from the last run (one target)
)
# Cantoria as a VS Code extension (editors\vscode): the `cantoria` program published
# self-contained for each target into editors\vscode\bin\<rid>, the extension compiled, and one
# `vsce package --target <platform>` per target, each VSIX carrying its own program only (the
# bin folder is remade per target). Packages only; publishing to the Marketplace is the owner's
# (`vsce publish --packagePath <vsix>` per file, with the publisher's PAT).
#
# win-x64 and win-arm64 are built on the DirectML package of ONNX Runtime (roadmap B3): its native
# library runs the CPU provider too, so one program sings on DirectML where there is a DirectX 12
# device and on the CPU elsewhere (about 21 MB more than the CPU package). linux-x64 and osx-arm64
# take the CPU package (CoreML is inside it on macOS). Cross-publishing from Windows is enough: no
# trimming, no native AOT. ⚠️ A VSIX packed here carries no file modes, so the extension gives the
# program its execute bit before the first start on Linux and macOS (engine.ts).
$ErrorActionPreference = 'Stop'
$root = Resolve-Path "$PSScriptRoot\.."
$ext = "$root\editors\vscode"
$vsceTarget = @{ 'win-x64' = 'win32-x64'; 'linux-x64' = 'linux-x64'; 'osx-arm64' = 'darwin-arm64'; 'linux-arm64' = 'linux-arm64'; 'osx-x64' = 'darwin-x64'; 'win-arm64' = 'win32-arm64' }

# The extension's version is the program's: one number for one release.
$programVersion = ([xml](Get-Content "$root\src\Cantoria.Cli\Cantoria.Cli.csproj" -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$pkg = Get-Content "$ext\package.json" -Raw | ConvertFrom-Json
if ("$programVersion" -ne $pkg.version) { throw "editors/vscode/package.json is $($pkg.version), the program ${programVersion}: make them one" }

Push-Location $ext
try {
    if (-not (Test-Path "$ext\node_modules")) {
        cmd /d /s /c "npm install < NUL"
        if ($LASTEXITCODE -ne 0) { throw "npm install failed" }
    }
    cmd /d /s /c "npm run check-types < NUL"
    if ($LASTEXITCODE -ne 0) { throw "check-types failed" }
    cmd /d /s /c "node esbuild.js --production < NUL"
    if ($LASTEXITCODE -ne 0) { throw "esbuild failed" }
    New-Item -ItemType Directory -Force $Out | Out-Null

    foreach ($rid in $Targets) {
        if (-not $vsceTarget.ContainsKey($rid)) { throw "no VS Code platform for $rid (known: $($vsceTarget.Keys -join ', '))" }
        $bin = "$ext\bin\$rid"
        if (-not $SkipPublish) {
            if (Test-Path "$ext\bin") { Remove-Item -Recurse -Force "$ext\bin" }
            $windows = $rid.StartsWith('win')
            $dml = if ($windows) { '-p:UseDirectML=true' } else { '' }
            cmd /d /s /c "dotnet publish `"$root\src\Cantoria.Cli`" -c Release -r $rid --self-contained $dml -o `"$bin`" -v q -nologo < NUL"
            if ($LASTEXITCODE -ne 0) { throw "dotnet publish $rid failed" }
            Get-ChildItem $bin -Filter *.pdb | Remove-Item
            # The licenses of what is bundled: the VSIX is all a user receives, and the packages' copies stay on this machine.
            $packages = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { "$HOME\.nuget\packages" }
            $libraries = (Get-Content "$bin\cantoria.deps.json" -Raw | ConvertFrom-Json).libraries.PSObject.Properties.Name
            function Script:PackageDir([string]$id) {
                $found = $libraries | Where-Object { $_ -like "$id/*" } | Select-Object -First 1
                if (-not $found) { throw "$id is not among the program's libraries" }
                "$packages\$($id.ToLowerInvariant())\$($found.Split('/')[1])"
            }
            $runtime = (Get-Content "$bin\cantoria.runtimeconfig.json" -Raw | ConvertFrom-Json).runtimeOptions.includedFrameworks[0].version
            $onnxId = if ($windows) { 'Microsoft.ML.OnnxRuntime.DirectML' } else { 'Microsoft.ML.OnnxRuntime' }
            $copies = @{
                'dotnet-LICENSE.txt'                 = "$packages\microsoft.netcore.app.runtime.$rid\$runtime\LICENSE.TXT"
                'dotnet-THIRD-PARTY-NOTICES.txt'     = "$packages\microsoft.netcore.app.runtime.$rid\$runtime\THIRD-PARTY-NOTICES.TXT"
                'onnxruntime-LICENSE.txt'            = "$(PackageDir $onnxId)\LICENSE"
                'onnxruntime-ThirdPartyNotices.txt'  = "$(PackageDir $onnxId)\ThirdPartyNotices.txt"
                # (18.1.2's package names its license as an expression, MIT, and carries no text: this is the
                # LICENSE.txt of the commit its nuspec names, 96e95091 for 18.1.2, the same text 15.1.2 carried)
                'YamlDotNet-LICENSE.txt'             = "$root\tools\licenses\YamlDotNet-LICENSE.txt"
            }
            if ($windows) {
                # (DirectML reaches the program as a native file, so the program's libraries do not name it: ONNX Runtime's package says which)
                $directMl = [regex]::Match((Get-Content "$(PackageDir $onnxId)\$($onnxId.ToLowerInvariant()).nuspec" -Raw), '<dependency id="Microsoft\.AI\.DirectML" version="\[?([^",\]]+)').Groups[1].Value
                if (-not $directMl) { throw "no DirectML version in the $onnxId package" }
                $copies['DirectML-LICENSE.txt'] = "$packages\microsoft.ai.directml\$directMl\LICENSE.txt"
                $copies['DirectML-ThirdPartyNotices.txt'] = "$packages\microsoft.ai.directml\$directMl\ThirdPartyNotices.txt"
            }
            New-Item -ItemType Directory -Force "$bin\licenses" | Out-Null
            foreach ($name in $copies.Keys) { Copy-Item -LiteralPath $copies[$name] "$bin\licenses\$name" }
        }
        $exe = if ($rid.StartsWith('win')) { 'cantoria.exe' } else { 'cantoria' }
        if (-not (Test-Path "$bin\$exe")) { throw "$bin\$exe is missing" }
        if ($rid.StartsWith('win') -and -not (Test-Path "$bin\DirectML.dll")) { throw "$bin\DirectML.dll is missing: the DirectML package did not copy it (PlatformTarget?)" }
        # Each native library built for its rid's machine (PE: x64 0x8664, ARM64 0xAA64): a library of another
        # build's rid was copied without a word before the publish's rid reached Cantoria.Core (CantoriaRid).
        if ($rid.StartsWith('win')) {
            $machine = if ($rid -eq 'win-arm64') { 0xAA64 } else { 0x8664 }
            foreach ($dll in Get-ChildItem $bin -Filter *.dll | Where-Object Name -in 'onnxruntime.dll', 'DirectML.dll', 'cantoria_sinsy.dll', 'cantoria_world.dll') {
                $bytes = [IO.File]::ReadAllBytes($dll.FullName)
                $found = [BitConverter]::ToUInt16($bytes, [BitConverter]::ToInt32($bytes, 0x3c) + 4)
                if ($found -ne $machine) { throw ("{0} is built for machine 0x{1:X4}, not {2}" -f $dll.FullName, $found, $rid) }
            }
        }
        # The native libraries (one build per platform: tools/build-native.ps1 there, into native\out\<rid>):
        # the Sinsy engine and WORLD, which the UTAU engine sings with.
        $lib = { param($name) if ($rid.StartsWith('win')) { "$name.dll" } elseif ($rid.StartsWith('osx')) { "lib$name.dylib" } else { "lib$name.so" } }
        $sinsy = & $lib 'cantoria_sinsy'
        $world = & $lib 'cantoria_world'
        if (-not (Test-Path "$bin\$sinsy") -or -not (Test-Path "$bin\sinsy-dic\japanese.utf_8.table") -or -not (Test-Path "$bin\$world")) {
            throw "$bin has not the native libraries ($sinsy, sinsy-dic, $world): build them on that platform with tools/build-native.ps1 and put native\out\$rid here (the release workflow does)"
        }
        $size = (Get-ChildItem $bin -Recurse -File | Measure-Object Length -Sum).Sum / 1MB
        "{0}: program {1}, bin {2:F1} MB" -f $rid, $programVersion, $size
        cmd /d /s /c "npx --yes @vscode/vsce@4.1.1 package --target $($vsceTarget[$rid]) --out `"$Out`" < NUL"
        if ($LASTEXITCODE -ne 0) { throw "vsce package $rid failed" }
    }
} finally { Pop-Location }
Get-ChildItem $Out -Filter "*-$programVersion.vsix" | ForEach-Object { "{0} {1:F1} MB" -f $_.Name, ($_.Length / 1MB) }
