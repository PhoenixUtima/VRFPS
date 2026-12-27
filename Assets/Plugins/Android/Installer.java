package com.phoenixutima.vrfps.install;

import android.app.Activity;
import android.app.PendingIntent;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.pm.PackageInstaller;
import android.net.Uri;
import android.os.Build;
import android.provider.Settings;

import java.io.File;
import java.io.FileInputStream;
import java.io.InputStream;
import java.io.OutputStream;

/** Mise à jour du jeu par lui-même : donne la nouvelle appli à Android et retient sa réponse (Runtime/Session/Updater.cs). */
public final class Installer extends BroadcastReceiver {
    private static volatile String s_answer;
    private static volatile boolean s_asked; // Android a montré sa fenêtre au joueur

    public static boolean allowed(Context c) {
        return Build.VERSION.SDK_INT < 26 || c.getPackageManager().canRequestPackageInstalls();
    }

    public static void ask(Activity a) {
        if (Build.VERSION.SDK_INT >= 26)
            a.startActivity(new Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES, Uri.parse("package:" + a.getPackageName())));
    }

    /** null : pas encore ; « arrêt: » et sa raison : arrêté, sans doute par le joueur ; « muet: » : arrêté sans rien lui demander (Xiaomi) ; sinon le refus d'Android. */
    public static String answer() {
        return s_answer;
    }

    public static void install(Context c, String path) throws Exception {
        s_answer = null;
        s_asked = false;
        File file = new File(path);
        PackageInstaller installer = c.getPackageManager().getPackageInstaller();
        PackageInstaller.SessionParams p = new PackageInstaller.SessionParams(PackageInstaller.SessionParams.MODE_FULL_INSTALL);
        p.setAppPackageName(c.getPackageName()); // elle-même, et rien d'autre
        p.setSize(file.length());
        if (Build.VERSION.SDK_INT >= 31) p.setRequireUserAction(PackageInstaller.SessionParams.USER_ACTION_NOT_REQUIRED);
        int id = installer.createSession(p);
        try (PackageInstaller.Session s = installer.openSession(id)) {
            try (InputStream in = new FileInputStream(file); OutputStream out = s.openWrite("jeu", 0, file.length())) {
                byte[] b = new byte[1 << 17];
                for (int n; (n = in.read(b)) > 0; ) out.write(b, 0, n);
                s.fsync(out);
            }
            Intent back = new Intent(c, Installer.class);
            int flags = PendingIntent.FLAG_UPDATE_CURRENT | (Build.VERSION.SDK_INT >= 31 ? PendingIntent.FLAG_MUTABLE : 0);
            s.commit(PendingIntent.getBroadcast(c, id, back, flags).getIntentSender());
        } catch (Exception e) {
            installer.abandonSession(id);
            throw e;
        }
    }

    @Override
    public void onReceive(Context c, Intent i) {
        int status = i.getIntExtra(PackageInstaller.EXTRA_STATUS, PackageInstaller.STATUS_FAILURE);
        if (status == PackageInstaller.STATUS_PENDING_USER_ACTION) {
            Intent confirm = i.getParcelableExtra(Intent.EXTRA_INTENT);
            s_asked = confirm != null;
            if (confirm != null) c.startActivity(confirm.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK));
        } else if (status == PackageInstaller.STATUS_FAILURE_ABORTED) {
            String why = i.getStringExtra(PackageInstaller.EXTRA_STATUS_MESSAGE);
            s_answer = (s_asked ? "arrêt:" : "muet:") + (why == null ? "" : why);
        }
        else if (status != PackageInstaller.STATUS_SUCCESS)
            s_answer = "Android a refusé la mise à jour (" + status + "). " + i.getStringExtra(PackageInstaller.EXTRA_STATUS_MESSAGE);
    }
}
