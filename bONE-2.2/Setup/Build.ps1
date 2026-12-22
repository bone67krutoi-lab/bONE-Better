param([string]$Game="C:\Mellstroy\steamapps\common\Esports Manager 2026",[string]$ModKit,[string]$Archive,[string]$Iam)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$dist=Join-Path $root "Release"
$tmp=Join-Path $root "obj\setup"
$null=New-Item $dist,$tmp -ItemType Directory -Force
$compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$common=@('/nologo','/optimize+','/codepage:65001','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll')
$art=@("/win32icon:$PSScriptRoot\Setup.ico","/resource:$PSScriptRoot\Wizard.bmp,Wizard","/resource:$PSScriptRoot\Small.png,Small","/resource:$PSScriptRoot\SmallDark.png,SmallDark")
& $compiler @common @art /target:winexe "/out:$tmp\Launcher.exe" "$PSScriptRoot\Install.cs" "$PSScriptRoot\App.cs"
if($LASTEXITCODE){throw 'Launcher'}
& $compiler @common "/out:$tmp\Pack.exe" "$PSScriptRoot\Pack.cs"
if($LASTEXITCODE){throw 'Packer'}
$dll="$root\Mod\bin\Release\net6.0\Bone22.dll"
if((Get-FileHash $dll).Hash -ne '604F206DFE466C48C19DCE590CA856E5C827BA9DDC04F421B15B05FA5C2F5590'){throw 'Not the tested DLL'}
if((Get-FileHash $Archive).Hash -ne 'AC4D37E7A41ECFA4EB6E3C6B8E19F3D7EC228191C1A774F3CD258A1AB9EE5DC4'){throw 'Wrong 2.1'}
if((Get-FileHash "$Iam\BepInEx\emskin\EMSkinCore.dll").Hash -ne 'AE1AE597D1D0A6DBEE4C55391C90AE214731C9905D38B0E2F645734869BB3373'){throw 'Wrong IAMGRI'}
if((Get-FileHash $ModKit).Hash -ne 'D0C76E1A5EAC89DFD114810350BACF7B5FBC6A2328D84D5260AD60FA176CABB6'){throw 'Wrong ModKit'}
$old="$dist\bONE-Better-2.1.zip"
if(!(Test-Path -LiteralPath $old)){[IO.File]::Copy($Archive,$old)}
if((Get-FileHash $old).Hash -ne (Get-FileHash $Archive).Hash){throw 'Wrong ZIP'}
$exe="$dist\bONE-Better-2.2-Setup.exe"
$next="$tmp\Setup-$([guid]::NewGuid().ToString('N')).exe"
& "$tmp\Pack.exe" "$tmp\Launcher.exe" $next $Game $old $ModKit $Iam $dll "$root/Seasons"
if($LASTEXITCODE){if(Test-Path -LiteralPath $next){Remove-Item -LiteralPath $next};throw 'Packing error'}
if(Test-Path -LiteralPath $exe){[IO.File]::Move($next,$exe,$true)}else{[IO.File]::Move($next,$exe)}
& "$PSScriptRoot/Manual.ps1"
Get-FileHash $exe,$old|ForEach-Object {"$($_.Hash)  $([IO.Path]::GetFileName($_.Path))"}