import type { CodegenTypes, TurboModule } from 'react-native';
import { TurboModuleRegistry } from 'react-native';

export type NativeLocation = {
  latitude: number;
  longitude: number;
  /** Horizontal accuracy in meters. */
  accuracy: number;
  /** Milliseconds since the epoch. */
  timestamp: number;
  /** Battery level 0..1, or -1 when unknown. */
  battery: number;
};

export interface Spec extends TurboModule {
  /**
   * Starts tracking; it keeps running after the app is closed and restarts
   * after a reboot. iOS asks for "Always" access here; Android expects the
   * location permissions to be granted already. Android shows the title and
   * text in its persistent notification; calling start again updates them.
   */
  start(notificationTitle: string, notificationText: string): Promise<void>;
  stop(): Promise<void>;
  isEnabled(): Promise<boolean>;
  /** iOS only. Android delivers locations to the headless task instead. */
  readonly onLocation: CodegenTypes.EventEmitter<NativeLocation>;
}

export default TurboModuleRegistry.get<Spec>('FamilyNestLocation');
