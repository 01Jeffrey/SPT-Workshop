"""Build isolated Windows Python runtime from a stock 3.14 x64 distribution."""
from pathlib import Path
import shutil,sys,zipfile
base=Path(sys.base_prefix)
dest=Path(__file__).resolve().parent.parent/'runtime'
dest.mkdir(exist_ok=True)
assert sys.version_info[:2]==(3,14)
for n in ['LICENSE.txt','python.exe','python314.dll','vcruntime140.dll','vcruntime140_1.dll']:
    shutil.copyfile(base/n,dest/n)
(dest/'python314._pth').write_text('python314.zip\n.\n',encoding='ascii')
lib=base/'Lib'
with zipfile.ZipFile(dest/'python314.zip','w',compression=zipfile.ZIP_DEFLATED,compresslevel=8) as z:
    files=[p for p in lib.glob('*.py') if p.stem not in ('sitecustomize','usercustomize','antigravity','this','webbrowser','turtle')]
    for pkg in ['encodings','collections','re','json','pathlib','importlib','urllib','compression','concurrent','logging','tomllib']:
        files.extend((lib/pkg).rglob('*.py'))
    for p in sorted(files):z.write(p,p.relative_to(lib).as_posix())
