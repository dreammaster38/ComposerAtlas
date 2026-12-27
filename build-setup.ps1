param([string]$Version = '1.0.0')
$ErrorActionPreference = 'Stop'
$app = Join-Path $PSScriptRoot 'src\ComposerAtlas.App'
$publish = Join-Path $PSScriptRoot 'dist\publish'
$output = Join-Path $PSScriptRoot 'dist\setup'
if (Test-Path -LiteralPath $publish) { Remove-Item -LiteralPath $publish -Recurse -Force }

$options = @(
    '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true', '-o', $publish
    '-p:Platform=x64', "-p:Version=$Version"
    # Ohne diese Option fehlen App.xbf und die .pri-Datei im Publish, und die App stürzt beim Start ab.
    '-p:EnableMsixTooling=true'
)
dotnet publish (Join-Path $app 'ComposerAtlas.App.csproj') @options
if ($LASTEXITCODE) { throw 'Publish fehlgeschlagen.' }
foreach ($file in 'ComposerAtlas.App.exe', 'ComposerAtlas.App.pri', 'ComposerAtlas.Preview.exe', 'PluginAtlas.Scanner.Native.exe', 'VST3-SDK-LICENSE.txt') {
    if (!(Test-Path -LiteralPath (Join-Path $publish $file))) { throw "$file fehlt. Zuerst ComposerAtlas.Preview (native/) und den Scanner von Plugin Atlas (build-native.ps1) als Release bauen." }
}

Push-Location $PSScriptRoot
try {
    dotnet tool restore
    if ($LASTEXITCODE) { throw 'vpk konnte nicht wiederhergestellt werden.' }
    # Die packId ist zugleich der Installationsordner unter %LocalAppData%.
    # Sie darf nicht 'ComposerAtlas' heißen, dort liegen die Nutzerdaten.
    dotnet vpk pack --packId ComposerAtlasApp --packVersion $Version --packTitle 'Composer Atlas' --packAuthors 'Composer Atlas' `
        --packDir $publish --mainExe ComposerAtlas.App.exe --icon (Join-Path $app 'Assets\ComposerAtlas.ico') --runtime win-x64 --outputDir $output
    if ($LASTEXITCODE) { throw 'Setup konnte nicht erstellt werden.' }
}
finally { Pop-Location }
Get-ChildItem -LiteralPath $output -Filter *Setup.exe
