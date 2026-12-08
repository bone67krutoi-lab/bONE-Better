"""Stage supplied dependencies and an addon ZIP for Inno Setup; Python 3.10+."""
import argparse, hashlib, json, zipfile
from pathlib import Path, PurePosixPath

p=argparse.ArgumentParser()
p.add_argument('--modkit',required=True,type=Path)
p.add_argument('--iamgri',required=True,type=Path)
p.add_argument('--addon',required=True,type=Path)
p.add_argument('--dll',required=True,type=Path)
p.add_argument('--output',required=True,type=Path)
a=p.parse_args()
payload=a.output.resolve();payload.mkdir(parents=True,exist_ok=True)
files=[];backups=[];manifest=[]
for component,archive in [('modkit',a.modkit),('iamgri',a.iamgri),('bone',a.addon)]:
    with zipfile.ZipFile(archive) as z:
        assert z.testzip() is None, archive
        for info in z.infolist():
            if info.is_dir():continue
            rel=PurePosixPath(info.filename.replace('\\','/'))
            if rel.is_absolute() or '..' in rel.parts or ':' in str(rel):raise ValueError(rel)
            name=rel.as_posix()
            if not (name.startswith(('BepInEx/','dotnet/')) or name in ('.doorstop_version','winhttp.dll','doorstop_config.ini')):continue
            if name.endswith(('.bak','.log')) or '/interop/' in name or '/cache/' in name:continue
            # Never include another mod in the ModKit or EMSkin component.
            if component=='modkit' and '/plugins/' in name and not name.endswith('EM2026.ModKit.Branding.dll'):raise ValueError(name)
            if component=='iamgri' and '/plugins/' in name and not name.endswith('EMSkin.dll'):raise ValueError(name)
            data=z.read(info)
            if component=='bone' and name=='BepInEx/plugins/IamgriBetter/IamgriBetter.dll':data=a.dll.read_bytes()
            target=payload/component/Path(name);target.parent.mkdir(parents=True,exist_ok=True);target.write_bytes(data)
            protected=name.startswith('BepInEx/config/') or '/config/' in name
            flags=['ignoreversion']
            if component!='bone' or protected:flags.append('uninsneveruninstall')
            if protected:flags.append('onlyifdoesntexist')
            destination=rel.parent.as_posix().replace('/','\\')
            dest='{app}'+('\\'+destination if destination!='.' else '')
            windows=name.replace('/','\\')
            files.append(f'Source: "{{#PayloadDir}}\\{component}\\{windows}"; DestDir: "{dest}"; Components: {component}; Flags: '+ ' '.join(flags))
            if not protected:backups.append(component+'|'+windows)
            manifest.append(dict(component=component,path=name,sha256=hashlib.sha256(data).hexdigest(),bytes=len(data),preserve_existing=protected))
(payload/'backup-list.txt').write_text('\n'.join(backups),encoding='utf-8-sig')
(Path(__file__).parent/'payload-files.iss').write_text('\n'.join(files),encoding='utf-8-sig')
(payload/'manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
print('Staged',len(manifest),'files;',sum(x['bytes'] for x in manifest),'bytes')
