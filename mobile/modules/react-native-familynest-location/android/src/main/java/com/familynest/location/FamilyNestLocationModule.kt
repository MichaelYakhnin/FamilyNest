package com.familynest.location

import com.facebook.react.bridge.Promise
import com.facebook.react.bridge.ReactApplicationContext
import com.facebook.react.module.annotations.ReactModule

@ReactModule(name = NativeFamilyNestLocationSpec.NAME)
class FamilyNestLocationModule(private val context: ReactApplicationContext) :
  NativeFamilyNestLocationSpec(context) {

  override fun start(notificationTitle: String, notificationText: String, promise: Promise) {
    if (!TrackingState.hasLocationPermission(context)) {
      promise.reject("E_PERMISSION", "Location permission is not granted.")
      return
    }
    TrackingState.setEnabled(context, true)
    TrackingState.setNotificationText(context, notificationTitle, notificationText)
    try {
      LocationService.start(context)
      promise.resolve(null)
    } catch (e: Exception) {
      promise.reject("E_START", e.message, e)
    }
  }

  override fun stop(promise: Promise) {
    TrackingState.setEnabled(context, false)
    LocationService.stop(context)
    promise.resolve(null)
  }

  override fun isEnabled(promise: Promise) {
    promise.resolve(TrackingState.isEnabled(context))
  }
}
