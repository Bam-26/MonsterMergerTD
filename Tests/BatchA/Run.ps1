param([string]$VisualStudioPath)
$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if (-not $VisualStudioPath) {
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    $VisualStudioPath = & $vswhere -latest -property installationPath
}
$compiler = Join-Path $VisualStudioPath 'MSBuild\Current\Bin\Roslyn\csc.exe'
$jsonLibrary = Join-Path $VisualStudioPath 'MSBuild\Current\Bin\Newtonsoft.Json.dll'
if (!(Test-Path -LiteralPath $compiler) -or !(Test-Path -LiteralPath $jsonLibrary)) {
    throw 'Requires the existing Visual Studio Roslyn compiler and Newtonsoft.Json. No packages are installed by this runner.'
}
$testRoot = Join-Path ([IO.Path]::GetTempPath()) ('MonsterMergerTD-BatchA-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $testRoot | Out-Null
Copy-Item -LiteralPath $jsonLibrary -Destination (Join-Path $testRoot 'Newtonsoft.Json.dll')
$sources = @(
    (Join-Path $repoRoot 'Assets\Script\Save\SaveSystem.cs'),
    (Join-Path $repoRoot 'Assets\Script\Save\SaveData.cs'),
    (Join-Path $repoRoot 'Assets\Script\Save\PersistenceManager.cs'),
    (Join-Path $repoRoot 'Assets\Script\Gem\GemManager.cs'),
    (Join-Path $repoRoot 'Assets\Script\Debug\GameDebugConfig.cs'),
    (Join-Path $repoRoot 'Assets\Script\Shop\ShopManager.cs'),
    (Join-Path $repoRoot 'Assets\Script\Shop\TroopDatabase.cs'),
    (Join-Path $PSScriptRoot 'UnityStubs.cs'),
    (Join-Path $PSScriptRoot 'Program.cs')
)
foreach ($mode in @('Release', 'Development', 'Editor')) {
    $exe = Join-Path $testRoot ($mode + '.exe')
    $compilerArgs = @('/nologo', '/langversion:9.0', '/target:exe', '/define:BATCH_A_TESTS', "/out:$exe", "/reference:$jsonLibrary")
    if ($mode -eq 'Development') { $compilerArgs += '/define:DEVELOPMENT_BUILD' }
    if ($mode -eq 'Editor') { $compilerArgs += '/define:UNITY_EDITOR' }
    & $compiler @compilerArgs @sources
    if ($LASTEXITCODE -ne 0) { throw "Compilation failed: $mode" }
    Write-Output "=== $mode ==="
    $modeRoot = Join-Path $testRoot ('MonsterMergerTD-BatchA-' + $mode)
    & $exe $modeRoot
    if ($LASTEXITCODE -ne 0) { throw "Tests failed: $mode" }
    $productionExe = Join-Path $testRoot ($mode + '-Production.exe')
    $productionArgs = @('/nologo', '/langversion:9.0', '/target:exe', "/out:$productionExe", "/reference:$jsonLibrary")
    if ($mode -eq 'Development') { $productionArgs += '/define:DEVELOPMENT_BUILD' }
    if ($mode -eq 'Editor') { $productionArgs += '/define:UNITY_EDITOR' }
    $productionSources = $sources | Where-Object { $_ -ne (Join-Path $PSScriptRoot 'Program.cs') }
    & $compiler @productionArgs @productionSources (Join-Path $PSScriptRoot 'ProductionSmoke.cs')
    if ($LASTEXITCODE -ne 0) { throw "Production-path compilation failed: $mode" }
    & $productionExe (Join-Path $testRoot ('MonsterMergerTD-BatchA-Production-' + $mode))
    if ($LASTEXITCODE -ne 0) { throw "Production smoke failed: $mode" }
}
$roslyn = Split-Path -Parent $compiler
$syntaxRefs = @('Microsoft.CodeAnalysis.dll', 'Microsoft.CodeAnalysis.CSharp.dll', 'System.Collections.Immutable.dll')
$syntaxArgs = @('/nologo', '/langversion:9.0', '/target:exe', "/out:$testRoot\SyntaxCheck.exe",
    "/reference:$VisualStudioPath\Common7\IDE\Remote Debugger\x64\netstandard.dll")
foreach ($name in $syntaxRefs) { $syntaxArgs += "/reference:$(Join-Path $roslyn $name)" }
foreach ($name in @('Microsoft.CodeAnalysis.dll', 'Microsoft.CodeAnalysis.CSharp.dll', 'System.Collections.Immutable.dll',
    'System.Memory.dll', 'System.Runtime.CompilerServices.Unsafe.dll', 'System.Reflection.Metadata.dll', 'System.Buffers.dll', 'System.Numerics.Vectors.dll')) {
    Copy-Item -LiteralPath (Join-Path $roslyn $name) -Destination (Join-Path $testRoot $name)
}
& $compiler @syntaxArgs (Join-Path $PSScriptRoot 'SyntaxCheck.cs')
if ($LASTEXITCODE -ne 0) { throw 'Syntax checker compilation failed' }
Copy-Item -LiteralPath ($compiler + '.config') -Destination (Join-Path $testRoot 'SyntaxCheck.exe.config')
& (Join-Path $testRoot 'SyntaxCheck.exe') (Join-Path $repoRoot 'Assets')
if ($LASTEXITCODE -ne 0) { throw 'Project syntax errors found' }
Write-Output "Isolated test artifacts: $testRoot"
