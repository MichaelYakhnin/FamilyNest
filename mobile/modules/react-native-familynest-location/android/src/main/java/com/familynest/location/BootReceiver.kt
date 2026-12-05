package com.familynest.location

import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.util.Log

/** Restarts tracking after a reboot or an app update if it was running. */
class BootReceiver : BroadcastReceiver() {
  override fun onReceive(context: Context, intent: Intent) {
    if (intent.action !in ACTIONS || !TrackingState.isEnabled(context)) return
    try {
      LocationService.start(context)
    } catch (e: Exception) {
      Log.w("FamilyNestLocation", "Cannot restart tracking", e)
    }
  }

  private companion object {
    val ACTIONS = setOf(Intent.ACTION_BOOT_COMPLETED, Intent.ACTION_MY_PACKAGE_REPLACED)
  }
}
