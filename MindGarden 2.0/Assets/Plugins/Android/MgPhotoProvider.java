package com.mindgarden2026.mg;

import android.content.ContentProvider;
import android.content.ContentValues;
import android.database.Cursor;
import android.database.MatrixCursor;
import android.net.Uri;
import android.os.ParcelFileDescriptor;
import android.provider.OpenableColumns;

import java.io.File;
import java.io.FileNotFoundException;

// [보내기]로 고른 앱에 그 사진 한 장만 읽게 해 주는 창구예요. (AndroidManifest에는 PhotoManifest.cs가 빌드할 때 넣어요)
public final class MgPhotoProvider extends ContentProvider {
    @Override
    public boolean onCreate() { return true; }

    private File find(Uri uri) {
        String name = uri.getLastPathSegment();
        if (getContext() == null || name == null || !name.matches("[A-Za-z0-9_]+\\.jpg")) return null;     // 다른 파일은 열어 주지 않아요
        File f = new File(new File(getContext().getCacheDir(), MgPhoto.SHARED), name);
        return f.isFile() ? f : null;
    }

    @Override
    public ParcelFileDescriptor openFile(Uri uri, String mode) throws FileNotFoundException {
        File f = find(uri);
        if (f == null || !"r".equals(mode)) throw new FileNotFoundException();
        return ParcelFileDescriptor.open(f, ParcelFileDescriptor.MODE_READ_ONLY);
    }

    @Override
    public Cursor query(Uri uri, String[] want, String where, String[] args, String order) {
        File f = find(uri);
        if (want == null) want = new String[] { OpenableColumns.DISPLAY_NAME, OpenableColumns.SIZE };
        MatrixCursor c = new MatrixCursor(want, 1);
        if (f == null) return c;
        Object[] row = new Object[want.length];
        for (int i = 0; i < want.length; i++) {
            if (OpenableColumns.DISPLAY_NAME.equals(want[i])) row[i] = f.getName();
            else if (OpenableColumns.SIZE.equals(want[i])) row[i] = f.length();
        }
        c.addRow(row);
        return c;
    }

    @Override
    public String getType(Uri uri) { return "image/jpeg"; }

    @Override
    public Uri insert(Uri uri, ContentValues values) { return null; }

    @Override
    public int delete(Uri uri, String where, String[] args) { return 0; }

    @Override
    public int update(Uri uri, ContentValues values, String where, String[] args) { return 0; }
}
