package com.bharatbus.modpicker;

import android.app.Activity;
import android.content.Intent;
import android.net.Uri;
import android.os.Bundle;

import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.io.OutputStream;
import java.lang.reflect.Method;

/**
 * Opens the system file picker (ACTION_OPEN_DOCUMENT: one-file, read-only access granted by the user, no storage
 * permission), copies the chosen document into the app-private Mods/Incoming folder with a hard size limit, and
 * reports back to Unity: "ok:<path>", "cancel" or "error:<message>". The file is only copied, never opened or run here;
 * the C# importer validates it.
 */
public class ModPickerActivity extends Activity {
    static final String EXTRA_DEST = "dest", EXTRA_OBJ = "obj", EXTRA_METHOD = "method";
    static final long MAX_BYTES = 100L * 1024 * 1024;   // matches ModPackage.MaxPackageBytes
    private static final int REQ = 7311;
    private String dest, obj, method;

    @Override protected void onCreate(Bundle b) {
        super.onCreate(b);
        dest = getIntent().getStringExtra(EXTRA_DEST);
        obj = getIntent().getStringExtra(EXTRA_OBJ);
        method = getIntent().getStringExtra(EXTRA_METHOD);
        if (b != null) return;   // recreated: the picker result will still arrive
        Intent i = new Intent(Intent.ACTION_OPEN_DOCUMENT);
        i.addCategory(Intent.CATEGORY_OPENABLE);
        i.setType("*/*");   // .vehiclemod has no registered MIME type
        try { startActivityForResult(i, REQ); }
        catch (Exception e) { send("error:no file picker on this device"); finish(); }
    }

    @Override protected void onActivityResult(int req, int res, Intent data) {
        super.onActivityResult(req, res, data);
        if (req != REQ) return;
        if (res != RESULT_OK || data == null || data.getData() == null) { send("cancel"); finish(); return; }
        Uri uri = data.getData();
        File out = new File(dest);
        try {
            File dir = out.getParentFile();
            File root = getExternalFilesDir(null);
            if (dir == null || root == null || !out.getCanonicalPath().startsWith(root.getCanonicalPath())) throw new SecurityException("bad destination");
            dir.mkdirs();
            long total = 0;
            try (InputStream in = getContentResolver().openInputStream(uri); OutputStream os = new FileOutputStream(out)) {
                if (in == null) throw new java.io.IOException("cannot open the file");
                byte[] buf = new byte[65536]; int n;
                while ((n = in.read(buf)) > 0) {
                    total += n;
                    if (total > MAX_BYTES) throw new java.io.IOException("file is larger than 100 MB");
                    os.write(buf, 0, n);
                }
            }
            send("ok:" + out.getAbsolutePath());
        } catch (Exception e) {
            out.delete();
            send("error:" + e.getMessage());
        }
        finish();
    }

    private void send(String msg) {
        try {   // com.unity3d.player.UnityPlayer.UnitySendMessage, looked up at runtime (no compile-time dependency)
            Class<?> c = Class.forName("com.unity3d.player.UnityPlayer");
            Method m = c.getMethod("UnitySendMessage", String.class, String.class, String.class);
            m.invoke(null, obj, method, msg);
        } catch (Exception ignored) { }
    }
}
