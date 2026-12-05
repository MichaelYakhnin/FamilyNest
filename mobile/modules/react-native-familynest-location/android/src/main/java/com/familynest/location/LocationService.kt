package com.familynest.location

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Context
import android.content.Intent
import android.content.pm.ServiceInfo
import android.location.Location
import android.os.BatteryManager
import android.os.Build
import android.os.IBinder
import android.os.Looper
import android.util.Log
import androidx.core.app.NotificationCompat
import androidx.core.app.ServiceCompat
import androidx.core.content.ContextCompat
import com.facebook.react.HeadlessJsTaskService
import com.google.android.gms.location.FusedLocationProviderClient
import com.google.android.gms.location.LocationCallback
import com.google.android.gms.location.LocationRequest
import com.google.android.gms.location.LocationResult
import com.google.android.gms.location.LocationServices
import com.google.android.gms.location.Priority

/**
 * Foreground service that receives fused location updates and hands each one
 * to the JS headless task, which decides whether to upload it (moved > 50 m or
 * 5 minutes passed). A fix every minute keeps the 5-minute rule working while
 * the device is stationary.
 */
class LocationService : Service() {
  private lateinit var client: FusedLocationProviderClient
  private var requesting = false

  private val callback =
    object : LocationCallback() {
      override fun onLocationResult(result: LocationResult) {
        result.lastLocation?.let(::deliver)
      }
    }

  override fun onCreate() {
    super.onCreate()
    client = LocationServices.getFusedLocationProviderClient(this)
  }

  override fun onBind(intent: Intent?): IBinder? = null

  override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
    if (!TrackingState.isEnabled(this) || !TrackingState.hasLocationPermission(this)) {
      stopSelf()
      return START_NOT_STICKY
    }
    try {
      ServiceCompat.startForeground(
        this,
        NOTIFICATION_ID,
        buildNotification(),
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
          ServiceInfo.FOREGROUND_SERVICE_TYPE_LOCATION
        } else {
          0
        },
      )
      requestUpdates()
    } catch (e: Exception) {
      // E.g. started from the background without "Allow all the time".
      Log.w(TAG, "Cannot start location tracking", e)
      stopSelf()
      return START_NOT_STICKY
    }
    return START_STICKY
  }

  override fun onDestroy() {
    client.removeLocationUpdates(callback)
    requesting = false
    super.onDestroy()
  }

  @Suppress("MissingPermission") // Checked in onStartCommand.
  private fun requestUpdates() {
    if (requesting) return
    val request =
      LocationRequest.Builder(Priority.PRIORITY_HIGH_ACCURACY, INTERVAL_MS)
        .setMinUpdateIntervalMillis(MIN_INTERVAL_MS)
        .build()
    client.requestLocationUpdates(request, callback, Looper.getMainLooper())
    requesting = true
  }

  private fun deliver(location: Location) {
    val intent =
      Intent(this, LocationHeadlessTaskService::class.java)
        .putExtra("latitude", location.latitude)
        .putExtra("longitude", location.longitude)
        .putExtra("accuracy", location.accuracy.toDouble())
        .putExtra("timestamp", location.time.toDouble())
        .putExtra("battery", batteryLevel())
    try {
      HeadlessJsTaskService.acquireWakeLockNow(this)
      startService(intent)
    } catch (e: Exception) {
      Log.w(TAG, "Cannot deliver location to JS", e)
    }
  }

  private fun batteryLevel(): Double {
    val manager = getSystemService(Context.BATTERY_SERVICE) as BatteryManager
    val percent = manager.getIntProperty(BatteryManager.BATTERY_PROPERTY_CAPACITY)
    return if (percent in 0..100) percent / 100.0 else -1.0
  }

  private fun buildNotification(): Notification {
    if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
      val channel =
        NotificationChannel(CHANNEL_ID, "Location sharing", NotificationManager.IMPORTANCE_LOW)
      getSystemService(NotificationManager::class.java).createNotificationChannel(channel)
    }
    val launch =
      packageManager.getLaunchIntentForPackage(packageName)?.let {
        PendingIntent.getActivity(this, 0, it, PendingIntent.FLAG_IMMUTABLE)
      }
    val (title, text) = TrackingState.notificationText(this)
    return NotificationCompat.Builder(this, CHANNEL_ID)
      .setContentTitle(title)
      .setContentText(text)
      .setSmallIcon(applicationInfo.icon)
      .setOngoing(true)
      .setContentIntent(launch)
      .setPriority(NotificationCompat.PRIORITY_LOW)
      .build()
  }

  companion object {
    private const val TAG = "FamilyNestLocation"
    private const val CHANNEL_ID = "location_sharing"
    private const val NOTIFICATION_ID = 4711
    private const val INTERVAL_MS = 60_000L
    private const val MIN_INTERVAL_MS = 30_000L

    fun start(context: Context) {
      ContextCompat.startForegroundService(context, Intent(context, LocationService::class.java))
    }

    fun stop(context: Context) {
      context.stopService(Intent(context, LocationService::class.java))
    }
  }
}
