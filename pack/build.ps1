$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot)
$dotnet = (Get-Command dotnet.exe).Source
$runtime = Split-Path $dotnet
& $dotnet run --project tests -c Release
if ($LASTEXITCODE) { throw 'Tests failed' }
$stage = Join-Path $PWD ".local/stage-$([guid]::NewGuid())"
& $dotnet publish app -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o $stage
if ($LASTEXITCODE) { throw 'Publish failed' }
Copy-Item LICENSE,NOTICE.txt,README.md,CHANGELOG.md -Destination $stage
Copy-Item "$runtime/LICENSE.txt" "$stage/DOTNET-LICENSE.txt"
Copy-Item "$runtime/ThirdPartyNotices.txt" $stage
New-Item -ItemType Directory -Path dist -Force | Out-Null
$zip = 'dist\NowLoot-Portable.zip'
$setup = 'dist\NowLoot-Setup.exe'
Compress-Archive -Path "$stage/*" -DestinationPath $zip -CompressionLevel Optimal -Force
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll "/resource:$zip,portable" "/out:$setup" /codepage:65001 pack\Setup.cs
if ($LASTEXITCODE) { throw 'Setup build failed' }
$process = Start-Process -FilePath $setup -ArgumentList '--test' -WindowStyle Hidden -Wait -PassThru
if ($process.ExitCode) { throw 'Setup test failed' }
Get-FileHash -Path $zip,$setup -Algorithm SHA256 | ForEach-Object { "$($_.Hash.ToLower())  $(Split-Path $_.Path -Leaf)" } | Set-Content -Encoding ascii dist/SHA256SUMS.txt
Get-Content dist/SHA256SUMS.txt


