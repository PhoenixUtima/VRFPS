package com.phoenixutima.vrfps.patch;

import android.app.Activity;
import android.content.Intent;
import android.content.pm.PackageInfo;
import android.content.pm.PackageManager;
import android.graphics.Color;
import android.net.Uri;
import android.os.*;
import android.provider.Settings;
import android.view.*;
import android.widget.*;
import java.io.File;
import org.json.*;

/** Un texte, un bouton : refait la dernière version du jeu à partir de celle du téléphone, puis l'ouvre avec l'installateur habituel. */
public final class Screen extends Activity {
    static final String GAME = "com.phoenixutima.vrfps", LATEST = "https://api.github.com/repos/PhoenixUtima/VRFPS/releases/latest";
    TextView text; Button button; ProgressBar bar;
    boolean ready, busy; String latest;

    @Override protected void onCreate(Bundle b) {
        super.onCreate(b);
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        int m = (int) (24 * getResources().getDisplayMetrics().density);
        LinearLayout l = new LinearLayout(this); l.setOrientation(LinearLayout.VERTICAL); l.setGravity(Gravity.CENTER); l.setPadding(m, m, m, m); l.setBackgroundColor(Color.rgb(18, 20, 18));
        text = new TextView(this); text.setTextSize(18); text.setTextColor(Color.rgb(215, 220, 205)); text.setGravity(Gravity.CENTER);
        bar = new ProgressBar(this, null, android.R.attr.progressBarStyleHorizontal); bar.setMax(100); bar.setVisibility(View.INVISIBLE);
        button = new Button(this); button.setTextSize(18); button.setOnClickListener(new View.OnClickListener() { public void onClick(View v) { press(); } });
        l.addView(text); LinearLayout.LayoutParams p = new LinearLayout.LayoutParams(-1, -2); p.setMargins(0, m, 0, m); l.addView(bar, p); l.addView(button);
        setContentView(l);
        String v = version();
        text.setText(v == null ? "VRFPS n'est pas installé : tout le jeu sera téléchargé." : "VRFPS " + v + " installé.\nSeul ce qui a changé sera téléchargé. Ferme le jeu avant.");
        button.setText("Mettre à jour");
    }

    /** De retour de l'installateur : dit si c'est fait. */
    @Override protected void onResume() {
        super.onResume();
        if (busy || latest == null) return;
        if (latest.equals(version())) { ready = false; AppFile.file(this).delete(); text.setText("C'est fait : VRFPS " + latest + " est installé.\nTu peux désinstaller cette petite appli."); button.setText("Ouvrir le jeu"); }
    }

    PackageInfo game() { try { return getPackageManager().getPackageInfo(GAME, 0); } catch (PackageManager.NameNotFoundException e) { return null; } }
    String version() { PackageInfo i = game(); return i == null ? null : i.versionName; }

    void press() {
        if (busy) return;
        if (latest != null && latest.equals(version())) { Intent i = getPackageManager().getLaunchIntentForPackage(GAME); if (i != null) startActivity(i); return; }
        if (ready) { install(); return; }
        busy = true; button.setEnabled(false); bar.setVisibility(View.VISIBLE); text.setText("Recherche de la dernière version…");
        new Thread(new Runnable() { public void run() {
            String wrong = null; long mo = 0;
            try {
                JSONObject r = new JSONObject(new String(Patch.get(LATEST, 0, -1), "UTF-8"));
                String v = r.getString("tag_name").replaceFirst("^v", ""), app = null, list = null; JSONArray a = r.getJSONArray("assets");
                for (int i = 0; i < a.length(); i++) {
                    String n = a.getJSONObject(i).getString("name"), u = a.getJSONObject(i).getString("browser_download_url");
                    if (n.endsWith(".apk")) app = u; else if (n.endsWith(".apk.blocs")) list = u;
                }
                if (app == null || list == null) throw new java.io.IOException("version en ligne incomplète");
                latest = v;
                if (!v.equals(version())) {
                    PackageInfo g = game(); Patch p = new Patch();
                    p.run(g == null ? null : new File(g.applicationInfo.sourceDir), Patch.get(list, 0, -1), app, AppFile.file(Screen.this), new Patch.Say() { public void step(final String s, final int n) {
                        runOnUiThread(new Runnable() { public void run() { text.setText(s + "\n" + n + " %"); bar.setProgress(n); } });
                    } });
                }
            } catch (Exception e) { wrong = e.getClass().getSimpleName() + " : " + e.getMessage(); }
            final String bad = wrong;
            runOnUiThread(new Runnable() { public void run() {
                busy = false; button.setEnabled(true); bar.setVisibility(View.INVISIBLE);
                if (bad != null) { text.setText("Ça n'a pas marché. Rien n'a été changé.\n" + bad); button.setText("Réessayer"); return; }
                if (latest.equals(version())) { onResume(); return; }
                ready = true; text.setText("La " + latest + " est prête.\nTouche « Installer », puis accepte les questions d'Android."); button.setText("Installer"); install();
            } });
        } }).start();
    }

    void install() {
        if (Build.VERSION.SDK_INT >= 26 && !getPackageManager().canRequestPackageInstalls()) {
            text.setText("Android demande une autorisation : active « Autoriser cette source », reviens ici, puis touche « Installer ».");
            startActivity(new Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES, Uri.parse("package:" + getPackageName()))); return;
        }
        try {
            startActivity(new Intent(Intent.ACTION_VIEW).setDataAndType(Uri.parse("content://" + getPackageName() + ".file/VRFPS.apk"), "application/vnd.android.package-archive").addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION));
        } catch (Exception e) { text.setText("L'installateur du téléphone ne s'ouvre pas : " + e.getMessage()); }
    }
}
