#requires -Version 7.4
<#
.SYNOPSIS
Fails unless every assembly in the packages of a folder has its symbols in the .snupkg beside the package.
.DESCRIPTION
nuget.org takes a .snupkg only when each .pdb in it belongs to the .dll of the same path in the .nupkg, and a published
version cannot be repaired. So each assembly needs a portable .pdb with its own id, and each source file that .pdb names must
be inside it or linked to the commit the packages were built from.
.EXAMPLE
pwsh .github/check-symbols.ps1 artifacts 7cb20ee63cdbd48bab89f53fcf3b6346dcca9169
#>
param(
    [Parameter(Mandatory)] [string] $Folder,
    [Parameter(Mandatory)] [string] $Commit
)
$ErrorActionPreference = 'Stop'
$sourceLinkKind = [guid] 'CC110556-A091-4D38-9FEC-25AB9A351A6A'
$embeddedSourceKind = [guid] '0E8A571B-6926-466E-B4AD-8AB04611F5FE'

function Read-Entry([IO.Compression.ZipArchiveEntry] $Entry) {
    $memory = [IO.MemoryStream]::new()
    $stream = $Entry.Open()
    try { $stream.CopyTo($memory) } finally { $stream.Dispose() }
    $memory.Position = 0
    , $memory
}

$problems = [Collections.Generic.List[string]]::new()
$packages = @(Get-ChildItem -LiteralPath $Folder -Filter *.nupkg | Where-Object Extension -eq '.nupkg')
if ($packages.Count -eq 0) { throw "No packages in $Folder." }
foreach ($package in $packages) {
    $symbolFile = [IO.Path]::ChangeExtension($package.FullName, '.snupkg')
    if (-not (Test-Path -LiteralPath $symbolFile)) { $problems.Add("$($package.Name): no .snupkg"); continue }
    $zip = [IO.Compression.ZipFile]::OpenRead($package.FullName)
    $symbols = [IO.Compression.ZipFile]::OpenRead($symbolFile)
    try {
        $expected = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
        foreach ($entry in $zip.Entries | Where-Object { $_.Name -like '*.dll' -and $_.Name -notlike '*.resources.dll' }) {
            $path = $entry.FullName
            $image = [Reflection.PortableExecutable.PEReader]::new((Read-Entry $entry))
            $codeView = $image.ReadDebugDirectory() | Where-Object Type -eq 'CodeView' | Select-Object -First 1
            $pdbPath = [IO.Path]::ChangeExtension($path, '.pdb')
            [void] $expected.Add($pdbPath)
            $pdb = $symbols.GetEntry($pdbPath)
            if (-not $pdb -or -not $codeView) { $problems.Add("$($package.Name): no symbols for $path"); continue }
            $reader = [Reflection.Metadata.MetadataReaderProvider]::FromPortablePdbStream((Read-Entry $pdb)).GetMetadataReader()
            # The id is the guid and the time stamp that the assembly's CodeView entry names.
            $id = [byte[]] [Linq.Enumerable]::ToArray($reader.DebugMetadataHeader.Id)
            if ([guid]::new([byte[]] $id[0..15]) -ne $image.ReadCodeViewDebugDirectoryData($codeView).Guid -or
                [BitConverter]::ToUInt32($id, 16) -ne $codeView.Stamp) {
                $problems.Add("$($package.Name): the symbols of $path belong to another build")
                continue
            }
            $roots = @()
            $inside = [Collections.Generic.HashSet[int]]::new()
            foreach ($handle in $reader.CustomDebugInformation) {
                $information = $reader.GetCustomDebugInformation($handle)
                $kind = $reader.GetGuid($information.Kind)
                if ($kind -eq $sourceLinkKind) {
                    $map = ([Text.Encoding]::UTF8.GetString($reader.GetBlobBytes($information.Value)) | ConvertFrom-Json -AsHashtable).documents
                    $roots = @($map.Keys | Where-Object { $map[$_] -eq "https://raw.githubusercontent.com/lextudio/TextCore/$Commit/*" } | ForEach-Object { $_.TrimEnd('*') })
                } elseif ($kind -eq $embeddedSourceKind) {
                    [void] $inside.Add([Reflection.Metadata.Ecma335.MetadataTokens]::GetRowNumber($information.Parent))
                }
            }
            $lost = [Collections.Generic.List[string]]::new()
            foreach ($handle in $reader.Documents) {
                if ($inside.Contains([Reflection.Metadata.Ecma335.MetadataTokens]::GetRowNumber([Reflection.Metadata.EntityHandle] $handle))) { continue }
                $document = $reader.GetString($reader.GetDocument($handle).Name)
                if (-not ($roots | Where-Object { $document.StartsWith($_, [StringComparison]::Ordinal) }) -or $document -match '/obj/') { $lost.Add($document) }
            }
            if ($lost.Count) { $problems.Add("$($package.Name): $path has $($lost.Count) source files that are neither inside its symbols nor in commit ${Commit}: $(($lost | Select-Object -First 3) -join '; ')") }
            Write-Host "$($package.Name): $path has its symbols"
        }
        if ($expected.Count -eq 0) { $problems.Add("$($package.Name): no assembly in it") }
        foreach ($entry in $symbols.Entries | Where-Object { $_.Name -like '*.pdb' -and -not $expected.Contains($_.FullName) }) {
            $problems.Add("$($package.Name): $($entry.FullName) in the .snupkg has no assembly")
        }
    } finally { $zip.Dispose(); $symbols.Dispose() }
}
if ($problems.Count) { $problems | ForEach-Object { Write-Host "ERROR: $_" }; exit 1 }
Write-Host "All $($packages.Count) packages have their symbols."
