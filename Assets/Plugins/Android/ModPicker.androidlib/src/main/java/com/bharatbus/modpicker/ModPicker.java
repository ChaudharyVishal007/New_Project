package com.bharatbus.modpicker;

import android.app.Activity;
import android.content.Intent;

/** Entry point called from C# (GarageMenu.PickFile). */
public final class ModPicker {
    private ModPicker() {}

    public static void pick(Activity activity, String destPath, String callbackObject, String callbackMethod) {
        Intent i = new Intent(activity, ModPickerActivity.class);
        i.putExtra(ModPickerActivity.EXTRA_DEST, destPath);
        i.putExtra(ModPickerActivity.EXTRA_OBJ, callbackObject);
        i.putExtra(ModPickerActivity.EXTRA_METHOD, callbackMethod);
        activity.startActivity(i);
    }
}
