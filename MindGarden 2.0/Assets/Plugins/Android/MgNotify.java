package com.mindgarden2026.mg;

import android.Manifest;
import android.app.Activity;
import android.app.AlarmManager;
import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.content.pm.PackageManager;
import android.graphics.drawable.Icon;
import android.os.Build;
import android.provider.Settings;

import com.unity3d.player.UnityPlayer;

import java.util.Map;

// 정해 둔 시각에 휴대폰 알림을 띄워요. Unity 쪽은 Assets/Scripts/Notice/PhoneNotice.cs 예요.
// 정확한 시각 권한은 쓰지 않아서, 휴대폰이 배터리를 아끼는 동안에는 조금 늦을 수 있어요.
public final class MgNotify {
    private MgNotify() {}

    static final int TEST = 900;                    // 시험용 번호. 게임에 들어와도 거두지 않아요
    static final int MAIL = 2;                      // 친구의 인사와 선물 (MgPushService.java)
    static final String ID = "mg_id";
    private static final String STORE = "mg_notify", CHANNEL = "garden";

    // ---------- Unity가 불러요 ----------

    public static boolean needsPermission() {
        Activity a = UnityPlayer.currentActivity;
        return a != null && Build.VERSION.SDK_INT >= 33 && a.checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED;
    }

    public static boolean allowed() {
        Activity a = UnityPlayer.currentActivity;
        if (a == null) return false;
        NotificationManager m = a.getSystemService(NotificationManager.class);
        NotificationChannel c = m.getNotificationChannel(CHANNEL);
        return m.areNotificationsEnabled() && (c == null || c.getImportance() != NotificationManager.IMPORTANCE_NONE);
    }

    public static void schedule(int id, long at, String title, String text) {
        Activity a = UnityPlayer.currentActivity;
        if (a != null) put(a, id, at, title, text);
    }

    public static void test(int seconds, String title, String text) { schedule(TEST, System.currentTimeMillis() + seconds * 1000L, title, text); }

    public static void clear() {
        Activity a = UnityPlayer.currentActivity;
        if (a == null) return;
        NotificationManager m = a.getSystemService(NotificationManager.class);
        for (String key : store(a).getAll().keySet()) {
            int id = number(key);
            if (id < 0 || id == TEST) continue;
            alarms(a).cancel(alarm(a, id));
            forget(a, id);
        }
        m.cancelAll();
        MgPush.opened(a);
    }

    public static void openSettings() {
        final Activity a = UnityPlayer.currentActivity;
        if (a == null) return;
        a.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                Intent i = new Intent(Settings.ACTION_APP_NOTIFICATION_SETTINGS);
                i.putExtra(Settings.EXTRA_APP_PACKAGE, a.getPackageName());
                try { a.startActivity(i); }
                catch (RuntimeException e) { android.util.Log.w("MindGarden", "settings", e); }
            }
        });
    }

    // ---------- 맡겨 둔 것 ----------

    private static SharedPreferences store(Context c) { return c.getSharedPreferences(STORE, Context.MODE_PRIVATE); }
    private static AlarmManager alarms(Context c) { return c.getSystemService(AlarmManager.class); }

    private static int number(String key) {
        try { return Integer.parseInt(key); } catch (NumberFormatException e) { return -1; }
    }

    // 껐다 켠 뒤에도 되살릴 수 있게 적어 두고 알람을 맞춰요. 적는 모양: 시각 \n 제목 \n 글
    static void put(Context c, int id, long at, String title, String text) {
        store(c).edit().putString(String.valueOf(id), at + "\n" + title + "\n" + text).commit();
        alarms(c).setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, at, alarm(c, id));
    }

    static String[] read(Context c, int id) {
        String s = store(c).getString(String.valueOf(id), null);
        String[] p = s == null ? null : s.split("\n", 3);
        return p == null || p.length < 3 ? null : p;
    }

    static void forget(Context c, int id) { store(c).edit().remove(String.valueOf(id)).commit(); }

    static void restore(Context c) {
        long soon = System.currentTimeMillis() + 60000L;
        for (Map.Entry<String, ?> e : store(c).getAll().entrySet()) {
            int id = number(e.getKey());
            String[] p = id < 0 ? null : read(c, id);
            if (p != null) alarms(c).setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, Math.max(soon, Long.parseLong(p[0])), alarm(c, id));
        }
    }

    private static PendingIntent alarm(Context c, int id) {
        Intent i = new Intent(c, MgNotifyReceiver.class);
        i.putExtra(ID, id);
        return PendingIntent.getBroadcast(c, id, i, PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);
    }

    // ---------- 띄우기 ----------

    static void show(Context c, int id, String title, String text) {
        NotificationManager m = c.getSystemService(NotificationManager.class);
        NotificationChannel channel = new NotificationChannel(CHANNEL, "정원 소식", NotificationManager.IMPORTANCE_DEFAULT);
        channel.setDescription("식물이 다 자랐을 때, 몽이의 안부, 친구의 인사와 선물");
        channel.setShowBadge(false);        // 앱 아이콘에 빨간 점을 달지 않아요
        m.createNotificationChannel(channel);

        int small = c.getResources().getIdentifier("mg_notify", "drawable", c.getPackageName());
        int app = c.getApplicationInfo().icon;
        Notification.Builder b = new Notification.Builder(c, CHANNEL)
            .setSmallIcon(small != 0 ? small : app)
            .setColor(0xFF7DAE45)
            .setContentTitle(title)
            .setContentText(text)
            .setStyle(new Notification.BigTextStyle().bigText(text))
            .setAutoCancel(true);
        if (app != 0) b.setLargeIcon(Icon.createWithResource(c, app));
        Intent open = c.getPackageManager().getLaunchIntentForPackage(c.getPackageName());
        if (open != null) b.setContentIntent(PendingIntent.getActivity(c, 0, open, PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE));
        m.notify(id, b.build());
    }
}
