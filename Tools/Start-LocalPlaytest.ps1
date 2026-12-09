# Run with Windows PowerShell 5.1 or later from a local game installation.
[CmdletBinding()]
param([switch]$PrepareOnly, [switch]$JoinRoom, [switch]$Practice, [switch]$VerifyBuffs, [switch]$VerifyCurses, [switch]$VerifySession, [switch]$VerifyResume, [switch]$VerifyCourtyard, [switch]$WithSLAndBasicMethods)

$ErrorActionPreference = 'Stop'
if ($VerifyCurses) { $VerifyBuffs = $true }
$project = (Resolve-Path "$PSScriptRoot/..").Path
$game = (Resolve-Path "$project/../../..").Path
$package = Join-Path $game 'Mod/MultiplayerDeck'
$test = Join-Path $project 'bin/LocalPlaytest'
if ($VerifyCourtyard) { $test = Join-Path $project 'bin/CourtyardCheck' }
elseif ($VerifyBuffs) { $test = Join-Path $project 'bin/BuffCheck' }
elseif ($VerifyResume) { $test = Join-Path $project 'bin/ResumeCheck' }
$build = Join-Path $test 'build'
$variant = Join-Path $game 'x64/Master'
if (!(Test-Path "$variant/ChronoArk.exe")) { $variant = $game }
if (Get-Process ChronoArk -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$test\*" }) {
    throw '请先关闭上次打开的试玩窗口。'
}
& dotnet build "$project/MultiplayerDeck.csproj" --no-restore -v:q "/p:OutputPath=$build/" "/p:AssemblyName=MultiplayerDeck"
if ($LASTEXITCODE) { throw '试玩版 Mod 构建失败。' }
Add-Type -Path "$package/Assemblies/Mono.Cecil.dll"

function Copy-Tree($source, $dest, $options) {
    & robocopy $source $dest /E /XJ /R:1 /W:1 /NFL /NDL /NJH /NJS /NP @options | Out-Null
    if ($LASTEXITCODE -gt 7) { throw "无法复制 $source" }
}

# Unity 2018 stores the company and product as consecutive length-prefixed strings.
function Set-TestProduct($path, $name) {
    $bytes = [IO.File]::ReadAllBytes($path)
    $text = [Text.Encoding]::ASCII.GetString($bytes)
    $marker = "AlFine" + [char]0 + [char]0 + [char]9 + [char]0 + [char]0 + [char]0 + 'ChronoArk'
    $offset = $text.IndexOf($marker, [StringComparison]::Ordinal)
    if ($offset -lt 0 -or $text.LastIndexOf($marker, [StringComparison]::Ordinal) -ne $offset) {
        throw 'Unity PlayerSettings 布局已变化，停止创建测试窗口。'
    }
    [Text.Encoding]::ASCII.GetBytes($name).CopyTo($bytes, $offset + $marker.Length - 9)
    [IO.File]::WriteAllBytes($path, $bytes)
}

function Get-TestHash($path) {
    $hash = [Security.Cryptography.SHA256]::Create()
    $stream = [IO.File]::OpenRead($path)
    try { [BitConverter]::ToString($hash.ComputeHash($stream)).Replace('-', '') }
    finally { $stream.Dispose(); $hash.Dispose() }
}

