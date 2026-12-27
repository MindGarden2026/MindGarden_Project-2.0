package com.mindgarden2026.mg;

import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyPermanentlyInvalidatedException;
import android.security.keystore.KeyProperties;
import android.util.Base64;

import java.security.Key;
import java.security.KeyStore;

import javax.crypto.AEADBadTagException;
import javax.crypto.Cipher;
import javax.crypto.KeyGenerator;
import javax.crypto.spec.GCMParameterSpec;

// 마음 기록의 암호 키를 휴대폰의 금고(Android Keystore)로 잠그고 열어요.
// Unity 쪽은 Assets/Scripts/Emotion/KeyVault.cs 예요. 답은 "ok:내용", "lost:이유", "busy:이유" 가운데 하나예요.
public final class MgVault {
    private MgVault() {}

    private static final String ALIAS = "mg_emotion_key", STORE = "AndroidKeyStore", WAY = "AES/GCM/NoPadding";
    private static final int IV = 12;

    public static String seal(String secret) {
        try {
            Cipher c = Cipher.getInstance(WAY);
            Key key = find();
            c.init(Cipher.ENCRYPT_MODE, key != null ? key : make());
            byte[] body = c.doFinal(Base64.decode(secret, Base64.NO_WRAP)), iv = c.getIV();
            if (iv == null || iv.length != IV) return "busy:iv";
            byte[] box = new byte[IV + body.length];
            System.arraycopy(iv, 0, box, 0, IV);
            System.arraycopy(body, 0, box, IV, body.length);
            return "ok:" + Base64.encodeToString(box, Base64.NO_WRAP);
        } catch (Exception e) {
            return "busy:" + e;
        }
    }

    public static String open(String text) {
        try {
            byte[] box = Base64.decode(text, Base64.NO_WRAP);
            if (box.length <= IV) return "lost:short";
            Key key = find();
            if (key == null) return "lost:no key";
            Cipher c = Cipher.getInstance(WAY);
            c.init(Cipher.DECRYPT_MODE, key, new GCMParameterSpec(128, box, 0, IV));
            return "ok:" + Base64.encodeToString(c.doFinal(box, IV, box.length - IV), Base64.NO_WRAP);
        } catch (AEADBadTagException | KeyPermanentlyInvalidatedException e) {
            return "lost:" + e;
        } catch (Exception e) {
            return "busy:" + e;
        }
    }

    private static Key find() throws Exception {
        KeyStore store = KeyStore.getInstance(STORE);
        store.load(null);
        return store.getKey(ALIAS, null);
    }

    private static Key make() throws Exception {
        KeyGenerator g = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, STORE);
        g.init(new KeyGenParameterSpec.Builder(ALIAS, KeyProperties.PURPOSE_ENCRYPT | KeyProperties.PURPOSE_DECRYPT)
            .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
            .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
            .setKeySize(256)
            .build());
        return g.generateKey();
    }
}
