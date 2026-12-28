package com.mindgarden2026.mg;

import android.app.Activity;
import android.content.Intent;
import android.os.CancellationSignal;

import androidx.credentials.Credential;
import androidx.credentials.CredentialManager;
import androidx.credentials.CredentialManagerCallback;
import androidx.credentials.CustomCredential;
import androidx.credentials.GetCredentialRequest;
import androidx.credentials.GetCredentialResponse;
import androidx.credentials.exceptions.GetCredentialCancellationException;
import androidx.credentials.exceptions.GetCredentialException;
import androidx.credentials.exceptions.NoCredentialException;

import com.google.android.libraries.identity.googleid.GetSignInWithGoogleOption;
import com.google.android.libraries.identity.googleid.GoogleIdTokenCredential;
import com.unity3d.player.UnityPlayer;

// 휴대폰의 구글 계정 고르기 창을 띄우고, 고른 계정의 확인표(ID 토큰)를 Unity로 돌려줘요.
// Unity 쪽은 Assets/Scripts/Account/GoogleSignIn.cs 예요.
public final class MgGoogle {
    private MgGoogle() {}

    // google-services.json 안에 있는 웹 클라이언트 번호. Firebase에서 구글 로그인을 켜기 전이면 빈 글자예요.
    public static String webClientId(Activity activity) {
        int id = activity.getResources().getIdentifier("default_web_client_id", "string", activity.getPackageName());
        return id == 0 ? "" : activity.getString(id);
    }

    // 답은 "token:...", "cancel", "none"(휴대폰에 구글 계정이 없음), "error:..." 가운데 하나예요.
    public static void signIn(final Activity activity, final String clientId, final String target, final String method) {
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                try {
                    GetSignInWithGoogleOption option = new GetSignInWithGoogleOption.Builder(clientId).build();
                    GetCredentialRequest request = new GetCredentialRequest.Builder().addCredentialOption(option).build();
                    CredentialManager.create(activity).getCredentialAsync(activity, request, new CancellationSignal(),
                        new java.util.concurrent.Executor() {
                            @Override
                            public void execute(Runnable r) { activity.runOnUiThread(r); }
                        },
                        new CredentialManagerCallback<GetCredentialResponse, GetCredentialException>() {
                            @Override
                            public void onResult(GetCredentialResponse response) {
                                try {
                                    Credential credential = response.getCredential();
                                    if (!(credential instanceof CustomCredential)) {
                                        send(target, method, "error:unexpected " + credential.getType());
                                        return;
                                    }
                                    send(target, method, "token:" + GoogleIdTokenCredential.createFrom(credential.getData()).getIdToken());
                                } catch (Exception e) {
                                    send(target, method, "error:" + e);
                                }
                            }

                            @Override
                            public void onError(GetCredentialException e) {
                                if (e instanceof GetCredentialCancellationException) send(target, method, "cancel");
                                else if (e instanceof NoCredentialException) send(target, method, "none");
                                else send(target, method, "error:" + e.getType() + " " + e.getMessage());
                            }
                        });
                } catch (Throwable e) {
                    send(target, method, "error:" + e);
                }
            }
        });
    }

    private static void send(String target, String method, String message) {
        UnityPlayer.UnitySendMessage(target, method, message);
    }

    // 불러온 정원으로 처음부터 다시 시작해요.
    // Unity의 PlayerPrefs는 조금 뒤에 파일로 적혀요. 바로 끄면 사라지니까, 다 적힐 때까지 기다린 다음에 꺼요.
    public static void restart(Activity activity) {
        activity.getSharedPreferences(activity.getPackageName() + ".v2.playerprefs", Activity.MODE_PRIVATE).edit().commit();
        Intent intent = activity.getPackageManager().getLaunchIntentForPackage(activity.getPackageName());
        if (intent != null) {
            intent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TASK);
            activity.startActivity(intent);
        }
        Runtime.getRuntime().exit(0);
    }
}
