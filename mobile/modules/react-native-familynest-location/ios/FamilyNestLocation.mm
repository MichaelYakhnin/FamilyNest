#import "FamilyNestLocation.h"

#import <CoreLocation/CoreLocation.h>
#import <UIKit/UIKit.h>

static NSString *const kEnabledKey = @"FamilyNestLocationEnabled";
/** Report a location when the device moved this far... */
static const CLLocationDistance kMinDistanceMeters = 50;
/** ...or this much time passed, so JS can apply the 5-minute upload rule. */
static const NSTimeInterval kMinIntervalSeconds = 60;

@interface FamilyNestLocation () <CLLocationManagerDelegate>
@end

/**
 * Tracks location with Core Location using the "location" background mode.
 * Significant-change monitoring relaunches the app in the background after it
 * was terminated; JS then receives locations again through onLocation.
 */
@implementation FamilyNestLocation {
  CLLocationManager *_manager;
  CLLocation *_lastDelivered;
}

RCT_EXPORT_MODULE(FamilyNestLocation)

+ (BOOL)requiresMainQueueSetup
{
  return YES;
}

- (dispatch_queue_t)methodQueue
{
  // CLLocationManager must be used from a thread with a run loop.
  return dispatch_get_main_queue();
}

- (instancetype)init
{
  if (self = [super init]) {
    _manager = [CLLocationManager new];
    _manager.delegate = self;
    _manager.desiredAccuracy = kCLLocationAccuracyNearestTenMeters;
    _manager.distanceFilter = kCLDistanceFilterNone;
    _manager.pausesLocationUpdatesAutomatically = NO;
    UIDevice.currentDevice.batteryMonitoringEnabled = YES;
    if ([NSUserDefaults.standardUserDefaults boolForKey:kEnabledKey]) {
      [self beginUpdates];
    }
  }
  return self;
}

- (void)beginUpdates
{
  _manager.allowsBackgroundLocationUpdates = YES;
  _manager.showsBackgroundLocationIndicator = YES;
  [_manager startUpdatingLocation];
  [_manager startMonitoringSignificantLocationChanges];
}

- (void)endUpdates
{
  [_manager stopUpdatingLocation];
  [_manager stopMonitoringSignificantLocationChanges];
  _lastDelivered = nil;
}

- (void)start:(NSString *)notificationTitle
    notificationText:(NSString *)notificationText
             resolve:(RCTPromiseResolveBlock)resolve
              reject:(RCTPromiseRejectBlock)reject
{
  // iOS shows its own location indicator; the notification text is Android only.
  CLAuthorizationStatus status = _manager.authorizationStatus;
  if (status == kCLAuthorizationStatusDenied || status == kCLAuthorizationStatusRestricted) {
    reject(@"E_PERMISSION", @"Location permission is not granted.", nil);
    return;
  }
  [NSUserDefaults.standardUserDefaults setBool:YES forKey:kEnabledKey];
  if (status != kCLAuthorizationStatusAuthorizedAlways) {
    // First asks for "While Using"; iOS offers "Always" later on its own.
    [_manager requestAlwaysAuthorization];
  }
  [self beginUpdates];
  resolve(nil);
}

- (void)stop:(RCTPromiseResolveBlock)resolve reject:(RCTPromiseRejectBlock)reject
{
  [NSUserDefaults.standardUserDefaults setBool:NO forKey:kEnabledKey];
  [self endUpdates];
  resolve(nil);
}

- (void)isEnabled:(RCTPromiseResolveBlock)resolve reject:(RCTPromiseRejectBlock)reject
{
  resolve(@([NSUserDefaults.standardUserDefaults boolForKey:kEnabledKey]));
}

- (void)locationManager:(CLLocationManager *)manager didUpdateLocations:(NSArray<CLLocation *> *)locations
{
  CLLocation *location = locations.lastObject;
  if (location == nil || location.horizontalAccuracy < 0) {
    return;
  }
  if (_lastDelivered != nil && [location distanceFromLocation:_lastDelivered] < kMinDistanceMeters &&
      [location.timestamp timeIntervalSinceDate:_lastDelivered.timestamp] < kMinIntervalSeconds) {
    return;
  }
  _lastDelivered = location;
  [self emitOnLocation:@{
    @"latitude" : @(location.coordinate.latitude),
    @"longitude" : @(location.coordinate.longitude),
    @"accuracy" : @(location.horizontalAccuracy),
    @"timestamp" : @(location.timestamp.timeIntervalSince1970 * 1000),
    @"battery" : @(UIDevice.currentDevice.batteryLevel), // -1 when unknown
  }];
}

- (void)locationManager:(CLLocationManager *)manager didFailWithError:(NSError *)error
{
  // Temporary failures (no fix yet); Core Location keeps trying.
}

- (std::shared_ptr<facebook::react::TurboModule>)getTurboModule:
    (const facebook::react::ObjCTurboModule::InitParams &)params
{
  return std::make_shared<facebook::react::NativeFamilyNestLocationSpecJSI>(params);
}

@end
