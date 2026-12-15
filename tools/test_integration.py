"""Product-specific integration tests in a unique disposable installation; never real user data."""
import argparse,base64,hashlib,json,os,shutil,subprocess,sys,tempfile,time,zipfile
from pathlib import Path
from unittest.mock import patch
ROOT=Path(__file__).resolve().parents[1]
VERSION=json.loads((ROOT/'packaging/release.json').read_text())['version']
sys.path.insert(0,str(ROOT/'.tools/upstream/UniversalUpdater'))
from universal_updater.config import load
from universal_updater.engine import Engine,verify_manifest
from universal_updater.safety import UpdateError,atomic_json
from cryptography.hazmat.primitives.asymmetric.ed25519 import Ed25519PrivateKey

def main():
    parser=argparse.ArgumentParser();parser.add_argument('--online',action='store_true');args=parser.parse_args()
    test_parent=ROOT/'.tools/integration';test_parent.mkdir(exist_ok=True)
    temporary=Path(tempfile.mkdtemp(prefix='barecapture-',dir=test_parent));product=temporary/'Product'
    # Test the distributable, not a possibly running developer installation or its live .updater state.
    with zipfile.ZipFile(ROOT/f'release-assets/BareCapture-{VERSION}-win-x64.zip') as package:
        package.extractall(product)
    app=product/'App';config_path=product/'Updater/updater.config.json';updater=product/'Updater/universal-updater.exe'
    configuration=json.loads(config_path.read_text());configuration['restart']+=['--integration-probe'];config_path.write_text(json.dumps(configuration))
    config=load(config_path);engine=Engine(config);results=[]
    def record(name,ok=True):
        if not ok:raise AssertionError(name)
        results.append(name);print('PASS '+name,flush=True)
    def cli(*command,expected=0,env=None,timeout=120):
        p=subprocess.run([str(updater),*command,'--config',str(config_path)],capture_output=True,text=True,encoding='utf-8',errors='replace',timeout=timeout,env=env,creationflags=subprocess.CREATE_NO_WINDOW)
        if p.returncode!=expected:raise AssertionError(f'{command}: exit {p.returncode}: {p.stdout[-500:]} {p.stderr[-500:]}')
        return p
    raw=(ROOT/'release-assets/update-manifest.json').read_bytes();signature=(ROOT/'release-assets/update-manifest.json.sig').read_bytes()
    manifest=verify_manifest(raw,signature,config)
    fetch=lambda asset:(ROOT/'release-assets'/asset).read_bytes()
    sentinel=app/'data/user.txt';sentinel.parent.mkdir();sentinel.write_text('user data remains untouched')
    settings=app/'settings/settings.json';settings.parent.mkdir();settings.write_text('{"user":"keep"}')
    try:
        cli('validate');record('official EXE validates shipped product config')
        record('app and updater installation roots are disjoint',not (updater.parent.is_relative_to(app) or app.is_relative_to(updater.parent)))
        record('self-update official appId repository and key',configuration['selfUpdate']==json.loads((ROOT/'packaging/updater.config.json').read_text())['selfUpdate'])
        for label,bad_raw,bad_sig in [('manifest byte tamper rejected',raw+b' ',signature),('signature corruption rejected',raw,base64.b64encode(bytes(64)))]:
            try:verify_manifest(bad_raw,bad_sig,config);raise AssertionError(label)
            except UpdateError:record(label)
        old_doc=app/'docs/USER_GUIDE.md';old_doc.write_text('previous help version')
        with engine.locked():engine.apply(manifest,fetch,'docs')
        record('local signed docs-only update',old_doc.read_bytes()==(ROOT/'staging/docs/docs/USER_GUIDE.md').read_bytes())
        app_hash=hashlib.sha256((app/'CaptureTool.exe').read_bytes()).hexdigest()
        with engine.locked():engine.restore()
        record('docs rollback restores only changed files',old_doc.read_text()=='previous help version' and hashlib.sha256((app/'CaptureTool.exe').read_bytes()).hexdigest()==app_hash)
        try:
            with engine.locked():engine.apply(manifest,lambda asset:fetch(asset)+b'corrupt','docs')
            raise AssertionError('hash mismatch accepted')
        except UpdateError:record('corrupted component ZIP rejected before installation')
        original_replace=os.replace
        other_doc=app/'docs/UPDATES.md';other_doc.write_text('previous technical help')
        def failing_replace(source,target):
            if str(source).startswith(str(engine.work/'staging')) and str(target).endswith('USER_GUIDE.md'):raise OSError('injected product test sharing failure')
            return original_replace(source,target)
        try:
            with engine.locked(),patch('universal_updater.engine.os.replace',side_effect=failing_replace):engine.apply(manifest,fetch,'docs')
            raise AssertionError('injected failure did not trigger')
        except OSError:record('mid-transaction replacement failure rolls back',old_doc.read_text()=='previous help version' and other_doc.read_text()=='previous technical help' and json.loads(engine.journal.read_text())['status']=='rolled-back')
        with engine.locked():engine.apply(manifest,fetch,'docs')
        journal=json.loads(engine.journal.read_text());journal['status']='installing';atomic_json(engine.journal,journal)
        old_doc.write_text('interrupted partial replacement')
        cli('run',env=dict(os.environ,BARECAPTURE_PROBE_SECONDS='1'))
        record('official EXE recovers unfinished product journal before running app',old_doc.read_text()=='previous help version' and json.loads(engine.journal.read_text())['status']=='rolled-back')
        record('user data and settings preserved after rollback and recovery',sentinel.read_text()=='user data remains untouched' and settings.read_text()=='{"user":"keep"}')
        (app/'probe.ready').unlink(missing_ok=True)
        running=subprocess.Popen([str(updater),'run','--config',str(config_path)],stdout=subprocess.PIPE,stderr=subprocess.PIPE,env=dict(os.environ,BARECAPTURE_PROBE_SECONDS='12'),creationflags=subprocess.CREATE_NO_WINDOW)
        try:
            deadline=time.time()+30
            while not (app/'probe.ready').exists() and time.time()<deadline and running.poll() is None:time.sleep(.1)
            record('official run launches actual app through managed-parent guard',(app/'probe.ready').read_text()==VERSION)
            record('second run rejected by common lock','already running' in cli('run',expected=1).stderr)
            record('update while running rejected before network','already running' in cli('update',expected=1).stderr)
        finally:running.communicate(timeout=40)
        record('run supervisor releases lock after app lifetime',running.returncode==0)
        # Tests exercise direct EXE routing without showing the normal application UI.
        (app/'probe.ready').unlink(missing_ok=True)
        direct=subprocess.run([str(app/'CaptureTool.exe')],env=dict(os.environ,BARECAPTURE_PROBE_SECONDS='1'),timeout=20,creationflags=subprocess.CREATE_NO_WINDOW)
        deadline=time.time()+20
        while not (app/'probe.ready').exists() and time.time()<deadline:time.sleep(.1)
        record('direct EXE routes through launcher and official run',(app/'probe.ready').exists())
        time.sleep(3)
        if args.online:
            # Unavailable repository exercises check failure -> offline run without converting failure to success.
            unavailable=dict(configuration,repository='suntuttle/BareCapture-integration-missing-repository')
            config_path.write_text(json.dumps(unavailable));(app/'probe.ready').unlink(missing_ok=True)
            try:
                fallback=subprocess.run([str(product/'Launcher/BareCaptureLauncher.exe'),'--headless','--update'],env=dict(os.environ,BARECAPTURE_PROBE_SECONDS='1'),timeout=60,creationflags=subprocess.CREATE_NO_WINDOW)
                record('failed update check runs existing app but preserves failure exit code',fallback.returncode==1 and (app/'probe.ready').read_text()==VERSION)
            finally:config_path.write_text(json.dumps(configuration))
            checked=cli('check');record('official EXE downloads and verifies real GitHub signed manifest',json.loads(checked.stdout)['version']==VERSION)
            wrong=dict(configuration,publicKeys=[base64.b64encode(Ed25519PrivateKey.generate().public_key().public_bytes_raw()).decode()]);config_path.write_text(json.dumps(wrong))
            try:record('official EXE refuses untrusted signature from GitHub','signature' in cli('check',expected=1).stderr.lower())
            finally:config_path.write_text(json.dumps(configuration))
            old_doc.write_text('before online docs')
            cli('update','--component','docs');record('real GitHub docs-only installation',old_doc.read_bytes()==(ROOT/'staging/docs/docs/USER_GUIDE.md').read_bytes())
            cli('rollback');record('official CLI rollback of downloaded docs',old_doc.read_text()=='before online docs')
            cli('update');record('real GitHub full app and docs installation',json.loads((app/'.updater/state.json').read_text())['components'].keys()=={'app','docs'})
            (app/'probe.ready').unlink(missing_ok=True)
            cli('update','--restart',env=dict(os.environ,BARECAPTURE_PROBE_SECONDS='5'))
            record('official update --restart supervises actual updated executable',(app/'probe.ready').read_text()==VERSION)
            record('user data survives real GitHub full update',sentinel.read_text()=='user data remains untouched' and settings.read_text()=='{"user":"keep"}')
            cli('self-update')
            state=updater.parent/'.updater/state.json';journal=updater.parent/'.updater/journal.json';deadline=time.time()+120
            while time.time()<deadline:
                if state.exists() and journal.exists() and json.loads(journal.read_text()).get('status')=='committed':break
                time.sleep(.5)
            record('official self-update worker commits in separate updater root',state.exists() and json.loads(state.read_text())['version']=='1.0.0' and json.loads(journal.read_text())['status']=='committed')
        print(f'{len(results)} integration checks passed')
    finally:
        output={'mode':'online' if args.online else 'local','checks':results,'isolatedInstall':str(product),'note':'No real screen capture, clipboard, hotkeys or user settings touched. Probe uses actual application executable under official supervisor. Normal interactive GUI workflow not automated.'}
        (ROOT/('integration-online-results.json' if args.online else 'integration-results.json')).write_text(json.dumps(output,ensure_ascii=False,indent=2),encoding='utf-8')
        # Keep only the isolated test folder for inspection; never touch installed user data.

if __name__=='__main__':main()
