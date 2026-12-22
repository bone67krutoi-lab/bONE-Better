param([string]$Folder=(Join-Path (Split-Path $PSScriptRoot) 'Release'))
$ErrorActionPreference='Stop'
$setup=Join-Path $Folder 'bONE-Better-2.2-Setup.exe'
$base=Join-Path $Folder 'bONE-Better-2.1.zip'
if((Get-FileHash $base).Hash -ne 'AC4D37E7A41ECFA4EB6E3C6B8E19F3D7EC228191C1A774F3CD258A1AB9EE5DC4'){throw '2.1 checksum'}
if((Get-Item $setup).VersionInfo.ProductName -ne 'bONE Better 2.2'){throw 'Product name'}
$zip=[IO.Compression.ZipFile]::OpenRead($setup)
try {
  $patch=[IO.Compression.ZipFile]::OpenRead((Join-Path $Folder 'bONE-Better-2.2-Seasons.zip'))
  try{
    if($patch.Entries.Count -ne 7){throw 'Wrong patch'}
    foreach($e in $patch.Entries){
       $x=$zip.GetEntry("mod/"+$e.FullName).Open()
       $y=$e.Open()
       try{if((Get-FileHash -InputStream $x).Hash -ne (Get-FileHash -InputStream $y).Hash){throw $e.FullName}}finally{$x.Dispose();$y.Dispose()}
    }
  }finally{$patch.Dispose()}
  foreach($asset in 'emskin/swap/players.tsv','emskin/swap/clubs.tsv','emskin/swap/jerseys.zip','emskin/EMSkinCore.dll','plugins/EMSkin.dll','plugins/IamgriBetter/Bone22.dll','plugins/IamgriBetter/IamgriBetter.dll','plugins/Bone.Faceit/faceit.bundle'){
    $group=if($asset -in 'emskin/EMSkinCore.dll','plugins/EMSkin.dll'){'iam'}else{'mod'}
    if(!$zip.GetEntry("$group/BepInEx/$asset")){throw "Missing $asset"}
  }
  foreach($season in Get-ChildItem (Join-Path (Split-Path $PSScriptRoot) 'Seasons') -Filter '*.emdb'){
    $stream=$zip.GetEntry("mod/BepInEx/plugins/IamgriBetter/Seasons/$($season.Name)").Open()
    try{if((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash $season.FullName).Hash){throw 'Season checksum'}}finally{$stream.Dispose()}
  }
  foreach($player in 'dem0n','dziugss','SunPayus','Krabeni','xfl0ud'){
    $photo="mod/BepInEx/emskin/photos/fut-red/$player.png"
    if(!$zip.GetEntry($photo)){throw "Missing $photo"}
  }
  foreach($asset in 'BepInEx/core/BepInEx.Core.dll','BepInEx/core/BepInEx.Unity.IL2CPP.dll','winhttp.dll','dotnet/coreclr.dll','doorstop_config.ini'){
    if(!$zip.GetEntry("kit/$asset")){throw "Missing $asset"}
  }
  if($zip.Entries.FullName -match '^(iam|mod)/.*?(/saves?/|/config/|\.log$|Bone22\.Check\.dll$|Bone\.Faceit\.dll$|\.pdb$)'){throw 'Unexpected file'}
  $stream=$zip.GetEntry('mod/BepInEx/plugins/IamgriBetter/Bone22.dll').Open()
  try{if((Get-FileHash -InputStream $stream).Hash -ne '604F206DFE466C48C19DCE590CA856E5C827BA9DDC04F421B15B05FA5C2F5590'){throw 'Plugin checksum'}}finally{$stream.Dispose()}
  Write-Output "Installer files $($zip.Entries.Count-1)"
}finally{$zip.Dispose()}
$files='bONE-Better-2.2-Seasons.zip','bONE-Better-2.2.zip','bONE-Better-2.2-Setup.exe','bONE-Better-2.1.zip','bONE-Better-2.2.mp4','Cover.jpg','Post.txt','Readme.txt'
$hashes=foreach($name in $files){
  $file=Get-Item -LiteralPath (Join-Path $Folder $name)
  if(!$file.Length){throw "Empty $name"}
  if($name -like '*.txt' -and (Get-Content $file.FullName -Raw) -match '2\.2\.\d'){throw 'Version'}
  "$((Get-FileHash $file.FullName).Hash)  $name"
}
[IO.File]::WriteAllLines((Join-Path $Folder 'SHA256SUMS.txt'),[string[]]$hashes)
$hashes