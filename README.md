# 담백캡처 v.1.1.2

가볍고 담백한 Windows x64 캡처·편집 프로그램입니다. C#/.NET 8 WPF로 만들었으며 광고·로그인·분석 기능이 없습니다. 일반 실행과 캡처는 오프라인으로 동작하고, 사용자가 업데이트를 요청할 때만 GitHub Releases에 연결합니다.

## 다운로드와 실행

[최신 릴리스](https://github.com/suntuttle/BareCapture/releases/latest)의 **BareCapture-1.1.2-win-x64.zip**을 사용자 전용 로컬 폴더에 전체 해제한 후 **담백캡처.exe**를 실행하세요. .NET 및 Python을 따로 설치할 필요가 없습니다. App/Updater 폴더를 함께 유지해야 합니다.

구버전 1.0.x 사용자는 기존 앱을 종료한 뒤 새 패키지로 전환하세요. `%LOCALAPPDATA%/BareCapture`의 기존 설정을 그대로 사용합니다. 바탕화면·시작 메뉴 바로가기는 패키지의 Install-Shortcuts.ps1로 만들 수 있습니다.

## 기능

- 자유 영역·1:1·전체 화면 캡처, Shift 정사각형, 십자선·확대경
- Crop, 색상·두께를 지정하는 사각형, Undo/Redo 50개
- 클립보드 복사·PNG 저장, 최근 캡처 목록
- 글로벌 단축키·트레이·환경설정
- 공통 UniversalUpdater를 통한 서명 업데이트와 복구

단축키: Ctrl+Shift+C 영역, Ctrl+Shift+Q 정사각형, Ctrl+Shift+A 전체 화면, Ctrl+C 복사, Ctrl+S 저장, Ctrl+Z/Y Undo/Redo.

## 업데이트 구조

이 프로젝트는 **UniversalUpdater 공식 배포 EXE를 재사용하며 별도 업데이터 엔진을 개발하지 않습니다.** 공식 v1.0.0의 체크섬·Ed25519 서명·EXE 해시를 검증해 사용했습니다. 앱과 공통 업데이터는 서로 다른 키로 서명합니다.

실행창·편집창·트레이에서 **업데이트 확인**을 누르면 앱을 유지한 채 서명된 최신 버전을 확인합니다. 같은 버전이거나 새 버전 설치를 거절하면 그대로 작업할 수 있습니다. 설치에 동의하고 미저장 편집 처리를 마치면 앱이 종료됩니다. 런처가 기존 프로세스 종료를 기다린 뒤 공식 업데이터로 설치하고 앱을 다시 엽니다.

- [사용 방법](docs/USER_GUIDE.md)
- [연동·배포·서명키 보관·복구 안내](docs/UPDATES.md)
- [연동 검증 결과](docs/INTEGRATION_TESTS.md)
- [기존 캡처 기능 개발·검증 기록](VALIDATION.md)
- [실제 배포 설정](packaging/updater.config.json)
- [공통 업데이터 버전과 해시](vendor/updater-version.json)

## 개발 및 배포

.NET 8 SDK, 배포용 Python 3.12와 requirements-release.txt가 필요합니다. 사용자 PC에는 Python이 필요하지 않습니다.

```powershell
python -m pip install -r requirements-release.txt
./build.ps1                # 캡처 코어 빌드 및 자체 테스트
./publish.ps1              # 서명 없는 최초 설치 패키지 빌드
./publish.ps1 -Sign        # 로컬 Windows 자격 증명 저장소 키로 서명
python tools/test_integration.py
python tools/github_release.py draft
python tools/github_release.py publish
python tools/test_integration.py --online
```

버전은 csproj와 packaging/release.json에, sequence는 packaging/release.json에 관리합니다. 새 릴리스는 sequence를 증가시켜야 합니다. GitHub Actions는 비서명 artifact만 생성하고 공식 자산을 게시·덮어쓰지 않습니다. 서명 개인키를 GitHub에 등록하지 않았습니다.

## 검증 범위

캡처 코어 합성 테스트 및 격리 설치 연동 테스트를 수행합니다. 실제 혼합 DPI 모니터에서의 캡처·카카오톡 붙여넣기·정상 GUI의 수동 동작은 자동으로 조작하지 않았습니다. 테스트 모드는 실제 배포 EXE와 공식 업데이터를 사용하되 화면·클립보드·실사용 설정에 접근하지 않습니다.
