package com.mindgarden2026.mg;

import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;

import java.util.Calendar;

// 정해 둔 시각이 되거나 휴대폰을 껐다 켰을 때 안드로이드가 불러 줘요. (NoticeManifest.cs가 빌드할 때 등록해요)
public final class MgNotifyReceiver extends BroadcastReceiver {
    private static final int QUIET_FROM = 21, QUIET_TO = 8;       // GardenNotices.cs와 같아야 해요
    private static final int FIRST_HELLO = 10;                    // 10번부터는 몽이의 안부
    private static final long TOO_LATE = 3L * 60L * 60L * 1000L;

    // 조용한 시간이면 아침 8시의 시각, 아니면 0
    static long morning() {
        Calendar now = Calendar.getInstance();
        int hour = now.get(Calendar.HOUR_OF_DAY);
        if (hour < QUIET_FROM && hour >= QUIET_TO) return 0L;
        if (hour >= QUIET_FROM) now.add(Calendar.DAY_OF_MONTH, 1);
        now.set(Calendar.HOUR_OF_DAY, QUIET_TO);
        now.set(Calendar.MINUTE, 0);
        now.set(Calendar.SECOND, 0);
        return now.getTimeInMillis();
    }

    @Override
    public void onReceive(Context c, Intent intent) {
        try {
            String action = intent.getAction();
            if (Intent.ACTION_BOOT_COMPLETED.equals(action) || Intent.ACTION_MY_PACKAGE_REPLACED.equals(action)) { MgNotify.restore(c); return; }

            int id = intent.getIntExtra(MgNotify.ID, -1);
            String[] p = id < 0 ? null : MgNotify.read(c, id);
            if (p == null) return;
            MgNotify.forget(c, id);
            if (id != MgNotify.TEST) {
                long morning = morning();
                boolean quiet = morning > 0, hello = id >= FIRST_HELLO;
                if (hello && (quiet || System.currentTimeMillis() - Long.parseLong(p[0]) > TOO_LATE)) return;      // 때를 놓친 안부는 보내지 않아요
                if (quiet) { MgNotify.put(c, id, morning, p[1], p[2]); return; }
            }
            MgNotify.show(c, id, p[1], p[2]);
        } catch (RuntimeException e) {
            android.util.Log.w("MindGarden", "notify", e);
        }
    }
}
