package com.phoenixutima.vrfps.install;

import android.content.ContentProvider;
import android.content.ContentValues;
import android.content.Context;
import android.content.Intent;
import android.database.Cursor;
import android.database.MatrixCursor;
import android.net.Uri;
import android.os.ParcelFileDescriptor;
import android.provider.OpenableColumns;

import java.io.File;
import java.io.FileNotFoundException;

/** Prête la nouvelle appli, et rien d'autre, à l'installateur habituel du téléphone : pour ceux qui refusent l'installation faite par le jeu. */
public final class AppFile extends ContentProvider {
    private static final String KEPT = "vrfps.maj", PATH = "appli", TYPE = "application/vnd.android.package-archive";

    /** Ouvre l'installateur du téléphone sur ce fichier. */
    public static void open(Context c, String path) {
        // Gardé hors de la mémoire : Android peut fermer le jeu pendant l'installation.
        c.getSharedPreferences(KEPT, Context.MODE_PRIVATE).edit().putString(PATH, path).commit();
        Uri uri = Uri.parse("content://" + c.getPackageName() + ".maj/VRFPS.apk");
        c.startActivity(new Intent(Intent.ACTION_VIEW).setDataAndType(uri, TYPE).addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION | Intent.FLAG_ACTIVITY_NEW_TASK));
    }

    private File file() {
        String path = getContext().getSharedPreferences(KEPT, Context.MODE_PRIVATE).getString(PATH, null);
        return path == null ? null : new File(path);
    }

    @Override public boolean onCreate() { return true; }

    @Override public String getType(Uri uri) { return TYPE; }

    @Override public ParcelFileDescriptor openFile(Uri uri, String mode) throws FileNotFoundException {
        File f = file();
        if (f == null || !"r".equals(mode)) throw new FileNotFoundException();
        return ParcelFileDescriptor.open(f, ParcelFileDescriptor.MODE_READ_ONLY);
    }

    @Override public Cursor query(Uri uri, String[] columns, String where, String[] args, String order) {
        File f = file();
        if (columns == null) columns = new String[] { OpenableColumns.DISPLAY_NAME, OpenableColumns.SIZE };
        MatrixCursor all = new MatrixCursor(columns, 1);
        Object[] row = new Object[columns.length];
        for (int i = 0; i < columns.length; i++)
            row[i] = OpenableColumns.DISPLAY_NAME.equals(columns[i]) ? "VRFPS.apk" : OpenableColumns.SIZE.equals(columns[i]) && f != null ? f.length() : null;
        all.addRow(row);
        return all;
    }

    @Override public Uri insert(Uri uri, ContentValues v) { throw new UnsupportedOperationException(); }
    @Override public int delete(Uri uri, String where, String[] args) { throw new UnsupportedOperationException(); }
    @Override public int update(Uri uri, ContentValues v, String where, String[] args) { throw new UnsupportedOperationException(); }
}
