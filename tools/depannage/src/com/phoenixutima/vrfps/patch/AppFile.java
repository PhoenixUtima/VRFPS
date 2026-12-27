package com.phoenixutima.vrfps.patch;

import android.content.*;
import android.database.*;
import android.net.Uri;
import android.os.ParcelFileDescriptor;
import android.provider.OpenableColumns;
import java.io.*;

/** Montre l'appli prête à l'installateur du téléphone, et rien d'autre. */
public final class AppFile extends ContentProvider {
    static File file(Context c) { return new File(c.getCacheDir(), "VRFPS.apk"); }
    @Override public boolean onCreate() { return true; }
    @Override public String getType(Uri u) { return "application/vnd.android.package-archive"; }
    @Override public ParcelFileDescriptor openFile(Uri u, String mode) throws FileNotFoundException { return ParcelFileDescriptor.open(file(getContext()), ParcelFileDescriptor.MODE_READ_ONLY); }
    @Override public Cursor query(Uri u, String[] p, String s, String[] a, String o) {
        String[] want = p == null ? new String[] { OpenableColumns.DISPLAY_NAME, OpenableColumns.SIZE } : p;
        MatrixCursor c = new MatrixCursor(want); Object[] row = new Object[want.length];
        for (int i = 0; i < want.length; i++) row[i] = OpenableColumns.DISPLAY_NAME.equals(want[i]) ? "VRFPS.apk" : OpenableColumns.SIZE.equals(want[i]) ? (Object) file(getContext()).length() : null;
        c.addRow(row); return c;
    }
    @Override public Uri insert(Uri u, ContentValues v) { return null; }
    @Override public int delete(Uri u, String s, String[] a) { return 0; }
    @Override public int update(Uri u, ContentValues v, String s, String[] a) { return 0; }
}
