# Copyright (c) 2026 Thomas Guenther
#
# This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this
# file, You can obtain one at https://mozilla.org/MPL/2.0/.
#
# See the "License" section in README.md for details.

[CmdletBinding()]
param(
    [string] $LibraryRoot
)

$ErrorActionPreference = 'Stop'
$libraryName = 'EW Hollywood Strings Diamond'

if ($PSBoundParameters.ContainsKey('LibraryRoot')) {
    $libraries = @($LibraryRoot)
} else {
    $configPath = Join-Path $env:ProgramData 'East West/LibraryFolders.json'
    if (-not (Test-Path -LiteralPath $configPath -PathType Leaf)) {
        throw "EastWest configuration not found at '$configPath'. Supply -LibraryRoot."
    }

    $config = Get-Content -LiteralPath $configPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $libraries = @(
        foreach ($folder in $config.libraryFolders) {
            if ($folder.path) {
                Join-Path $folder.path $libraryName
            }
        }
    )
}

$violinDirectory = 'Hollywood Strings Instruments/1st Violins'
$availableLibraries = @(
    $libraries | Where-Object {
        $_ -and (Test-Path -LiteralPath (Join-Path $_ $violinDirectory) -PathType Container)
    }
)

if ($availableLibraries.Count -eq 0) {
    throw "The '$violinDirectory' folder was not found in '$libraryName'. Supply its installed location with -LibraryRoot."
}
if ($availableLibraries.Count -gt 1) {
    throw "Several installations of '$libraryName' were found. Select one with -LibraryRoot."
}

$root = (Get-Item -LiteralPath $availableLibraries[0]).FullName
$prefix = $root.TrimEnd('\', '/') + [System.IO.Path]::DirectorySeparatorChar
$patches = @(
    Get-ChildItem -LiteralPath (Join-Path $root $violinDirectory) -Recurse -File -Filter '*.ewi' |
        Sort-Object -Property FullName |
        ForEach-Object {
            [pscustomobject] @{
                Name = $_.BaseName
                RelativePath = $_.FullName.Substring($prefix.Length).Replace('\', '/')
            }
        }
)
if ($patches.Count -eq 0) {
    throw "No .ewi files were found in '$violinDirectory' under '$root'."
}

$patches
