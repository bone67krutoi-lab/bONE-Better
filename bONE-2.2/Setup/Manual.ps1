$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$dist=Join-Path $root 'Release'
$tmp=Join-Path $root 'obj/setup/manual.tmp'
$src=[IO.Compression.ZipFile]::OpenRead("$dist/bONE-Better-2.2-Setup.exe")
try {
 $out=[IO.Compression.ZipFile]::Open($tmp,'Create')
 try {
   $hash=@{}
   $r=[IO.StreamReader]::new($src.GetEntry('contents.sha256').Open())
   try {while($line=$r.ReadLine()){$h,$n=$line.Split([char]9);if($n.StartsWith('mod/')){$hash[$n.Substring(4)]=$h}}}finally{$r.Dispose()}
   foreach($e in $src.Entries){
     if(!$e.FullName.StartsWith('mod/BepInEx/')){continue}
     $name=$e.FullName.Substring(4)
     $level=if($name -match '\.(png|jpg|zip|gz)$'){'NoCompression'}else{'Fastest'}
     $a=$e.Open()
     try{$b=$out.CreateEntry($name,$level).Open();try{$a.CopyTo($b)}finally{$b.Dispose()}}finally{$a.Dispose()}
   }
 }finally{$out.Dispose()}
 $test=[IO.Compression.ZipFile]::OpenRead($tmp)
 try{
   if($test.Entries.Count -ne $hash.Count -or !$test.GetEntry('BepInEx/plugins/IamgriBetter/Bone22.dll') -or $test.GetEntry('BepInEx/plugins/EMSkin.dll')){throw 'Wrong components'}
   foreach($e in $test.Entries){
      $a=$e.Open()
      try{if((Get-FileHash -InputStream $a).Hash -ne $hash[$e.FullName]){throw $e.FullName}}finally{$a.Dispose()}
   }
   "Verified $($hash.Count) bONE files"
 }finally{$test.Dispose()}
 [IO.File]::Move($tmp,"$dist/bONE-Better-2.2.zip",$true)
}finally{$src.Dispose();if([IO.File]::Exists($tmp)){[IO.File]::Delete($tmp)}}
$patch=Join-Path $dist 'bONE-Better-2.2-Seasons.zip'
$zip=[IO.Compression.ZipFile]::Open($tmp,'Create')
try{
 foreach($f in @((Get-Item "$root/Mod/bin/Release/net6.0/Bone22.dll"))+@(Get-ChildItem "$root/Seasons" -Filter '*.emdb')+@(Get-ChildItem "$root/ClubBadges" -Filter '*.png')){
    $dir=if($f.Extension -eq '.dll'){''}else{'Seasons/'}
    $name=if($f.Extension -eq '.png'){'BepInEx/emskin/teamlogos/'+$f.Name}else{'BepInEx/plugins/IamgriBetter/'+$dir+$f.Name}
    if((Get-FileHash $f.FullName).Hash -ne $hash[$name]){throw $name}
    $null=[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$f.FullName,$name)
 }
}finally{$zip.Dispose()}
[IO.File]::Move($tmp,$patch,$true)