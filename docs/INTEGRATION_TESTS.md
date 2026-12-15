# UniversalUpdater 연동 검증

## 로컬 사전 검증 (2026-12-14)

- 캡처 코어 자체 테스트 48개 통과.
- 최초 설치 ZIP에서 추출한 격리 설치본으로 제품별 연동 검증 16개 통과.
- 설정 스키마, 분리된 설치 루트, 공통 자체 업데이트 신뢰 설정 확인.
- 매니페스트 변조·서명 손상·ZIP 해시 손상 거부.
- docs 개별 적용과 복구, 교체 중 오류 주입 롤백.
- installing 저널을 공식 EXE가 다음 실행 전에 복구.
- data/settings 테스트 파일 보존.
- 실제 배포 CaptureTool.exe의 관리 부모 검사, 공식 run 수명 관리, 두 번째 run 및 실행 중 update 거부.
- CaptureTool.exe 직접 실행이 외부 런처와 공식 run으로 연결되는 경로 확인.

실제 사용자 설치본이 아닌 배포 ZIP을 `.tools/integration`의 고유 폴더에 추출하여 검증했습니다. 앱의 integration-probe는 실제 배포 바이너리의 실행 연결만 시험하며 화면·트레이·단축키·클립보드·실사용 설정은 사용하지 않습니다. 정상 GUI 화면 조작을 수행한 결과로 간주하지 않습니다.

## 게시 후 실제 배포 검증 (2026-12-14)

[v1.1.0 공개 릴리스](https://github.com/suntuttle/BareCapture/releases/tag/v1.1.0)의 sequence는 1입니다. 최초 설치 ZIP에서 추출한 별도 설치본으로 `tools/test_integration.py --online`의 25개 검증이 모두 통과했습니다. 위 16개에 더해 다음을 확인했습니다.

- 업데이트 확인 실패 시 기존 앱 실행, 실패 종료 코드 유지.
- 실제 GitHub 매니페스트 다운로드와 서명 검증.
- 신뢰하지 않는 공개키로 서명 검증 시 공식 EXE가 거부.
- GitHub에서 docs만 다운로드하여 설치.
- 공식 CLI로 다운로드한 docs 롤백.
- GitHub에서 app과 docs 전체 설치.
- `update --restart`로 실제 갱신된 실행 파일의 시작과 수명 관리.
- 전체 업데이트 후 테스트 사용자 데이터와 설정 보존.
- 분리된 Updater 경로에서 공식 자체 업데이트 작업자의 committed 저널 및 v1.0.0 상태 확인.

첫 익명 요청으로 실제 릴리스 서명 검증에 성공한 뒤 공유 IP의 GitHub API 요청 제한(HTTP 403)에 도달했습니다. 전체 25개 재검증은 게시자의 기존 인증을 테스트 프로세스 환경에만 전달하여 수행했습니다. 인증 정보는 파일·명령줄·배포물에 저장하지 않았습니다. 공개 배포 설정에는 토큰이 없으며, 익명 접근에도 GitHub 요청 제한은 적용됩니다.

[최초 GitHub Actions 빌드](https://github.com/suntuttle/BareCapture/actions/runs/49198696061)도 성공했습니다. CI는 서명 키 없이 빌드·코어 테스트·미서명 패키지 생성을 수행합니다. 정상 GUI의 캡처·편집 조작은 이번 연동 검증 범위에 포함하지 않았습니다.
