# Copyright (c) 2026 Thomas Guenther
#
# This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this
# file, You can obtain one at https://mozilla.org/MPL/2.0/.
#
# See the "License" section in README.md for details.

[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $ReferencePath,
    [Parameter(Mandatory)] [string] $OutputPath,
    [Parameter(Mandatory)] [ValidateNotNullOrEmpty()] [string] $TrackName
)

$ErrorActionPreference = 'Stop'
$encoding = [System.Text.UTF8Encoding]::new($false, $true)
$source = $encoding.GetString([System.IO.File]::ReadAllBytes(
    (Get-Item -LiteralPath $ReferencePath).FullName
))
$archive = [System.Xml.XmlDocument]::new()
$archive.XmlResolver = $null
$archive.LoadXml($source.TrimStart([char]0xFEFF))
$tracks = $archive.SelectNodes('/tracklist2/list[@name="track"]/obj')
if ($tracks.Count -ne 1 -or $tracks[0].GetAttribute('class') -ne 'MInstrumentTrackEvent') {
    throw 'Expected an archive containing exactly one instrument track.'
}

$nameNode = $tracks[0].SelectSingleNode('obj[@class="MListNode" and @name="Node"]/string[@name="Name"]')
if ($null -eq $nameNode -or $nameNode.GetAttribute('value') -ne 'Opus 01' -or $TrackName -eq 'Opus 01') {
    throw 'Expected the original Opus 01 track and a different output name.'
}

# Keep Cubase's formatting and serialized plug-in state byte for byte.
$pattern = '<obj class="MListNode" name="Node" ID="\d+">\s*<string name="Name" value="(?<name>Opus 01)" wide="true"\s*/>'
$matches = [regex]::Matches($source, $pattern)
if ($matches.Count -ne 1) {
    throw 'The position of the track name could not be determined uniquely.'
}

$name = $matches[0].Groups['name']
$escaped = [System.Security.SecurityElement]::Escape($TrackName)
$result = $source.Substring(0, $name.Index) + $escaped + $source.Substring($name.Index + $name.Length)
$archive.LoadXml($result.TrimStart([char]0xFEFF))
$destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
$bytes = $encoding.GetBytes($result)
$stream = [System.IO.File]::Open($destination, [System.IO.FileMode]::CreateNew)
try {
    $stream.Write($bytes, 0, $bytes.Length)
} finally {
    $stream.Dispose()
}

Get-Item -LiteralPath $destination
