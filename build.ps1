param([Parameter(Mandatory=$true)][string]$KspRoot)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$KspRoot = (Resolve-Path -LiteralPath $KspRoot).Path
if (!(Test-Path "$KspRoot\KSP_x64_Data\Managed\Assembly-CSharp.dll")) { throw 'Select the KSP 1 installation folder.' }

New-Item .build -ItemType Directory -Force | Out-Null
$zip='.build\quickjs-amalgam.zip'
if (!(Test-Path $zip)) {
    Invoke-WebRequest 'https://github.com/quickjs-ng/quickjs/releases/download/v0.18.0/quickjs-amalgam.zip' -OutFile $zip
}
if ((Get-FileHash $zip).Hash -ne '6C05066A6B62B483E2BA0F83D7A16688C6958182B214BFD693529434CEF84A9E') {
    throw 'QuickJS source hash mismatch'
}
Expand-Archive -LiteralPath $zip -DestinationPath .build\qjs -Force
if (!(Test-Path node_modules/typescript/lib/typescript.js) -or
    (Get-Content -Raw node_modules/typescript/package.json | ConvertFrom-Json).version -ne '5.9.3') {
    npm.cmd ci --ignore-scripts --no-fund --no-audit
    if ($LASTEXITCODE) { throw 'TypeScript install failed' }
}
node model.cjs
if ($LASTEXITCODE) { throw 'Model generation failed' }
node node_modules/typescript/bin/tsc --strict --noEmit --lib ES2020 --target ES2020 --module commonjs Programs/ksl.d.ts examples/dashboard/main.ts experiments/TinyDrone/overdrive/main.ts
if ($LASTEXITCODE) { throw "Vehicle script checks failed" }
node node_modules/typescript/bin/tsc -p Programs
if ($LASTEXITCODE) { throw 'Type checks failed' }
& .\native\build.cmd
if ($LASTEXITCODE) { throw 'Native build failed' }
dotnet build KSL.csproj -c Release "-p:KspRoot=$KspRoot" -v:q
if ($LASTEXITCODE) { throw 'Plugin build failed' }
dotnet build tests/Tests.csproj -c Release -v:q
if ($LASTEXITCODE) { throw 'Test build failed' }
& .\tests\bin\Release\net472\Tests.exe
if ($LASTEXITCODE) { throw 'Tests failed' }

# Start each package from an empty folder. Never package the game or a local user's files.
$out = ".build\package-$([guid]::NewGuid())"
$mod = "$out\GameData\KSL"
$data = "$mod\PluginData"
New-Item -ItemType Directory -Force dist,"$mod\Plugins","$mod\Parts","$data\Programs\assent","$mod\Notices" | Out-Null
Copy-Item bin\Release\net472\KSL.dll "$mod\Plugins"
Copy-Item Parts\SampleCollector.cfg,Parts\FlightComputer.cfg,Parts\terminal.mu,Parts\kslPalette.png "$mod\Parts"
Copy-Item .build\KslEngine.win64 $data
Copy-Item Programs\tsconfig.json,Programs\ksl.d.ts "$data\Programs"
Copy-Item Programs\assent\main.ts "$data\Programs\assent"
Copy-Item Programs\hoverslam,Programs\grassHopper,Programs\deorbit,Programs\orbitalSlam,Programs\Hover -Destination "$data\Programs" -Recurse
Copy-Item node_modules\typescript\LICENSE.txt "$mod\Notices\TypeScript.txt"
Copy-Item node_modules\typescript\ThirdPartyNoticeText.txt "$mod\Notices"
$source = Get-Content -Encoding UTF8 -Raw .build\qjs\quickjs-amalgam.c
$notices = [regex]::Matches($source,'(?s)/\*.*?\*/') | ForEach-Object Value | Where-Object {$_ -match 'Copyright|Permission is hereby granted'} | Select-Object -Unique
if (!$notices) { throw 'Missing attribution' }
Set-Content "$mod\Notices\QuickJS-NG.txt" -Value $notices -Encoding UTF8
$manual = Get-Content -Raw -Encoding UTF8 docs\flight-manual.md
$manual = $manual.Replace('](../', '](https://github.com/TurtleBotDev/KSL/blob/main/').Replace('](API.md)', '](https://github.com/TurtleBotDev/KSL/blob/main/docs/API.md)')
Set-Content -Encoding UTF8 -LiteralPath "$mod\README.md" -Value $manual
Compress-Archive -Path "$out\GameData" -DestinationPath dist\KSL-0.11.3-win64.zip -Force

$src = "$out\KSL"
$demoSource = "$src\experiments\TinyDrone"
New-Item -ItemType Directory -Force "$src\tests",$demoSource | Out-Null
Copy-Item src,runtime,native,Parts,Programs,docs,examples -Recurse -Destination $src
Copy-Item model.cjs,build.ps1,KSL.csproj,package*.json,README.md,.gitignore,.gitattributes $src
Copy-Item -LiteralPath "experiments\TinyDrone\Tiny Drone - Overdrive.craft",experiments\TinyDrone\OVERDRIVE.md,experiments\TinyDrone\overdrive.py -Destination $demoSource
Copy-Item experiments\TinyDrone\overdrive -Destination $demoSource -Recurse
Copy-Item tests\*.cs,tests\*.csproj "$src\tests"
Compress-Archive -Path $src -DestinationPath dist\KSL-0.11.3-source.zip -Force

$drone="$out\Overdrive"
New-Item -ItemType Directory -Force "$drone\Ships\VAB" | Out-Null
Copy-Item "$out\GameData" -Destination $drone -Recurse
Copy-Item -LiteralPath "experiments\TinyDrone\Tiny Drone - Overdrive.craft" -Destination "$drone\Ships\VAB"
Copy-Item experiments\TinyDrone\overdrive -Destination "$drone\GameData\KSL\PluginData\Programs" -Recurse
Copy-Item experiments\TinyDrone\OVERDRIVE.md -Destination "$drone\Tiny Drone.md"
Compress-Archive -Path "$drone\*" -DestinationPath dist\KSL-Overdrive-0.11.3.zip -Force
Write-Host 'Built KSL 0.11.3 for Windows, source and Tiny Drone.'
