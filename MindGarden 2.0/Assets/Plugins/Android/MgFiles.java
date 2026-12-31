package com.mindgarden2026.mg;

import android.app.Activity;
import android.app.Fragment;
import android.content.ActivityNotFoundException;
import android.content.ContentResolver;
import android.content.Context;
import android.content.Intent;
import android.database.Cursor;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Matrix;
import android.media.ExifInterface;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.provider.MediaStore;

import com.unity3d.player.UnityPlayer;

import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;

// 사진 고르기, 백업 파일 저장하고 열기. Unity 쪽은 Assets/Scripts/Diary/PhoneFiles.cs 예요.
// 휴대폰의 고르기 창을 쓰기 때문에 권한이 필요 없고, 고른 것 하나만 읽을 수 있어요.
public final class MgFiles {
    private MgFiles() {}

    private static final String TAG = "mg_files";
    private static String what, path, name, target, method;
    private static int side;

    // kind: photo(사진 고르기), save(파일 저장), open(파일 열기). 답은 ok, no, 또는 까닭
    public static void ask(final String kind, String file, String title, int photoSide, String object, String call) {
        what = kind;
        path = file;
        name = title;
        side = photoSide;
        target = object;
        method = call;
        final Activity a = UnityPlayer.currentActivity;
        if (a == null) { tell("no activity"); return; }
        a.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                try { show(a); }
                catch (RuntimeException e) { tell(String.valueOf(e)); }
            }
        });
    }

    @SuppressWarnings("deprecation")
    private static void show(Activity a) {
        Fragment old = a.getFragmentManager().findFragmentByTag(TAG);
        if (old != null) a.getFragmentManager().beginTransaction().remove(old).commitAllowingStateLoss();
        a.getFragmentManager().beginTransaction().add(new Asker(), TAG).commitAllowingStateLoss();
    }

    private static Intent intent() {
        if ("save".equals(what)) {
            Intent i = new Intent(Intent.ACTION_CREATE_DOCUMENT);
            i.addCategory(Intent.CATEGORY_OPENABLE);
            i.setType("application/octet-stream");
            i.putExtra(Intent.EXTRA_TITLE, name);
            return i;
        }
        if ("open".equals(what)) {
            Intent i = new Intent(Intent.ACTION_OPEN_DOCUMENT);
            i.addCategory(Intent.CATEGORY_OPENABLE);
            i.setType("*/*");
            return i;
        }
        if (Build.VERSION.SDK_INT >= 33) {
            Intent i = new Intent(MediaStore.ACTION_PICK_IMAGES);
            i.setType("image/*");
            return i;
        }
        return album();
    }

    private static Intent album() {
        Intent i = new Intent(Intent.ACTION_GET_CONTENT);
        i.addCategory(Intent.CATEGORY_OPENABLE);
        i.setType("image/*");
        return i;
    }

    // 고르기 창의 답을 받는, 화면이 없는 조각
    @SuppressWarnings("deprecation")
    public static final class Asker extends Fragment {
        private static final int CODE = 7301;

        @Override
        public void onCreate(Bundle saved) {
            super.onCreate(saved);
            if (saved != null) return;      // 게임이 다시 켜지며 되살아난 조각. 답만 받고 사라져요
            try { startActivityForResult(intent(), CODE); }
            catch (ActivityNotFoundException e) {
                if (!"photo".equals(what)) { leave(); tell("no app"); return; }
                try { startActivityForResult(album(), CODE); }
                catch (ActivityNotFoundException again) { leave(); tell("no app"); }
            }
        }

        private void leave() {
            if (getFragmentManager() != null) getFragmentManager().beginTransaction().remove(this).commitAllowingStateLoss();
        }

        @Override
        public void onActivityResult(int code, int result, Intent data) {
            super.onActivityResult(code, result, data);
            if (code != CODE) return;
            leave();
            if (target == null) return;     // 그사이 게임이 꺼졌다 켜졌어요
            final Uri uri = result == Activity.RESULT_OK && data != null ? data.getData() : null;
            if (uri == null) { tell("no"); return; }
            final Context context = getActivity().getApplicationContext();
            final String kind = what, file = path;
            final int most = side;
            new Thread(new Runnable() {
                @Override
                public void run() {
                    try {
                        if ("photo".equals(kind)) shrink(context, uri, new File(file), most);
                        else if ("save".equals(kind)) {
                            try (InputStream in = new FileInputStream(file); OutputStream out = context.getContentResolver().openOutputStream(uri)) { copy(in, out); }
                        } else {
                            try (InputStream in = context.getContentResolver().openInputStream(uri); OutputStream out = new FileOutputStream(file)) { copy(in, out); }
                        }
                        tell("ok");
                    } catch (IOException | RuntimeException | OutOfMemoryError e) {
                        tell(String.valueOf(e));
                    }
                }
            }).start();
        }
    }

    private static void tell(String answer) {
        if (target != null) UnityPlayer.UnitySendMessage(target, method, answer);
    }

    private static void copy(InputStream in, OutputStream out) throws IOException {
        if (in == null || out == null) throw new IOException("no stream");
        byte[] buffer = new byte[65536];
        int n;
        while ((n = in.read(buffer)) > 0) out.write(buffer, 0, n);
    }

    // ---------- 게임에서 찍은 사진 ----------

    // 이 게임이 앨범에 저장한 사진들의 주소 (새것부터, 줄바꿈으로 이어요)
    @SuppressWarnings("deprecation")
    public static String mine(int most) {
        Activity a = UnityPlayer.currentActivity;
        if (a == null || MgPhoto.needsPermission()) return "";
        boolean fresh = Build.VERSION.SDK_INT >= 29;        // 안드로이드 10부터는 권한 없이도 이 게임이 저장한 사진은 보여요
        // 일기를 저장한 사진(MongiDiary_)은 빼고 정원에서 찍은 것만
        String where = MediaStore.MediaColumns.DISPLAY_NAME + " LIKE ? AND " + (fresh ? MediaStore.MediaColumns.RELATIVE_PATH + " LIKE ?" : MediaStore.MediaColumns.DATA + " LIKE ?");
        StringBuilder all = new StringBuilder();
        Uri table = MediaStore.Images.Media.EXTERNAL_CONTENT_URI;
        try (Cursor c = a.getContentResolver().query(table, new String[] { MediaStore.MediaColumns._ID }, where,
                new String[] { "MongiGarden%", "%/" + MgPhoto.ALBUM + "/%" }, MediaStore.MediaColumns.DATE_ADDED + " DESC")) {
            for (int i = 0; c != null && i < most && c.moveToNext(); i++) all.append(Uri.withAppendedPath(table, String.valueOf(c.getLong(0)))).append('\n');
        } catch (RuntimeException e) {
            android.util.Log.w("MindGarden", "mine", e);
        }
        return all.toString();
    }

    // 사진 하나를 작은 jpg로. 잘 되면 빈 글자, 아니면 까닭을 돌려줘요
    public static String read(String photo, String to, int most) {
        Activity a = UnityPlayer.currentActivity;
        if (a == null) return "no activity";
        try { shrink(a, Uri.parse(photo), new File(to), most); return ""; }
        catch (IOException | RuntimeException | OutOfMemoryError e) { return String.valueOf(e); }
    }

    private static void shrink(Context context, Uri uri, File to, int most) throws IOException {
        ContentResolver r = context.getContentResolver();
        BitmapFactory.Options o = new BitmapFactory.Options();
        o.inJustDecodeBounds = true;
        try (InputStream in = r.openInputStream(uri)) { BitmapFactory.decodeStream(in, null, o); }
        int big = Math.max(o.outWidth, o.outHeight);
        if (big <= 0) throw new IOException("not a picture");
        o.inJustDecodeBounds = false;
        o.inSampleSize = 1;
        while (big / (o.inSampleSize * 2) >= most) o.inSampleSize *= 2;
        Bitmap b;
        try (InputStream in = r.openInputStream(uri)) { b = BitmapFactory.decodeStream(in, null, o); }
        if (b == null) throw new IOException("not a picture");

        Matrix m = new Matrix();
        float k = Math.min(1f, most / (float) Math.max(b.getWidth(), b.getHeight()));
        m.postScale(k, k);
        turn(r, uri, m);
        Bitmap small = Bitmap.createBitmap(b, 0, 0, b.getWidth(), b.getHeight(), m, true);
        if (small.hasAlpha()) {             // 비치는 그림은 하얀 종이에 얹어요
            Bitmap paper = Bitmap.createBitmap(small.getWidth(), small.getHeight(), Bitmap.Config.ARGB_8888);
            paper.eraseColor(Color.WHITE);
            new Canvas(paper).drawBitmap(small, 0f, 0f, null);
            small = paper;
        }
        try (OutputStream out = new FileOutputStream(to)) {
            if (!small.compress(Bitmap.CompressFormat.JPEG, 86, out)) throw new IOException("compress");
        }
    }

    // 휴대폰을 돌려 찍은 사진을 바로 세워요
    private static void turn(ContentResolver r, Uri uri, Matrix m) {
        int way = ExifInterface.ORIENTATION_NORMAL;
        try (InputStream in = r.openInputStream(uri)) {
            if (in != null) way = new ExifInterface(in).getAttributeInt(ExifInterface.TAG_ORIENTATION, way);
        } catch (IOException | RuntimeException e) {
            return;
        }
        switch (way) {
            case ExifInterface.ORIENTATION_FLIP_HORIZONTAL: m.postScale(-1f, 1f); break;
            case ExifInterface.ORIENTATION_ROTATE_180: m.postRotate(180f); break;
            case ExifInterface.ORIENTATION_FLIP_VERTICAL: m.postScale(1f, -1f); break;
            case ExifInterface.ORIENTATION_TRANSPOSE: m.postRotate(90f); m.postScale(-1f, 1f); break;
            case ExifInterface.ORIENTATION_ROTATE_90: m.postRotate(90f); break;
            case ExifInterface.ORIENTATION_TRANSVERSE: m.postRotate(-90f); m.postScale(-1f, 1f); break;
            case ExifInterface.ORIENTATION_ROTATE_270: m.postRotate(-90f); break;
            default: break;
        }
    }
}
