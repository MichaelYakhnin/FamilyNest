package com.familynest.location

import android.location.Location

/**
 * Decides, per fix, how hard to look for location and which fixes JS needs.
 *
 * GPS is the main battery cost, so it runs only while the device moves. After
 * [STILL_AFTER_MS] within [MOVE_RADIUS_M] of one spot the service drops to
 * network (Wi-Fi/cell) fixes; a fix clearly away from that spot turns GPS back
 * on. On low battery (and not charging) GPS stays off and the heartbeat slows.
 *
 * Waking JS costs a wake lock and possibly a React start, so only fixes the
 * upload rule could accept are delivered: moved more than 50 m (and more than
 * the fix's own error, so network jitter is ignored) or the heartbeat is due.
 */
internal class MotionPolicy {
  var moving = true
    private set
  var lowBattery = false
    private set

  /** GPS only while moving and the battery allows it. */
  val useGps: Boolean
    get() = moving && !lowBattery

  private var anchor: Location? = null
  private var lastMovedAt = 0L
  private var lastDelivered: Location? = null

  /** Records the fix; returns true when the location request should change. */
  fun update(fix: Location): Boolean {
    val before = useGps to moving
    val spot = anchor
    if (spot == null || fix.distanceTo(spot) > maxOf(MOVE_RADIUS_M, fix.accuracy)) {
      anchor = fix
      lastMovedAt = fix.time
      moving = true
    } else if (fix.time - lastMovedAt >= STILL_AFTER_MS) {
      moving = false
    }
    return (useGps to moving) != before
  }

  /** Returns true when the location request should change. */
  fun setBattery(percent: Int, charging: Boolean): Boolean {
    val low = !charging && percent in 0 until LOW_BATTERY_PERCENT
    val changed = low != lowBattery
    lowBattery = low
    return changed
  }

  /** Whether JS should see this fix; if so it becomes the last delivered one. */
  fun shouldDeliver(fix: Location): Boolean {
    val last = lastDelivered
    val heartbeat = if (lowBattery) LOW_BATTERY_HEARTBEAT_MS else HEARTBEAT_MS
    val deliver =
      last == null ||
        fix.time - last.time >= heartbeat - HEARTBEAT_TOLERANCE_MS ||
        fix.distanceTo(last) > maxOf(UPLOAD_DISTANCE_M, fix.accuracy)
    if (deliver) lastDelivered = fix
    return deliver
  }

  companion object {
    const val UPLOAD_DISTANCE_M = 50f
    const val HEARTBEAT_MS = 5 * 60_000L
    const val LOW_BATTERY_HEARTBEAT_MS = 15 * 60_000L
    /** Fixes arrive with some jitter; JS allows the same slack. */
    const val HEARTBEAT_TOLERANCE_MS = 15_000L
    const val MOVE_RADIUS_M = 75f
    const val STILL_AFTER_MS = 4 * 60_000L
    const val LOW_BATTERY_PERCENT = 20
  }
}
