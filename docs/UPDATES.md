# UniversalUpdater 연동·배포 운영

이 프로젝트는 UniversalUpdater 공식 배포 EXE를 재사용하며 별도 업데이터 엔진을 개발하지 않습니다. Launcher는 공식 CLI 호출 순서와 사용자 안내만 담당합니다. 다운로드·인증·서명·파일 교체·백업·롤백은 모두 공식 EXE가 수행합니다.

## 구조와 신뢰

```
Product/
  실행.cmd, 업데이트.cmd, 업데이트-복구.cmd
  Launcher/BareCaptureLauncher.exe
  Updater/universal-updater.exe, updater.config.json
  App/CaptureTool.exe
  App/docs/USER_GUIDE.md, UPDATES.md
```

appId: `io.github.suntuttle.barecapture`, repository: `suntuttle/BareCapture` (Public).
앱 업데이트 키: `IwMNwlsw+QRqdMfEQGQdTqd/OO8Wfqdz9y5SeAsyKB8=`.
업데이터 자체 키: `nSPwJA3wNu+iHdyaCjZkvGRHgnPdkNIABHPFt9tg6KI=`.
두 키는 서로 다른 배포 주체용이며 혼용하지 않습니다.

공식 v1.0.0 배포 ZIP 체크섬과 제공받은 공통 공개키로 서명된 매니페스트·EXE 파일 해시를 함께 검증했습니다. 버전·URL·ZIP/EXE SHA256은 `vendor/updater-version.json`, 검토한 문서는 `vendor/UniversalUpdater`에 있습니다. 다운로드된 체크섬만으로 서명키의 신뢰를 정하지 않습니다. 빌드 스크립트는 고정한 ZIP·EXE SHA256도 재검사합니다.

## 실행·종료 계약

정상 실행은 `universal-updater.exe run --config <설정>`이며 네트워크 없이 공통 설치 잠금을 보유한 채 앱 종료까지 기다립니다. 새 CaptureTool.exe의 직접 실행은 외부 런처로 연결합니다. 관리 인자는 공식 업데이터 경로의 부모 프로세스일 때만 허용합니다. 같은 사용자 권한의 악성 프로세스에 대한 별도 보안 경계를 만들지는 않습니다.

업데이트 요청은 편집 저장 확인 → 외부 Launcher 시작 → 앱 정상 종료 → Launcher가 앱과 공통 업데이터 부모들의 PID/생성 시각을 확인해 종료 대기 → `check` → 사용자 동의 → `update --restart`입니다. 앱이 업데이터 종료를 기다리지 않아 교착하지 않습니다. 런처는 오류 코드를 보존합니다. 설정 파일은 Updater 기준 상대 경로이며 installDir는 `../App`, 자체 업데이터 installDir는 `.`입니다.

공통 CLI는 `check`도 잠금을 사용하므로 앱이 켜진 채로 직접 check를 호출하지 않습니다. 기존에 Windows 자동 시작을 사용하던 사용자는 새 앱 실행 시 등록이 관리 런처로 갱신됩니다. 구버전 외부 설치본·사용자 임의로 이름 지은 바로가기는 자동 삭제하지 않으며 새 바로가기로 교체해야 합니다.

## 컴포넌트·데이터

`app.zip`은 CaptureTool.exe, `docs.zip`은 독립 도움말 `docs/`만 포함합니다. 공통 런처·업데이터 설정은 App 밖이며 app 컴포넌트에 섞이지 않습니다. Launcher의 프로토콜 변경은 새 최초 설치 패키지로 전달합니다. 공식 업데이터의 자체 교체는 `self-update`로 별도 수행합니다.

설정의 preserve는 data/settings/logs/cache를 보호하며, 기존 사용자 설정·캡처는 설치 트리 밖 LocalAppData에 있습니다. 데이터 마이그레이션은 없고 기존 JSON 형식을 유지합니다. 파일 목록에 없는 옛 파일은 자동 삭제되지 않습니다. 롤백은 최근 설치 트랜잭션의 파일만 되돌리며 사용자 설정은 되돌리지 않습니다.

