package com.familynest.location

import android.content.Intent
import com.facebook.react.HeadlessJsTaskService
import com.facebook.react.bridge.Arguments
import com.facebook.react.jstasks.HeadlessJsTaskConfig

/** Runs the JS "FamilyNestLocation" task for one location, starting React if needed. */
class LocationHeadlessTaskService : HeadlessJsTaskService() {
  override fun getTaskConfig(intent: Intent?): HeadlessJsTaskConfig? {
    val extras = intent?.extras ?: return null
    return HeadlessJsTaskConfig(
      TASK_NAME,
      Arguments.fromBundle(extras),
      TIMEOUT_MS,
      true, // Also runs while the app is open: one path for every location.
    )
  }

  private companion object {
    const val TASK_NAME = "FamilyNestLocation"
    const val TIMEOUT_MS = 60_000L
  }
}
