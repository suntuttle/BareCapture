# 다른 프로젝트 연동 지침

## 1. 공통 업데이터를 가져오기

프로젝트마다 업데이터를 새로 개발하거나 소스를 복사해 수정하지 마세요. UniversalUpdater의 GitHub Releases에서 검토한 버전의 `universal-updater-<version>-win-x64.zip`을 내려받고 배포자가 제공한 SHA256SUMS를 대조한 뒤, **공통 EXE와 프로젝트별 설정 파일**을 제품 배포에 포함하세요. 무결성 확인 기준은 신뢰할 수 있는 별도 경로로 확인한 체크섬 또는 검토한 릴리스여야 합니다.

소비 프로젝트에는 사용한 공통 업데이터 버전·다운로드 URL·SHA256을 `vendor/updater-version.json` 같은 파일에 기록하세요. 갱신 시 공통 패키지를 교체하면 되며, 소비 프로젝트는 자체 다운로드/인증/설치/롤백 로직을 구현하지 않습니다.

권장 배치:

```text
Product/
  Updater/
    universal-updater.exe
    updater.config.json
  MyApp/
    MyApp.exe
    data/                  # 사용자 자료 (배포 ZIP에 포함 금지)
    settings/              # 사용자 설정 (배포 ZIP에 포함 금지)
    .updater/              # 공통 잠금·백업·상태 (수동 변경 금지)
```

여러 앱은 같은 공통 EXE 버전을 사용할 수 있습니다. 운영 중 자체 업데이트 충돌을 단순화하려면 앱마다 동일한 EXE의 복사본과 설정을 별도 Updater 폴더에 두세요. 설치 루트별로 잠금과 상태가 분리되며, 같은 설치 루트를 가리키는 서로 다른 설정도 같은 잠금을 사용합니다.

## 2. 설정만 작성하기

`updater.config.json`을 복사하고 다음 값을 변경하세요. 상대 경로는 **현재 작업 디렉터리가 아닌 설정 파일 위치** 기준입니다.

| 필드 | 의미 |
|---|---|
| `appId` | 앱을 식별하는 영구 ID. 서명된 매니페스트의 appId와 같아야 함 |
| `repository` | 앱 업데이트를 올릴 `owner/repo` |
| `installDir` | 앱 설치 경로. 앱/업데이터 루트는 형제 폴더 권장 |
| `publicKeys` | 배포 서명키의 Base64 Ed25519 공개키 목록 |
| `preserve` | 사용자 데이터와 설정 경로. 하위 경로 전체 보호, 대소문자 무관 |
| `processes` | 실행 중이면 업데이트를 막을 앱 EXE의 설치 루트 상대 경로 |
| `restart` | `["MyApp.exe", "--arg"]` 형태. 첫 값은 설치 루트 상대 경로 |
| `healthCheckSeconds` | 재실행 직후 비정상 종료 감지 시간. 기본 3초 |
| `selfUpdate` | 공통 업데이터 자체의 저장소/별도 앱 ID/공개키/설치 루트 |

토큰 필드를 추가하지 마세요. JSON Schema는 알 수 없는 필드를 거부합니다. `validate --config ...`로 설정을 확인할 수 있습니다. 필요하지 않으면 `selfUpdate`를 생략할 수 있습니다.

## 3. 앱 실행 진입점 통일하기

**모든 사용자 실행 진입점(바로가기, 런처, 파일 연결)을 다음 명령으로 통일**해야 중복 실행과 업데이트가 엄격하게 상호 배제됩니다.

```powershell
./Updater/universal-updater.exe run --config ./Updater/updater.config.json
```

공통 업데이터가 잠금을 유지한 채 자식 앱이 끝날 때까지 기다립니다. 두 번째 `run`, `update`, `rollback`은 즉시 실패합니다. 앱 EXE를 직접 실행하는 경로가 남아 있으면 프로세스 검사로 이미 실행 중인 경우는 막지만, 검사 직후 새로 실행되는 경쟁 상태까지 막을 수 없습니다. 호스트 앱이 자체 실행 진입점을 제공한다면 이 실행 계약을 유지하세요. 앱이 별도 프로세스를 띄운 뒤 바로 종료하는 구조라면 실제 수명 전체를 관리하는 실행 파일을 restart로 지정하세요.

실행 전 업데이트를 수행하려면:

```powershell
./Updater/universal-updater.exe update --config ./Updater/updater.config.json --restart
```

재실행한 앱이 종료될 때까지 업데이터도 실행 상태로 남아 잠금을 보유합니다. 이미 앱이 켜져 있다면 앱을 정상 종료한 다음 호출하세요. 실행 중인 호스트 앱에서 호출할 때는 앱이 업데이터 종료를 기다리지 않고 정상 종료해야 합니다. 업데이터가 프로세스 종료를 강제하지 않으므로, 종료 완료 후 런처가 호출하는 방식이 가장 단순합니다.

## 4. 전체 및 개별 자료 업데이트

```powershell
# 서명된 최신 안정 릴리스 조회 (설치하지 않음)
./Updater/universal-updater.exe check --config ./Updater/updater.config.json
# 모든 컴포넌트 설치
./Updater/universal-updater.exe update --config ./Updater/updater.config.json
# 도움말 자료만 설치 (컴포넌트 ID는 배포자가 정함)
./Updater/universal-updater.exe update --config ./Updater/updater.config.json --component docs
# 최근 성공 설치 또는 미완료 설치 복원
./Updater/universal-updater.exe rollback --config ./Updater/updater.config.json
```