$stamp = (Get-TestHash $PSCommandPath) + (Get-TestHash "$game/ChronoArk_Data/Managed/Assembly-CSharp.dll") + (Get-TestHash "$game/ChronoArk_Data/globalgamemanagers")
$workshop = Join-Path $game '../../workshop/content/1188930'
$testMods = [ordered]@{ DebugMode = '2949757673'; QualityLife = '2949998001'; NoWakeUp = '3250423551' }
if ($WithSLAndBasicMethods) {
    $testMods['SLMod'] = '3035545751'
    $testMods['BasicMethods'] = '3345774100'
}
foreach ($role in 'Host','Peer') {
    $root = Join-Path $test $role
    $data = Join-Path $root 'ChronoArk_Data'
    $testDataRoot = Join-Path $root 'userdata'
    $null = New-Item -ItemType Directory -Force -Path "$testDataRoot/Save1BackUp", "$root/Mod"
    $name = if ($VerifyCourtyard) { "Yard_$role" } elseif ($VerifyBuffs) { "Buff_$role" } elseif ($VerifyResume) { "Load_$role" } else { "Deck_$role" }
    # DebugMode writes its command presets through Unity's own persistentDataPath.
    $unityData = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) "../LocalLow/AlFine/$name/Mod"
    $null = New-Item -ItemType Directory -Force -Path $unityData
    $settingsFile = "$testDataRoot/modsettings.json"
    $settings = if (Test-Path $settingsFile) { Get-Content $settingsFile -Raw -Encoding UTF8 | ConvertFrom-Json } else { [pscustomobject]@{enabled_Mods=@()} }
    $enabled = @($settings.enabled_Mods | Where-Object { $_ }) + 'MultiplayerDeck'
    foreach ($id in $testMods.Keys) {
        $source = Join-Path $workshop $testMods[$id]
        if (!(Test-Path "$source/ChronoArkMod.json")) { $source = Join-Path "$game/Mod" $id }
        if (!(Test-Path "$source/ChronoArkMod.json")) { Write-Warning "未安装试玩辅助 Mod $id"; continue }
        if ((Get-Content "$source/ChronoArkMod.json" -Raw -Encoding UTF8 | ConvertFrom-Json).id -ne $id) { throw "Mod 清单与 $id 不匹配" }
        Copy-Tree $source "$root/Mod/$id" @()
        $enabled += $id
    }
    $settings.enabled_Mods = @($enabled | Select-Object -Unique)
    [IO.File]::WriteAllText($settingsFile, ($settings | ConvertTo-Json -Depth 64))
    if ($VerifyCourtyard -or $VerifyBuffs) {
        $slot = Join-Path $project "bin/LocalPlaytest/$role/userdata/Save1.sav"
        if (Test-Path $slot) { Copy-Item -LiteralPath $slot -Destination "$testDataRoot/Save1.sav" -Force }
    }
    $marker = Join-Path $root "prepared.txt"
    if ((Test-Path $marker) -and (Get-Content $marker -Raw).Trim() -eq $stamp) {
        Copy-Tree $package "$root/Mod/MultiplayerDeck" @()
        Copy-Item "$build/MultiplayerDeck.dll" "$root/Mod/MultiplayerDeck/Assemblies/MultiplayerDeck.dll" -Force
        continue
    }
    # Only selected runtime directories are copied. The game root also contains this project.
    Get-ChildItem $variant -File | Where-Object { $_.Extension -in '.dll','.exe' } | Copy-Item -Destination $root -Force
    foreach ($folder in 'Mono','MonoBleedingEdge') {
        if (Test-Path "$variant/$folder") { Copy-Tree "$variant/$folder" "$root/$folder" @() }
    }
    Copy-Tree "$game/ChronoArk_Data" $data @('/XD','StandaloneWindows64','/XF','StreamingAssets.zip')
    $bundles = "$game/ChronoArk_Data/StreamingAssets/aa/StandaloneWindows64"
    $link = "$data/StreamingAssets/aa/StandaloneWindows64"
    if (!(Test-Path -LiteralPath $link)) { $null = New-Item -ItemType Junction -Path $link -Target $bundles }
    if ((Get-Item $link).LinkType -ne 'Junction' -or [IO.Path]::GetFullPath(@((Get-Item $link).Target)[0]) -ne [IO.Path]::GetFullPath($bundles)) {
        throw "测试资源目录未指向预期位置 $link"
    }
    Copy-Item "$game/ChronoArk_Data/globalgamemanagers" $data -Force
    Set-TestProduct "$data/globalgamemanagers" $name
    [IO.File]::WriteAllLines("$data/app.info", @('AlFine', $name))
    $boot = Get-Content "$game/ChronoArk_Data/boot.config" | Where-Object { $_ -notmatch '^single-instance=' }
    [IO.File]::WriteAllLines("$data/boot.config", [string[]]$boot)
    # Offline test copies do not initialize the Steam service or scan the live Workshop.
    $dll = 'Managed/Assembly-CSharp.dll'
    $resolver = [Mono.Cecil.DefaultAssemblyResolver]::new()
    $resolver.AddSearchDirectory("$game/ChronoArk_Data/Managed")
    $reader = [Mono.Cecil.ReaderParameters]::new()
    $reader.AssemblyResolver = $resolver
    $assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly("$game/ChronoArk_Data/$dll", $reader)
    foreach ($entry in @('SteamManager.Awake','SteamManager.OnEnable','SteamManager.OnDestroy','SteamManager.Update','ChronoArkMod.ModManager.ReadWorkShopMods')) {
        $dot = $entry.LastIndexOf('.')
        $method = $assembly.MainModule.GetType($entry.Substring(0,$dot)).Methods | Where-Object Name -eq $entry.Substring($dot+1)
        if (!$method -or $method.ReturnType.FullName -ne 'System.Void') { throw "入口已变化 $entry" }
        $method.Body = [Mono.Cecil.Cil.MethodBody]::new($method)
        $method.Body.GetILProcessor().Emit([Mono.Cecil.Cil.OpCodes]::Ret)
    }
    # Redirect the game assembly's save/modsettings/log reads as well as writes.
    $count = 0
    foreach ($type in $assembly.MainModule.GetTypes()) {
        foreach ($method in $type.Methods) {
            if (!$method.HasBody) { continue }
            foreach ($instruction in $method.Body.Instructions) {
                if ($instruction.OpCode.Code -eq 'Call' -and $instruction.Operand.FullName -eq 'System.String UnityEngine.Application::get_persistentDataPath()') {
                    $instruction.OpCode = [Mono.Cecil.Cil.OpCodes]::Ldstr
                    $instruction.Operand = $testDataRoot
                    $count++
                }
            }
        }
    }
    if (!$count) { throw '未找到存档路径入口。' }
    $assembly.Write("$data/$dll")
    $assembly.Dispose()
    $resolver.Dispose()
    Copy-Tree $package "$root/Mod/MultiplayerDeck" @()
    Copy-Item "$build/MultiplayerDeck.dll" "$root/Mod/MultiplayerDeck/Assemblies/MultiplayerDeck.dll" -Force
    Set-Content $marker $stamp
    Write-Host "$role 已准备好，独立存档 $testDataRoot"
}
# Test the same setting keys and translations as the DLL built from this checkout.
foreach ($role in 'Host','Peer') {
    $testMod = Join-Path $test "$role/Mod/MultiplayerDeck"
    Copy-Item "$project/ChronoArkMod.json" "$testMod/ChronoArkMod.json" -Force
    Copy-Item "$project/Localization/LangSystemDB.csv" "$testMod/Localization/LangSystemDB.csv" -Force
}
if (!$PrepareOnly) {
    foreach ($role in 'Host','Peer') {
        $root = Join-Path $test $role
        $arguments = @(
            '-screen-fullscreen','0','-screen-width','900','-screen-height','560',
            '-logFile','"userdata/output_log.txt"','-deck-playtest',$role
        )
        if ($JoinRoom -or $Practice -or $VerifyBuffs -or $VerifySession -or $VerifyResume -or $VerifyCourtyard) { $arguments += '-deck-auto-room' }
        if ($Practice -or $VerifyBuffs -or $VerifySession) { $arguments += '-deck-practice' }
        if ($VerifyCourtyard) { $arguments += '-deck-verify-courtyard' }
        if ($VerifySession) { $arguments += '-deck-verify-session' }
        if ($VerifyResume) { $arguments += '-deck-verify-resume' }
        if ($VerifyBuffs) { $arguments += '-deck-verify' }
        if ($VerifyCurses) { $arguments += '-deck-verify-curses' }
        Start-Process -FilePath "$root/ChronoArk.exe" -WorkingDirectory $root -ArgumentList $arguments
    }
}
