package com.mindgarden2026.mg;

import android.Manifest;
import android.app.Activity;
import android.content.ClipData;
import android.content.ContentResolver;
import android.content.ContentValues;
import android.content.Context;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.media.MediaScannerConnection;
import android.net.Uri;
import android.os.Build;
import android.os.Environment;
import android.provider.MediaStore;

import com.unity3d.player.UnityPlayer;

import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;

// 찍은 사진을 앨범에 저장하고 다른 앱으로 보내요. Unity 쪽은 Assets/Scripts/UI/Photo/PhotoStore.cs 예요.
public final class MgPhoto {
    private MgPhoto() {}

    private static final String ALBUM = "몽이네 정원";
    static final String SHARED = "mg_shared_photos";      // 보낼 사진을 잠깐 두는 곳 (앱 안)

    // 안드로이드 9까지만 저장 권한이 필요해요
    public static boolean needsPermission() {
        Activity activity = UnityPlayer.currentActivity;
        return Build.VERSION.SDK_INT < 29 && activity != null
            && activity.checkSelfPermission(Manifest.permission.WRITE_EXTERNAL_STORAGE) != PackageManager.PERMISSION_GRANTED;
    }

    // 잘 되면 빈 글자, 아니면 까닭을 돌려줘요
    public static String save(String path, String name) {
        Context context = UnityPlayer.currentActivity;
        if (context == null) return "no activity";
        try {
            if (Build.VERSION.SDK_INT >= 29) Api29.save(context, new File(path), name);
            else saveOld(context, new File(path), name);
            return "";
        } catch (IOException | RuntimeException e) {
            return String.valueOf(e);
        }
    }

    private static final class Api29 {
        static void save(Context context, File from, String name) throws IOException {
            ContentResolver resolver = context.getContentResolver();
            ContentValues v = new ContentValues();
            v.put(MediaStore.MediaColumns.DISPLAY_NAME, name);
            v.put(MediaStore.MediaColumns.MIME_TYPE, "image/jpeg");
            v.put(MediaStore.MediaColumns.RELATIVE_PATH, Environment.DIRECTORY_PICTURES + "/" + ALBUM);
            v.put(MediaStore.MediaColumns.IS_PENDING, 1);
            Uri uri = resolver.insert(MediaStore.Images.Media.getContentUri(MediaStore.VOLUME_EXTERNAL_PRIMARY), v);
            if (uri == null) throw new IOException("insert failed");
            try {
                try (OutputStream out = resolver.openOutputStream(uri)) {
                    if (out == null) throw new IOException("no stream");
                    copy(from, out);
                }
                ContentValues done = new ContentValues();
                done.put(MediaStore.MediaColumns.IS_PENDING, 0);
                resolver.update(uri, done, null, null);
            } catch (IOException | RuntimeException e) {
                resolver.delete(uri, null, null);       // 쓰다 만 사진이 앨범에 남지 않게
                throw e;
            }
        }
    }

    @SuppressWarnings("deprecation")
    private static void saveOld(Context context, File from, String name) throws IOException {
        File folder = new File(Environment.getExternalStoragePublicDirectory(Environment.DIRECTORY_PICTURES), ALBUM);
        if (!folder.isDirectory() && !folder.mkdirs()) throw new IOException("no folder");
        File to = new File(folder, name);
        try (OutputStream out = new FileOutputStream(to)) { copy(from, out); }
        MediaScannerConnection.scanFile(context, new String[] { to.getAbsolutePath() }, new String[] { "image/jpeg" }, null);
    }

    // 보내기 창을 열어요. 고른 앱만 이 사진 한 장을 읽을 수 있어요
    public static String share(String path, String name, final String title) {
        final Activity activity = UnityPlayer.currentActivity;
        if (activity == null) return "no activity";
        try {
            File folder = new File(activity.getCacheDir(), SHARED);
            if (!folder.isDirectory() && !folder.mkdirs()) return "no folder";
            File[] old = folder.listFiles();
            long day = System.currentTimeMillis() - 24L * 60L * 60L * 1000L;
            if (old != null) for (File f : old) if (f.lastModified() < day) f.delete();     // 하루 지난 것은 치워요
            try (OutputStream out = new FileOutputStream(new File(folder, name))) { copy(new File(path), out); }

            Uri uri = new Uri.Builder().scheme("content").authority(activity.getPackageName() + ".photos").appendPath(name).build();
            final Intent send = new Intent(Intent.ACTION_SEND);
            send.setType("image/jpeg");
            send.putExtra(Intent.EXTRA_STREAM, uri);
            send.setClipData(ClipData.newRawUri(title, uri));
            send.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
            activity.runOnUiThread(new Runnable() {
                @Override
                public void run() {
                    try {
                        Intent chooser = Intent.createChooser(send, title);
                        chooser.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
                        activity.startActivity(chooser);
                    } catch (RuntimeException e) {
                        android.util.Log.w("MindGarden", "share", e);
                    }
                }
            });
            return "";
        } catch (IOException | RuntimeException e) {
            return String.valueOf(e);
        }
    }

    private static void copy(File from, OutputStream out) throws IOException {
        try (InputStream in = new FileInputStream(from)) {
            byte[] buffer = new byte[65536];
            int n;
            while ((n = in.read(buffer)) > 0) out.write(buffer, 0, n);
        }
    }
}
