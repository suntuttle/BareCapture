# 업데이트 배포 규격 v1

## GitHub Release 구성

안정 상태로 게시한 GitHub Release마다 다음 자산을 첨부합니다. draft/prerelease는 설치하지 않습니다. Public/Private 모두 같은 형식이며 인증만 다릅니다.

```text
update-manifest.json
update-manifest.json.sig
app.zip
docs.zip                  # 개별 자료 컴포넌트 예시
```

매니페스트는 UTF-8 JSON입니다. `.sig` 파일은 **매니페스트 원본 바이트 전체**의 Ed25519 서명을 Base64 인코딩한 ASCII입니다. 서명 후 줄바꿈/들여쓰기를 변경하면 안 됩니다. 비밀키는 배포자만 보유하며 클라이언트에는 32바이트 공개키의 Base64 문자열만 둡니다. `publicKeys`는 키 교체 중 복수 키를 허용합니다. 예전 키를 제거하려면 신뢰할 수 있는 설정 배포 절차가 필요합니다.

매니페스트 예시(해시 값은 실제 파일 해시로 생성):

```json
{
  "schemaVersion": 1,
  "appId": "com.example.myapp",
  "version": "1.2.0",
  "sequence": 12,
  "components": [
    {
      "id": "app",
      "asset": "app.zip",
      "sha256": "<ZIP 원본 바이트의 소문자 SHA256 64자리>",
      "files": {"MyApp.exe": "<압축 해제한 파일의 소문자 SHA256 64자리>"}
    },
    {
      "id": "docs",
      "asset": "docs.zip",
      "sha256": "<ZIP SHA256>",
      "files": {"docs/help.pdf": "<파일 SHA256>"}
    }
  ]
}
```

정식 기계 판독 규격: `universal_updater/schemas/update-manifest.schema.json`.

## 파일 규칙

- ZIP 안의 경로는 앱 설치 루트 기준이며 `/`로 구분합니다. 최상위 `MyApp/` 같은 포장 폴더를 넣지 마세요.
- ZIP에는 선언된 일반 파일만 정확히 한 번씩 넣습니다. 디렉터리 엔트리, 링크, 정션, 절대 경로, `..`, ADS, 장치명, 대소문자 중복과 파일/디렉터리 경로 충돌은 금지합니다.
- 컴포넌트끼리 파일 경로를 공유하지 않습니다. 전체 설치는 모든 컴포넌트를 한 트랜잭션으로 처리합니다.
- preserve에 포함된 파일, updater.config.json 자신, `.updater/`는 배포할 수 없습니다.
- ZIP과 파일별 SHA256이 모두 일치해야 설치합니다. 기본 다운로드 상한은 자산당 2 GiB, 압축 해제 총량은 4 GiB, 총 파일 수는 10,000입니다. 다운로드는 상한 내 메모리 버퍼를 사용하므로 대형 자산은 여러 컴포넌트로 나누고 PC 메모리에 맞게 제한을 낮추세요.
- 삭제/설치 후 스크립트/레지스트리 변경 기능은 없습니다. 목록에 없는 기존 파일은 남습니다. 파일명 교체 시 이전 파일이 남아도 앱 동작에 영향이 없도록 배포하세요.

## 버전과 재배포

`version`은 `1.2.0`과 같이 Python packaging이 이해하는 버전 문자열입니다. 설치 순서는 `sequence` 양의 정수로 판단합니다. 저장소·앱별로 **새 릴리스마다 반드시 증가**시킵니다. 같은 sequence에 내용을 변경하지 마세요. 개별 컴포넌트 설치 후 나머지 컴포넌트를 같은 매니페스트로 설치할 수 있습니다. 매니페스트가 바뀌면 sequence도 증가해야 합니다.

보안 기준인 `.updater/trust.json`은 수동 롤백으로 낮아지지 않습니다. 이미 수락한 최신 sequence보다 오래된 네트워크 릴리스는 거부합니다. 최초 설치의 최신성은 GitHub API와 HTTPS에 의존하며, 아직 본 적 없는 더 최신 릴리스가 존재하는지 오프라인으로 증명하지는 않습니다.

