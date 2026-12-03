import { Injectable, inject } from '@angular/core';
import { Preferences } from '@capacitor/preferences';
import { DeviceService } from '../platform/device.service';

const HINT_KEY = 'jhinuk_session';
const REFRESH_KEY = 'jhinuk_rt';

/**
 * Web: the refresh token is an httpOnly cookie the app never sees; only a "has session" hint is stored.
 * Native app: the refresh token itself is kept in Capacitor Preferences (app-private storage).
 */
@Injectable({ providedIn: 'root' })
export class TokenStorage {
  private readonly device = inject(DeviceService);

  async hasSession(): Promise<boolean> {
    if (this.device.isNative) return !!(await this.refreshToken());
    return localStorage.getItem(HINT_KEY) === '1';
  }

  async refreshToken(): Promise<string | null> {
    if (!this.device.isNative) return null;
    return (await Preferences.get({ key: REFRESH_KEY })).value;
  }

  async save(refreshToken: string | null): Promise<void> {
    if (this.device.isNative) {
      if (refreshToken) await Preferences.set({ key: REFRESH_KEY, value: refreshToken });
    } else localStorage.setItem(HINT_KEY, '1');
  }

  async clear(): Promise<void> {
    localStorage.removeItem(HINT_KEY);
    if (this.device.isNative) await Preferences.remove({ key: REFRESH_KEY });
  }
}