## 키 보관과 백업

암호화된 Ed25519 PKCS#8 PEM: `%LOCALAPPDATA%/BareCapturePublisher/keys/barecapture-ed25519.pem` (저장소 밖).
암호: Windows Credential Manager의 서비스 `BareCapture.ReleaseSigning`, 계정 `io.github.suntuttle.barecapture`. 저장소·환경설정·로그·명령행에는 암호나 개인키를 쓰지 않습니다. 공식 저장소의 local_signing.py는 사용하지 않습니다.

암호화된 PEM은 별도 암호화 오프라인 매체에 백업하고, 해당 암호는 독립된 비밀 관리 시스템에 백업하세요. 동일 폴더에 PEM과 평문 암호를 함께 저장하지 마세요. Windows 자격 증명 저장소 백업만으로 다른 PC에서 자동 복원이 보장되지 않습니다. 새 PC에서는 본인만 접근하는 안전한 입력으로 동일한 서비스/계정에 암호를 복원해야 합니다. 현재 비밀은 GitHub Secrets에 등록하지 않았고 자동 클라우드 백업도 하지 않았습니다. 둘 중 하나를 잃으면 기존 공개키로 서명할 수 없으므로 신뢰 가능한 최초 설치 패키지로 키를 교체해야 합니다.

## 향후 배포

1. .NET 8 SDK, 배포자 Python 3.12 및 `requirements-release.txt` 준비. 대상 사용자 PC에는 Python이 필요 없습니다.
2. `CaptureTool.csproj`, `Launcher.csproj`, `packaging/release.json`의 version과 sequence를 변경합니다. sequence는 기존 안정 릴리스보다 증가시키며 동일 sequence의 다른 내용 재배포를 금지합니다.
3. `pwsh ./publish.ps1`은 비밀 없는 최초 설치 패키지 생성과 회귀 테스트를 수행합니다. `pwsh ./publish.ps1 -Sign`은 Windows Credential Manager에서 암호를 메모리로 읽고 고정한 공식 `tools/publish.py`로 app/docs ZIP과 서명을 만듭니다.
4. 변경을 Git 커밋하고 동일 버전 태그를 푸시합니다. `python tools/github_release.py draft`로 모든 자산을 draft 업로드하고 GitHub 자산 digest를 검증합니다.
5. 격리 설치 테스트 후 `python tools/github_release.py publish`로 안정 배포합니다. 이미 존재하는 release를 덮어쓰는 명령은 제공하지 않습니다.
6. 게시 이후 공식 EXE로 GitHub check/update/docs/rollback/restart를 다시 검증합니다.

GitHub API 게시 인증은 로컬 Git Credential Manager에서만 읽고 계정이 suntuttle인지 검사합니다. 토큰은 메모리 내 HTTP 헤더로만 전달합니다. GitHub Actions는 테스트 및 비서명 artifact 생성만 하며 contents:read 권한으로 공식 Releases를 덮어쓸 수 없습니다. 서명·게시는 로컬 수동 명령입니다.

## 공통 업데이터 자체 업데이트

앱을 종료한 뒤 `업데이터-업데이트.cmd`를 실행합니다. CLI 종료 코드 0은 작업자 시작만 의미합니다. 실제 완료는 `Updater/.updater/state.json`과 journal의 committed 상태로 확인합니다. 자체 업데이트 설정의 appId·repository·공개키는 UniversalUpdater 공식 값이며 App 폴더와 겹치지 않습니다.

## 운영 한계

Windows x64·사용자 전용 로컬 폴더만 지원합니다. 신규 EXE는 Ed25519 배포 서명을 사용하지만 Authenticode 코드 서명 인증서를 뜻하지 않습니다. 전체 트리의 동시 원자적 교체, 전원 장애·디스크 고장의 완전한 내구성을 보장하지 않습니다. 네트워크 오류는 기존 앱 실행을 막지 않지만 보안 검증 오류를 업데이트 성공으로 간주하지 않습니다. 새 설치의 최신성은 GitHub HTTPS에 의존합니다.