## 공통 배포 도구 사용

소스 프로젝트에서 최초 키 생성(한 번만):

```powershell
# 비밀 저장소에서 주입하세요. PowerShell 기록에 실제 비밀번호를 적지 마세요.
# UPDATER_SIGNING_PASSWORD 환경변수가 이미 설정되어 있다고 가정합니다.
python tools/publish.py keygen --private-key C:/Secure/myapp-signing.pem
```

출력된 공개키를 클라이언트 설정 publicKeys에 넣습니다. 암호화된 PEM 개인키는 저장소 밖에 보관하고 백업하세요. 암호는 환경변수로 주입하며 `.pem`, `.key`는 Git에서 제외됩니다.

```powershell
# staging/app에는 MyApp.exe 등 프로그램 파일만 둡니다.
# staging/docs에는 docs/help.pdf처럼 설치 루트 기준 폴더를 둡니다.
python tools/publish.py release --private-key C:/Secure/myapp-signing.pem --app-id com.example.myapp --version 1.2.0 --sequence 12 --component app=staging/app --component docs=staging/docs --output release-assets
gh release create v1.2.0 ./release-assets/* --repo OWNER/MYAPP --title v1.2.0
```

서명 도구는 JSON/ZIP 규칙을 검증합니다. 소비 앱의 preserve 규칙은 배포자가 추가로 확인하세요. 전부 첨부하기 전에는 draft Release로 준비하고 마지막에 게시하는 방식을 권장합니다. GitHub 웹 UI로 수동 업로드해도 같습니다. 저장소 접근과 release 업로드용 gh 인증은 배포자 환경에서 별도로 수행합니다.

## 업데이터 자체 배포

`staging/updater/universal-updater.exe`에 새 공통 EXE를 넣고 위와 같은 도구로 서명합니다.

```powershell
python tools/publish.py release --private-key C:/Secure/updater-signing.pem --app-id com.example.universal-updater --version 1.1.0 --sequence 2 --component updater=staging/updater --output updater-release-assets
```

공통 업데이터 GitHub Release에 ZIP·매니페스트·서명을 첨부합니다. **소비 앱의 updater.config.json은 포함하지 마세요.** 자체 업데이트 작업자는 기존 설정을 보존합니다. 빌드 CI가 생성하는 사용 편의용 배포 ZIP과, 이 서명 도구가 만드는 설치 자산 ZIP은 용도가 다릅니다. 자체 업데이트에는 반드시 서명된 설치 자산을 사용합니다.

## 설치와 복구 절차

1. 앱 공통 잠금 획득. 미완료 journal이 있으면 먼저 이전 상태 복구.
2. GitHub API로 안정 릴리스와 자산 조회. 호스트를 제한하고 리다이렉트 시 API 외 호스트에 토큰을 전달하지 않음.
3. 공개키로 서명을 검증하고 앱 ID·스키마·sequence·보호 경로 검사.
4. 선택한 ZIP들을 다운로드하고 ZIP/내부 파일 검증. 설치 대상은 아직 변경하지 않음.
5. 앱 실행 여부 재검사, 디스크 여유 확인, 기존 파일 백업.
6. 교체 전에 `journal.json`을 installing으로 기록. 파일별 원자적 교체.
7. 설치 상태와 보안 기준 기록 후 committed 확정. 다음 업데이트 전까지 최근 백업 유지.
8. 오류면 백업 복원 및 새로 생성한 파일 제거. 강제 프로세스 종료 시 다음 호출에서 복구.

여러 파일이 한 번에 원자적으로 바뀌지는 않습니다. 공통 잠금과 앱 종료 계약으로 중간 상태 접근을 막습니다. 갑작스러운 전원 손실이나 디스크/파일시스템 고장에 대한 완전한 내구성 보장은 별도 OS/스토리지 백업이 필요합니다.