`--tag v1.2.0`은 특정 안정 릴리스를 지정합니다. 이미 수락한 sequence보다 낮은 릴리스는 지정해도 설치하지 않습니다. 수동 롤백은 로컬 백업으로만 수행합니다. 개별 업데이트의 롤백은 **가장 최근 트랜잭션에서 바꾼 파일만** 복원합니다.

종료 코드: `0`은 정상 완료/이미 최신, `1`은 검증·인증·잠금·설치 실패, `2`는 CLI 인자 오류입니다. `run`과 장기 재실행은 앱 종료 코드를 반환합니다. `--restart`의 초기 비정상 종료는 롤백하고 1을 반환합니다. 네트워크 실패 시 런처는 사용자에게 알리고 기존 앱을 `run`으로 실행하도록 정책을 정할 수 있습니다.

## 5. Private 저장소 인증

사용자 자신에게 저장소 읽기 권한이 있어야 합니다. 각 사용자의 최소 권한 fine-grained PAT(대상 저장소의 Contents: read)를 Windows 자격 증명 저장소에 등록합니다. 토큰은 터미널의 숨김 입력으로 받고 명령행이나 JSON에 기록하지 않습니다.

```powershell
./Updater/universal-updater.exe auth --config ./Updater/updater.config.json
./Updater/universal-updater.exe auth-remove --config ./Updater/updater.config.json
```

CI나 비대화형 환경은 설정의 `tokenEnv` 이름(기본 `UNIVERSAL_UPDATER_TOKEN`)에 비밀 환경변수를 주입할 수 있습니다. 환경변수가 자격 증명 저장소보다 우선합니다. PAT를 여러 사용자에게 공유하거나 실행 파일에 포함하지 마세요. 별도 서버 없이 Private 저장소를 사용하려면 사용자별 GitHub 접근 권한이 필요합니다. 익명 사용자 대상 배포는 Public 릴리스를 사용하세요. 앱과 업데이터의 Private 저장소가 다르면 각 저장소용으로 auth를 실행하고, selfUpdate.tokenEnv도 별도로 지정할 수 있습니다.

## 6. 배포자가 업데이트 만들기

[RELEASE_SPEC.md](RELEASE_SPEC.md)의 공통 서명 도구를 호출해 앱 ZIP, 자료 ZIP, 매니페스트, 서명을 생성하고 **동일한 GitHub Release**에 첨부하세요. 앱별로 필요한 작업은 파일 준비, 서명키 보관, 설정 작성, 공통 CLI 호출입니다. 공통 업데이터는 수정하지 않습니다.

## 7. 업데이터 자체 업데이트

설정의 selfUpdate를 공통 업데이터 저장소와 공개키로 지정한 다음:

```powershell
./Updater/universal-updater.exe self-update --config ./Updater/updater.config.json
```

자체 업데이트는 배포 EXE에서 지원합니다. 실행 중인 EXE를 임시 폴더로 복사한 작업자를 시작하고 원본 프로세스가 종료되면 작업자가 공통 서명·백업·롤백 절차로 교체합니다. 업데이터 폴더와 앱 폴더는 반드시 서로 겹치지 않아야 합니다. 공통 업데이터 릴리스 ZIP의 실행 파일명은 `universal-updater.exe`를 유지하고, selfUpdate.appId와 서명 공개키를 맞추세요.

이 명령의 종료 코드 0은 **작업자 시작 성공**입니다. 완료 여부는 작업자 출력과 `Updater/.updater/state.json`의 버전 및 `.updater/journal.json`의 committed 상태로 확인하세요. 실패해도 기존 EXE가 보존/복원됩니다. 작업자가 네트워크 오류로 설치 전 실패한 경우 기존 state는 변하지 않습니다. 작업자 임시 폴더는 실행 중 자신을 삭제할 수 없어 Windows 임시 폴더에 남으며 운영체제 정리 대상입니다. 토큰이나 개인키는 해당 폴더에 저장하지 않습니다.

## 8. 데이터 보호 계약

앱은 사용자 데이터·설정을 preserve 경로 또는 `%LOCALAPPDATA%` 등 설치 트리 밖에 저장하세요. 보호 경로를 포함하는 배포는 건너뛰지 않고 전체 거부합니다. 설정 파일 자신과 `.updater/`도 보호합니다. 기존 파일은 서명된 목록에 있을 때만 교체하며, 목록에 없는 기존 파일은 삭제하지 않습니다. 사용자 데이터 마이그레이션은 앱이 별도 백업·호환성을 책임져야 하며 업데이터는 데이터베이스를 수정하지 않습니다.

설치 루트는 로컬 사용자 전용 디렉터리로 두세요. 네트워크 공유, 링크/정션, 관리자 전용 Program Files에 대한 자동 권한 상승은 지원하지 않습니다. 최초 통합 시 정상 설치, 개별 자료 업데이트, 실행 중 차단, 손상 자산 거부, 설치 실패 복원과 앱 데이터 유지를 해당 앱으로 인수 테스트하세요.
