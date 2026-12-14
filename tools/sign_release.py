"""Product-local signing wrapper around the unmodified official publish.py."""
import base64, json, os, secrets, subprocess, sys
from pathlib import Path
from cryptography.hazmat.primitives import serialization
from cryptography.hazmat.primitives.asymmetric.ed25519 import Ed25519PrivateKey
from keyring.backends.Windows import WinVaultKeyring

ROOT=Path(__file__).resolve().parents[1]
SERVICE='BareCapture.ReleaseSigning'
ACCOUNT='io.github.suntuttle.barecapture'

def main():
    metadata=json.loads((ROOT/'packaging/release.json').read_text())
    key_path=Path(os.environ['LOCALAPPDATA'])/'BareCapturePublisher/keys/barecapture-ed25519.pem'
    vault=WinVaultKeyring()
    if '--keygen' in sys.argv:
        if key_path.exists():raise RuntimeError('Key already exists; refusing replacement')
        key_path.parent.mkdir(parents=True,exist_ok=True)
        password=secrets.token_urlsafe(48);key=Ed25519PrivateKey.generate()
        vault.set_password(SERVICE,ACCOUNT,password)
        with key_path.open('xb') as f:f.write(key.private_bytes(serialization.Encoding.PEM,serialization.PrivateFormat.PKCS8,serialization.BestAvailableEncryption(password.encode())))
        print(base64.b64encode(key.public_key().public_bytes_raw()).decode());return
    password=vault.get_password(SERVICE,ACCOUNT)
    if not password:raise RuntimeError('Signing password unavailable in Windows Credential Manager')
    key=serialization.load_pem_private_key(key_path.read_bytes(),password.encode())
    expected=(ROOT/'packaging/signing-public-key.txt').read_text().strip()
    if base64.b64encode(key.public_key().public_bytes_raw()).decode()!=expected:raise RuntimeError('Signing key mismatch')
    upstream=ROOT/'.tools/upstream/UniversalUpdater'
    if not upstream.exists():
        subprocess.run(['git','clone','--depth','1','--branch','v1.0.0','https://github.com/suntuttle/UniversalUpdater.git',str(upstream)],check=True)
    commit=subprocess.check_output(['git','-C',str(upstream),'rev-parse','HEAD'],text=True).strip()
    if commit!=json.loads((ROOT/'vendor/updater-version.json').read_text())['sourceCommit']:raise RuntimeError('Unexpected publisher source revision')
    env=dict(os.environ,UPDATER_SIGNING_PASSWORD=password)
    subprocess.run([sys.executable,str(upstream/'tools/publish.py'),'release','--private-key',str(key_path),'--app-id',ACCOUNT,'--version',metadata['version'],'--sequence',str(metadata['sequence']),'--component',f'app={ROOT / "staging/app"}','--component',f'docs={ROOT / "staging/docs"}','--output',str(ROOT/'release-assets')],env=env,check=True)
    del env,password
    print('Signed with product key; password was never written to logs or arguments.')

if __name__=='__main__':main()
