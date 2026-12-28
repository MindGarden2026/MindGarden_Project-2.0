# 친구 소식 중계 (Cloudflare Workers)

친구가 인사나 선물을 남기면, 정말 남겼는지 확인하고 받는 친구의 휴대폰에 "새 소식이 있어요"만 보내요. 누가, 무엇을 남겼는지는 보내지 않아요.

## 처음 한 번: 비밀 열쇠 만들기
권한이 두 가지뿐인 전용 계정을 써요. Firebase 콘솔의 [새 비공개 키 생성]으로 받은 열쇠는 모든 것을 할 수 있어서 쓰지 않아요.

1. https://console.cloud.google.com/iam-admin/serviceaccounts 에서 게임 프로젝트(mindgarden-b78ca)를 골라요.
2. [서비스 계정 만들기] → 이름 `push-relay` → [만들고 계속하기]
3. 역할 두 개를 더해요: **Firebase Cloud Messaging API Admin**, **Cloud Datastore Viewer** → [완료]
4. 목록에서 `push-relay`를 누르고 [키] → [키 추가] → [새 키 만들기] → JSON → 내려받은 파일 이름을 `push-key.json`으로 바꿔요.

**이 파일은 GitHub에 올리거나 채팅에 붙여넣으면 안 돼요.** 이 폴더에 두지 말고 [다운로드] 폴더에 그대로 두세요.

## 배포
이 폴더(server/push)에서 PowerShell을 열고 한 줄씩:

```
npx wrangler login
npx wrangler deploy
Get-Content "$HOME\Downloads\push-key.json" -Raw | npx wrangler secret put SERVICE_ACCOUNT
```

- 주소가 `https://mindgarden-push.mindgarden2026.workers.dev`와 다르면 `Assets/Scripts/Notice/PushMail.cs`의 `Relay`를 바꿔 주세요.
- 끝나면 `push-key.json`은 휴지통에서도 지워요. 다시 필요하면 새 키를 만들면 돼요.

## 잘 되는지 보기
`npx wrangler tail`을 켜 두고 친구 정원에 인사를 남겨요.

| 나오는 말 | 뜻 |
|---|---|
| `push: sent` | 보냈어요 |
| `push: already` | 한 시간 안에 이미 보냈어요 |
| `push: not listening` | 받는 친구가 알림을 켜지 않았어요 |
| `push: nothing new` | 방금 남긴 인사나 선물을 찾지 못했어요 |
| `push: phone is gone` | 앱을 지웠거나 알림 주소가 바뀌었어요 |
| `push failed: SERVICE_ACCOUNT is missing` | 비밀 열쇠를 아직 넣지 않았어요 |
| `push failed: oauth ...` | 비밀 열쇠가 잘못됐거나 지워졌어요 |
| `push failed: firestore 403` | Cloud Datastore Viewer 역할이 없어요 |
| `push failed: fcm 403` | Firebase Cloud Messaging API Admin 역할이 없어요 |

열쇠가 새어 나간 것 같으면 1번 화면에서 그 키를 바로 지우고 새로 만들어 넣어 주세요.
