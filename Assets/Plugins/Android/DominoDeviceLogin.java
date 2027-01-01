package com.tundastudios.domino;

import android.content.Context;
import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyProperties;
import android.util.Base64;
import java.nio.charset.StandardCharsets;
import java.security.KeyStore;
import javax.crypto.Cipher;
import javax.crypto.KeyGenerator;
import javax.crypto.SecretKey;
import javax.crypto.spec.GCMParameterSpec;

public final class DominoDeviceLogin {
    private static KeyStore store() throws Exception {
        KeyStore store = KeyStore.getInstance("AndroidKeyStore");
        store.load(null);
        return store;
    }

    public static String read(Context context, String key) throws Exception {
        String value = context.getSharedPreferences("device_login", 0).getString(key, null);
        if (value == null) return null;
        KeyStore store = store();
        if (!store.containsAlias(key)) return null;
        byte[] bytes = Base64.decode(value, Base64.NO_WRAP);
        Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
        cipher.init(Cipher.DECRYPT_MODE, store.getKey(key, null), new GCMParameterSpec(128, bytes, 0, 12));
        return new String(cipher.doFinal(bytes, 12, bytes.length-12), StandardCharsets.UTF_8);
    }

    public static boolean write(Context context, String key, String value) throws Exception {
        KeyStore store = store();
        android.content.SharedPreferences.Editor prefs = context.getSharedPreferences("device_login", 0).edit();
        if (value.isEmpty()) {
            store.deleteEntry(key);
            return prefs.remove(key).commit();
        }
        if (!store.containsAlias(key)) {
            KeyGenerator generator = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, "AndroidKeyStore");
            generator.init(new KeyGenParameterSpec.Builder(key, KeyProperties.PURPOSE_ENCRYPT | KeyProperties.PURPOSE_DECRYPT)
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).build());
            generator.generateKey();
        }
        Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
        cipher.init(Cipher.ENCRYPT_MODE, (SecretKey)store.getKey(key, null));
        byte[] iv = cipher.getIV();
        if (iv.length != 12) return false;
        byte[] encrypted = cipher.doFinal(value.getBytes(StandardCharsets.UTF_8));
        byte[] combined = new byte[12+encrypted.length];
        System.arraycopy(iv,0,combined,0,12);
        System.arraycopy(encrypted,0,combined,12,encrypted.length);
        return prefs.putString(key, Base64.encodeToString(combined, Base64.NO_WRAP)).commit();
    }
}
