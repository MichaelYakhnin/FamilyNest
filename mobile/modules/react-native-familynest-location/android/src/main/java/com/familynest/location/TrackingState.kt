package com.familynest.location

import android.Manifest
import android.content.Context
import android.content.pm.PackageManager
import androidx.core.content.ContextCompat
import androidx.core.content.edit

/** Whether tracking should run; persisted so it survives app restarts and reboots. */
internal object TrackingState {
  private const val PREFS = "familynest_location"
  private const val KEY_ENABLED = "enabled"
  private const val KEY_TITLE = "notification_title"
  private const val KEY_TEXT = "notification_text"

  fun isEnabled(context: Context): Boolean =
    context.getSharedPreferences(PREFS, Context.MODE_PRIVATE).getBoolean(KEY_ENABLED, false)

  fun setEnabled(context: Context, enabled: Boolean) {
    context.getSharedPreferences(PREFS, Context.MODE_PRIVATE).edit { putBoolean(KEY_ENABLED, enabled) }
  }

  /** The persistent notification's text, in the app's UI language. */
  fun notificationText(context: Context): Pair<String, String> {
    val prefs = context.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
    return Pair(
      prefs.getString(KEY_TITLE, null) ?: "FamilyNest",
      prefs.getString(KEY_TEXT, null) ?: "Sharing your location with your family",
    )
  }

  fun setNotificationText(context: Context, title: String, text: String) {
    context.getSharedPreferences(PREFS, Context.MODE_PRIVATE).edit {
      putString(KEY_TITLE, title)
      putString(KEY_TEXT, text)
    }
  }

  fun hasLocationPermission(context: Context): Boolean =
    listOf(Manifest.permission.ACCESS_FINE_LOCATION, Manifest.permission.ACCESS_COARSE_LOCATION).any {
      ContextCompat.checkSelfPermission(context, it) == PackageManager.PERMISSION_GRANTED
    }
}
