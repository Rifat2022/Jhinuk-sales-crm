import { Injectable, signal } from '@angular/core';
import { Capacitor } from '@capacitor/core';
import { Device } from '@capacitor/device';
import { Preferences } from '@capacitor/preferences';
import { environment } from '../../../environments/environment';

export type ClientPlatform = 'web' | 'android' | 'ios';

const DEVICE_ID_KEY = 'jhinuk_device_id';

/**
 * Identifies this installation for the "signed-in devices" list: a random id kept in local storage, the platform and,
 * in the native app, the phone's make and model. Sent with every API call as X-Device-* headers.
 */
@Injectable({ providedIn: 'root' })
export class DeviceService {
  readonly platform = Capacitor.getPlatform() as ClientPlatform;
  readonly isNative = Capacitor.isNativePlatform();
  /** Absolute API origin inside the native app; empty on the web (same origin). */
  readonly apiOrigin = this.isNative ? environment.nativeApiBaseUrl.replace(/\/$/, '') : environment.apiBaseUrl;

  readonly deviceId = signal<string>('');
  readonly deviceName = signal<string | null>(null);

  async init(): Promise<void> {
    let id = (await Preferences.get({ key: DEVICE_ID_KEY })).value;
    if (!id) {
      id = crypto.randomUUID();
      await Preferences.set({ key: DEVICE_ID_KEY, value: id });
    }
    this.deviceId.set(id);
    if (this.isNative) {
      try {
        const info = await Device.getInfo();
        this.deviceName.set(`${info.manufacturer} ${info.model}`.trim());
      } catch {
        /* device info unavailable */
      }
    }
  }

  headers(): Record<string, string> {
    const h: Record<string, string> = { 'X-Client-Platform': this.platform, 'X-Device-Id': this.deviceId() };
    const name = this.deviceName();
    if (name) h['X-Device-Name'] = name;
    return h;
  }
}
