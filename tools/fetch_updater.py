import base64, hashlib, json, pathlib, requests, zipfile
from cryptography.hazmat.primitives.asymmetric.ed25519 import Ed25519PublicKey
root=pathlib.Path(__file__).resolve().parents[1]; dest=root/'.tools'/'vendor-download'; dest.mkdir(parents=True,exist_ok=True)
pin=json.loads((root/'vendor/updater-version.json').read_text())
base='https://github.com/suntuttle/UniversalUpdater/releases/download/v1.0.0/'
names=['SHA256SUMS','universal-updater-1.0.0-win-x64.zip','update-manifest.json','update-manifest.json.sig','updater.zip']
for name in names:
 r=requests.get(base+name,timeout=180);r.raise_for_status();(dest/name).write_bytes(r.content)
sums={line.split()[1].lstrip('*'):line.split()[0] for line in (dest/'SHA256SUMS').read_text().splitlines()}
for name,h in sums.items():
 assert hashlib.sha256((dest/name).read_bytes()).hexdigest()==h, name
public='nSPwJA3wNu+iHdyaCjZkvGRHgnPdkNIABHPFt9tg6KI='
assert hashlib.sha256((dest/'universal-updater-1.0.0-win-x64.zip').read_bytes()).hexdigest()==pin['zipSha256'],'Pinned ZIP mismatch'
raw=(dest/'update-manifest.json').read_bytes();Ed25519PublicKey.from_public_bytes(base64.b64decode(public)).verify(base64.b64decode((dest/'update-manifest.json.sig').read_bytes()),raw)
m=json.loads(raw);assert m['appId']=='io.github.suntuttle.universal-updater'
with zipfile.ZipFile(dest/'universal-updater-1.0.0-win-x64.zip') as z:
 entries=[i for i in z.namelist() if i.endswith('/universal-updater.exe') or i=='universal-updater.exe'];assert len(entries)==1;exe=z.read(entries[0])
comp=next(c for c in m['components'] if 'universal-updater.exe' in c['files']);assert hashlib.sha256(exe).hexdigest()==comp['files']['universal-updater.exe']
assert hashlib.sha256((dest/comp['asset']).read_bytes()).hexdigest()==comp['sha256']
assert hashlib.sha256(exe).hexdigest()==pin['exeSha256'],'Pinned EXE mismatch'
out=root/'vendor'/'UniversalUpdater';out.mkdir(parents=True,exist_ok=True);(out/'universal-updater.exe').write_bytes(exe)
record={'version':'1.0.0','tag':'v1.0.0','sourceCommit':'33a4efa44d1bb342286f67a18419e90063fe37bd','url':base+names[1],'zipSha256':hashlib.sha256((dest/names[1]).read_bytes()).hexdigest(),'exeSha256':hashlib.sha256(exe).hexdigest(),'publicKey':public,'manifestSignatureVerified':True}
(root/'vendor'/'updater-version.json').write_text(json.dumps(record,indent=2)+'\n')
# Documentation and license are versioned in vendor/; no local upstream checkout required for CI builds.
print(json.dumps(record,indent=2))
