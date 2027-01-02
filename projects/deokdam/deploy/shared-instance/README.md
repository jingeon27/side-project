# 덕담집 종료 상태

공용 EC2와 Caddy는 Game Mate와 피식이 사용합니다. 두 서비스와 대표 도메인의 `/ads.txt`는 유지합니다. 덕담집 웹과 추론 서버는 2027년 1월 2일에 중지했습니다.

## 도메인

[공용 Caddyfile](../../../../deploy/shared-instance/Caddyfile)의 `/config/deokdam/*.caddy` 가져오기를 유지합니다. 이 경로의 두 설정은 앱이나 별도 네트워크 없이 응답합니다.

- `site.caddy`는 [종료 안내](Caddyfile.deokdam)를 제공합니다. 웹, 로그인 콜백, 기록장, 결제 API를 포함한 모든 경로가 HTTP 410입니다.
- `adsense-apex.caddy`는 `bambyul.com/ads.txt`만 기존 내용으로 응답하며 이외 경로에는 종료 안내를 반환합니다. 이전에 저장한 308 리디렉션을 따라가더라도 도착지에 같은 안내가 표시됩니다.

두 도메인 모두 종료 응답에 `Cache-Control: no-store`와 `X-Robots-Tag: noindex, nofollow`를 설정했습니다. 서비스별 프록시 설정과 데이터 사본은 서버 내 접근이 제한된 백업 디렉터리에 보관합니다.

## 회원과 주문 백업

중지 전 계정과 기록이 있는 `accounts.sqlite`를 복사해 SQLite 무결성을 확인했습니다. 당시 주문 볼륨에 별도 `orders.sqlite` 파일은 없었습니다. 원래 볼륨과 서버 내부 백업은 보존했습니다. 데이터 파일과 환경 변수 값은 저장소에 넣지 않습니다.

## 확인

```sh
curl -sSI https://deokdam.bambyul.com/
curl -sSI https://deokdam.bambyul.com/api/auth/status
curl -sSI https://bambyul.com/
curl -sSI https://bambyul.com/ads.txt
```

앞의 세 요청은 410, 마지막 요청은 200을 반환합니다. [종료 전 구성과 백업 절차](https://github.com/jingeon27/side-project/blob/38639657e08f88cf7d9e92e3400e4527467ae2e3/projects/deokdam/deploy/shared-instance/README.md)는 이전 버전에 남아 있습니다.
