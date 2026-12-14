"""GitHub publication using Git Credential Manager; no token in args, URL, or files."""
import argparse,base64,hashlib,json,os,subprocess,sys,zipfile
from pathlib import Path
import requests
import jsonschema
from cryptography.hazmat.primitives.asymmetric.ed25519 import Ed25519PublicKey
ROOT=Path(__file__).resolve().parents[1]
REPO='suntuttle/BareCapture'

def verify_assets():
    directory=ROOT/'release-assets';metadata=json.loads((ROOT/'packaging/release.json').read_text())
    public=Ed25519PublicKey.from_public_bytes(base64.b64decode((ROOT/'packaging/signing-public-key.txt').read_text().strip()))
    raw=(directory/'update-manifest.json').read_bytes();public.verify(base64.b64decode((directory/'update-manifest.json.sig').read_bytes()),raw)
    manifest=json.loads(raw);jsonschema.validate(manifest,json.loads((ROOT/'packaging/update-manifest.schema.json').read_text()))
    if (manifest['appId'],manifest['version'],manifest['sequence'])!=(metadata['appId'],metadata['version'],metadata['sequence']):raise RuntimeError('Release metadata mismatch')
    paths=set()
    with zipfile.ZipFile(directory/f'BareCapture-{metadata["version"]}-win-x64.zip') as package:
        if any('/.updater/' in name or name.endswith(('.pem','.key')) for name in package.namelist()):raise RuntimeError('Runtime state or private key in package')
        if json.loads(package.read('Updater/updater.config.json'))!=json.loads((ROOT/'packaging/updater.config.json').read_text()):raise RuntimeError('Packaged config mismatch')
        pin=json.loads((ROOT/'vendor/updater-version.json').read_text())
        if hashlib.sha256(package.read('Updater/universal-updater.exe')).hexdigest()!=pin['exeSha256']:raise RuntimeError('Packaged updater mismatch')
        for component in manifest['components']:
            asset=directory/component['asset']
            if hashlib.sha256(asset.read_bytes()).hexdigest()!=component['sha256']:raise RuntimeError('ZIP hash mismatch')
            with zipfile.ZipFile(asset) as archive:
                if len(archive.namelist())!=len(set(archive.namelist())) or set(archive.namelist())!=set(component['files']):raise RuntimeError('ZIP file list mismatch')
                for name,expected in component['files'].items():
                    if name.casefold() in paths:raise RuntimeError('Overlapping component paths')
                    paths.add(name.casefold())
                    if hashlib.sha256(archive.read(name)).hexdigest()!=expected or hashlib.sha256(package.read('App/'+name)).hexdigest()!=expected:raise RuntimeError('File hash mismatch')
    for line in (directory/'SHA256SUMS').read_text().splitlines():
        expected,name=line.split()
        if hashlib.sha256((directory/name).read_bytes()).hexdigest()!=expected:raise RuntimeError('SHA256SUMS mismatch')
    return manifest,public

def session():
    result=subprocess.run(['git','credential','fill'],input='protocol=https\nhost=github.com\n\n',text=True,capture_output=True,timeout=30,env=dict(os.environ,GIT_TERMINAL_PROMPT='0',GCM_INTERACTIVE='never'))
    fields=dict(line.split('=',1) for line in result.stdout.splitlines() if '=' in line)
    token=fields.get('password')
    if not token:raise RuntimeError('Authenticate Git Credential Manager for github.com first')
    s=requests.Session();s.headers.update({'Authorization':'Bearer '+token,'Accept':'application/vnd.github+json','X-GitHub-Api-Version':'2022-11-28'})
    response=s.get('https://api.github.com/user',timeout=30);response.raise_for_status()
    if response.json()['login']!='suntuttle':raise RuntimeError('Authenticated owner does not match approved suntuttle')
    return s

def main():
    parser=argparse.ArgumentParser();parser.add_argument('command',choices=['create-repo','draft','publish','status']);args=parser.parse_args()
    s=session();api='https://api.github.com/repos/'+REPO
    if args.command=='create-repo':
        found=s.get(api,timeout=30)
        if found.status_code==404:
            r=s.post('https://api.github.com/user/repos',json={'name':'BareCapture','description':'담백캡처 — lightweight Windows screenshot tool with signed UniversalUpdater releases','private':False,'auto_init':False},timeout=30);r.raise_for_status();print(r.json()['html_url'])
        else:
            found.raise_for_status()
            if found.json()['private']:raise RuntimeError('Existing repository is private; refusing visibility change')
            print(found.json()['html_url'])
        return
    version=json.loads((ROOT/'packaging/release.json').read_text())['version'];tag='v'+version
    r=s.get(api+'/releases',params={'per_page':100},timeout=30);r.raise_for_status();release=next((x for x in r.json() if x['tag_name']==tag),None)
    if args.command=='status':print(json.dumps({'release':release and release['html_url'],'draft':release and release['draft'],'assets':release and [a['name'] for a in release['assets']]},indent=2));return
    if args.command=='draft':
        manifest,public=verify_assets()
        for prior in r.json():
            if prior['draft'] or prior['prerelease']:continue
            assets={a['name']:a['browser_download_url'] for a in prior['assets']}
            if 'update-manifest.json' not in assets:continue
            prior_raw=requests.get(assets['update-manifest.json'],timeout=30);prior_raw.raise_for_status()
            prior_sig=requests.get(assets['update-manifest.json.sig'],timeout=30);prior_sig.raise_for_status()
            public.verify(base64.b64decode(prior_sig.content),prior_raw.content)
            if json.loads(prior_raw.content)['sequence']>=manifest['sequence']:raise RuntimeError('Sequence must increase beyond every published signed release')
        if release:raise RuntimeError('Release already exists; never overwrite a sequence or official asset')
        assets=ROOT/'release-assets';required=['update-manifest.json','update-manifest.json.sig','app.zip','docs.zip',f'BareCapture-{version}-win-x64.zip','SHA256SUMS']
        for name in required:
            if not (assets/name).is_file():raise RuntimeError('Missing asset: '+name)
        r=s.post(api+'/releases',json={'tag_name':tag,'name':'담백캡처 v.'+version,'draft':True,'prerelease':False,'body':(ROOT/'docs/RELEASE_NOTES.md').read_text(encoding='utf-8')},timeout=30);r.raise_for_status();release=r.json()
        for name in required:
            with (assets/name).open('rb') as f:
                r=s.post(release['upload_url'].split('{')[0],params={'name':name},data=f,headers={'Content-Type':'application/octet-stream'},timeout=240);r.raise_for_status()
            uploaded=r.json();expected='sha256:'+hashlib.sha256((assets/name).read_bytes()).hexdigest()
            if uploaded.get('digest')!=expected:raise RuntimeError('Uploaded asset digest mismatch: '+name)
        print('All assets uploaded to draft:',release['html_url']);return
    if not release or not release['draft']:raise RuntimeError('Expected an existing draft')
    verify_assets()
    checks=(ROOT/'release-assets/SHA256SUMS').read_text().splitlines();expected={line.split()[1]:line.split()[0] for line in checks}
    for asset in release['assets']:
        if asset['name'] in expected and asset.get('digest')!='sha256:'+expected[asset['name']]:raise RuntimeError('Draft hash mismatch')
    required=set(expected)|{'SHA256SUMS'}
    if {a['name'] for a in release['assets']}!=required:raise RuntimeError('Incomplete draft assets')
    r=s.patch(api+'/releases/'+str(release['id']),json={'draft':False,'make_latest':'true'},timeout=30);r.raise_for_status();print(r.json()['html_url'])

if __name__=='__main__':main()
